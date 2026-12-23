using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// Linux adapter for native Wayland windows, based on the text-input-unstable-v3 protocol
    /// (<c>zwp_text_input_v3</c>), through which compositors such as GNOME, KDE and sway pass on the session's
    /// input method (IBus, Fcitx).
    /// </summary>
    /// <remarks>
    /// The host owns the <c>wl_display</c> connection and its default event queue. This adapter binds its own
    /// objects on a private queue and dispatches that queue on a background thread, so it never dispatches the
    /// host's events. Events are raised on the <see cref="SynchronizationContext"/> that was current when the
    /// adapter attached, or on the background thread when there was none.
    /// </remarks>
    internal sealed unsafe class WaylandTextInputAdapter : IPlatformTextInputAdapter
    {
        private const string Library = "libwayland-client.so.0";

        // zwp_text_input_manager_v3 requests
        private const uint ManagerDestroy = 0;
        private const uint ManagerGetTextInput = 1;

        // zwp_text_input_v3 requests
        private const uint InputDestroy = 0;
        private const uint InputEnable = 1;
        private const uint InputDisable = 2;
        private const uint InputSetContentType = 5;
        private const uint InputSetCursorRectangle = 6;
        private const uint InputCommit = 7;

        private const uint RegistryBind = 0;
        private const uint DisplayGetRegistry = 1;
        private const uint DestroyFlag = 1;

        private static readonly object s_interfacesGate = new();
        private static nint s_managerInterface;
        private static nint s_inputInterface;

        private readonly object _gate = new();
        private CoreTextEditContext? _context;
        private SynchronizationContext? _sync;
        private GCHandle _self;
        private nint _display;
        private nint _surface;
        private nint _queue;
        private nint _wrapper;
        private nint _registry;
        private nint _seat;
        private nint _manager;
        private nint _input;
        private Thread? _thread;
        private volatile bool _disposed;

        private bool _entered;
        private bool _wantsFocus;
        private bool _enabled;
        private (int X, int Y, int W, int H)? _caret;

        // Pending state, applied together on done.
        private string? _pendingPreedit;
        private int _pendingPreeditCursor = -1;
        private string? _pendingCommit;

        // State of the text the host holds, as far as this adapter changed it.
        private bool _isComposing;
        private int _selectionStart;
        private int _selectionEnd;
        private int _compositionStart;
        private int _compositionLength;

        /// <param name="windowHandle">The window's <c>wl_surface*</c>.</param>
        /// <param name="displayHandle">The host's <c>wl_display*</c>.</param>
        public bool Attach(nint windowHandle, nint displayHandle, CoreTextEditContext context)
        {
            if (windowHandle == 0 || displayHandle == 0)
            {
                ImeLogging.Log("Wayland", "Attach failed: a wl_surface and a wl_display are required.");
                return false;
            }

            try
            {
                return AttachCore(windowHandle, displayHandle, context);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                ImeLogging.Log("Wayland", $"Attach failed: {ex.Message}");
                return false;
            }
        }

        private bool AttachCore(nint surface, nint display, CoreTextEditContext context)
        {
            EnsureInterfaces();
            _context = context;
            _sync = SynchronizationContext.Current;
            _display = display;
            _surface = surface;
            _self = GCHandle.Alloc(this);

            _queue = wl_display_create_queue(display);
            _wrapper = wl_proxy_create_wrapper(display);
            wl_proxy_set_queue(_wrapper, _queue);

            var args = stackalloc ulong[1];
            args[0] = 0;
            _registry = wl_proxy_marshal_array_flags(
                _wrapper, DisplayGetRegistry, WlRegistryInterface, 1, 0, args);
            wl_proxy_add_listener(_registry, s_registryListener, GCHandle.ToIntPtr(_self));
            wl_display_roundtrip_queue(display, _queue);

            if (_manager == 0 || _seat == 0)
            {
                ImeLogging.Log("Wayland", "Attach failed: the compositor offers no zwp_text_input_manager_v3.");
                Destroy();
                return false;
            }

            var get = stackalloc ulong[2];
            get[0] = 0;
            get[1] = (ulong)_seat;
            _input = wl_proxy_marshal_array_flags(
                _manager, ManagerGetTextInput, s_inputInterface, 1, 0, get);
            wl_proxy_add_listener(_input, s_inputListener, GCHandle.ToIntPtr(_self));
            wl_display_flush(display);

            _thread = new Thread(Run) { IsBackground = true, Name = "TextCore Wayland text input" };
            _thread.Start();
            ImeLogging.Log("Wayland", "Attach succeeded.");
            return true;
        }

        public void NotifyCaretRectChanged(double x, double y, double width, double height, double scale)
        {
            // Surface coordinates are logical: the host's window-relative coordinates need no scaling.
            var caret = ((int)Math.Floor(x), (int)Math.Floor(y),
                Math.Max(1, (int)Math.Ceiling(width)), Math.Max(1, (int)Math.Ceiling(height)));
            lock (_gate)
            {
                if (_caret == caret)
                {
                    return;
                }

                _caret = caret;
                if (_enabled)
                {
                    SendCursorRectangle();
                    Commit();
                }
            }
        }

        public void NotifyLayoutChanged()
        {
            lock (_gate)
            {
                if (_enabled && _caret != null)
                {
                    SendCursorRectangle();
                    Commit();
                }
            }
        }

        public void NotifySelectionChanged(CoreTextRange range)
        {
            lock (_gate)
            {
                if (range is null)
                {
                    _selectionStart = _selectionEnd = 0;
                    return;
                }

                _selectionStart = Math.Min(range.StartCaretPosition, range.EndCaretPosition);
                _selectionEnd = Math.Max(range.StartCaretPosition, range.EndCaretPosition);
            }
        }

        public void NotifyFocusEnter()
        {
            lock (_gate)
            {
                _wantsFocus = true;
                UpdateEnabled();
            }
        }

        public void NotifyFocusLeave()
        {
            lock (_gate)
            {
                _wantsFocus = false;
                UpdateEnabled();
            }

            // The compositor drops what was being composed when the input is disabled. Left open here, it would take the
            // next composition, which belongs to another editor, for its continuation.
            if (_isComposing && _context is { } context)
            {
                EndComposition(context);
            }
        }

        // The compositor routes keys to the input method itself; the host keeps the ones it does not take.
        public bool ProcessKeyEvent(int virtualKey, bool shiftPressed, bool controlPressed, char? unicodeKey = null) => false;

        // Enable needs both: the surface has the keyboard (enter) and the host has an editor focused.
        private void UpdateEnabled()
        {
            if (_input == 0 || _disposed)
            {
                return;
            }

            bool enable = _entered && _wantsFocus;
            if (enable == _enabled)
            {
                return;
            }

            _enabled = enable;
            ImeLogging.Log("Wayland", enable ? "enable." : "disable.");
            if (enable)
            {
                // Every enable resets the state on the compositor's side, so it is sent again in full.
                wl_proxy_marshal_array_flags(_input, InputEnable, 0, 0, 0, null);
                SendContentType();
                if (_caret != null)
                {
                    SendCursorRectangle();
                }
            }
            else
            {
                wl_proxy_marshal_array_flags(_input, InputDisable, 0, 0, 0, null);
            }

            Commit();
        }

        private void SendContentType()
        {
            (uint hint, uint purpose) = GetContentType(_context?.InputScope ?? CoreTextInputScope.Default);
            var args = stackalloc ulong[2];
            args[0] = hint;
            args[1] = purpose;
            wl_proxy_marshal_array_flags(_input, InputSetContentType, 0, 0, 0, args);
        }

        private void SendCursorRectangle()
        {
            var (x, y, w, h) = _caret!.Value;
            var args = stackalloc ulong[4];
            args[0] = (ulong)(uint)x;
            args[1] = (ulong)(uint)y;
            args[2] = (ulong)(uint)w;
            args[3] = (ulong)(uint)h;
            wl_proxy_marshal_array_flags(_input, InputSetCursorRectangle, 0, 0, 0, args);
        }

        private void Commit()
        {
            wl_proxy_marshal_array_flags(_input, InputCommit, 0, 0, 0, null);
            wl_display_flush(_display);
        }

        internal static (uint Hint, uint Purpose) GetContentType(CoreTextInputScope scope) => scope switch
        {
            // No hints; purpose values from the protocol.
            CoreTextInputScope.Number => (0, 2),
            CoreTextInputScope.TelephoneNumber => (0, 4),
            CoreTextInputScope.EmailAddress => (0, 6),
            CoreTextInputScope.Url => (0, 5),
            _ => (0, 0),
        };

        private void Run()
        {
            int fd = wl_display_get_fd(_display);
            var poll = new PollFd { Fd = fd, Events = PollIn };
            while (!_disposed)
            {
                while (wl_display_prepare_read_queue(_display, _queue) != 0)
                {
                    wl_display_dispatch_queue_pending(_display, _queue);
                }

                wl_display_flush(_display);
                poll.Revents = 0;
                if (Poll(&poll, 1, 100) > 0 && (poll.Revents & PollIn) != 0)
                {
                    if (wl_display_read_events(_display) < 0)
                    {
                        break;
                    }
                }
                else
                {
                    wl_display_cancel_read(_display);
                }

                if (wl_display_dispatch_queue_pending(_display, _queue) < 0)
                {
                    break;
                }
            }
        }

        private void OnGlobal(uint name, string iface, uint version)
        {
            if (iface == "zwp_text_input_manager_v3")
            {
                _manager = Bind(name, s_managerInterface, "zwp_text_input_manager_v3", 1);
            }
            else if (iface == "wl_seat" && _seat == 0)
            {
                _seat = Bind(name, WlSeatInterface, "wl_seat", 1);
            }
        }

        private nint Bind(uint name, nint iface, string ifaceName, uint version)
        {
            nint nameUtf8 = Marshal.StringToCoTaskMemUTF8(ifaceName);
            try
            {
                var args = stackalloc ulong[4];
                args[0] = name;
                args[1] = (ulong)nameUtf8;
                args[2] = version;
                args[3] = 0;
                return wl_proxy_marshal_array_flags(_registry, RegistryBind, iface, version, 0, args);
            }
            finally
            {
                Marshal.FreeCoTaskMem(nameUtf8);
            }
        }

        private void OnEnter(nint surface)
        {
            lock (_gate)
            {
                if (surface != _surface)
                {
                    ImeLogging.Log("Wayland", "enter: another surface of this client.");
                    return;
                }

                ImeLogging.Log("Wayland", "enter.");
                _entered = true;
                _enabled = false;
                UpdateEnabled();
            }
        }

        private void OnLeave(nint surface)
        {
            lock (_gate)
            {
                if (surface != _surface)
                {
                    return;
                }

                // The compositor has disabled the input already; a disable request now is what the protocol asks.
                _entered = false;
                UpdateEnabled();
            }

            Post(() =>
            {
                ApplyComposition(string.Empty, null);
                _context?.RaiseFocusRemoved();
            });
        }

        private void OnDone()
        {
            string? commit = _pendingCommit;
            string preedit = _pendingPreedit ?? string.Empty;
            _pendingCommit = null;
            _pendingPreedit = null;
            _pendingPreeditCursor = -1;
            Post(() => ApplyComposition(preedit, commit));
        }

        /// <summary>
        /// Replaces what is being composed with the committed text, if any, and then shows the new preedit.
        /// Runs where the host's events are raised.
        /// </summary>
        internal void ApplyComposition(string preedit, string? commit)
        {
            CoreTextEditContext? context = _context;
            if (context == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(commit))
            {
                Update(context, commit);
                EndComposition(context);
            }
            else if (preedit.Length == 0 && _isComposing)
            {
                // The input method dropped what it was composing.
                Update(context, string.Empty);
                EndComposition(context);
            }

            if (preedit.Length > 0)
            {
                if (!_isComposing)
                {
                    _isComposing = true;
                    _compositionStart = _selectionStart;
                    _compositionLength = _selectionEnd - _selectionStart;
                    context.RaiseCompositionStarted();
                }

                Update(context, preedit);
            }
        }

        private void Update(CoreTextEditContext context, string text)
        {
            int start;
            int end;
            if (_isComposing)
            {
                start = _compositionStart;
                end = _compositionStart + _compositionLength;
            }
            else
            {
                start = _selectionStart;
                end = _selectionEnd;
            }

            var args = new CoreTextTextUpdatingEventArgs(text);
            args.Range.StartCaretPosition = start;
            args.Range.EndCaretPosition = end;
            args.NewSelection.StartCaretPosition = start + text.Length;
            args.NewSelection.EndCaretPosition = start + text.Length;
            context.RaiseTextUpdating(args);

            _compositionStart = start;
            _compositionLength = text.Length;
            _selectionStart = _selectionEnd = start + text.Length;
        }

        private void EndComposition(CoreTextEditContext context)
        {
            _isComposing = false;
            _compositionLength = 0;
            context.RaiseCompositionCompleted();
        }

        private void Post(Action action)
        {
            if (_disposed)
            {
                return;
            }

            SynchronizationContext? sync = _sync;
            if (sync == null)
            {
                action();
                return;
            }

            sync.Post(_ =>
            {
                if (!_disposed)
                {
                    action();
                }
            }, null);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _thread?.Join(1000);
            Destroy();
            _context = null;
        }

        private void Destroy()
        {
            lock (_gate)
            {
                if (_input != 0)
                {
                    wl_proxy_marshal_array_flags(_input, InputDestroy, 0, 0, DestroyFlag, null);
                    _input = 0;
                }

                if (_manager != 0)
                {
                    wl_proxy_marshal_array_flags(_manager, ManagerDestroy, 0, 0, DestroyFlag, null);
                    _manager = 0;
                }

                // wl_seat version 1 has no destructor request; the proxy alone goes.
                if (_seat != 0)
                {
                    wl_proxy_destroy(_seat);
                    _seat = 0;
                }

                if (_registry != 0)
                {
                    wl_proxy_destroy(_registry);
                    _registry = 0;
                }

                if (_wrapper != 0)
                {
                    wl_proxy_wrapper_destroy(_wrapper);
                    _wrapper = 0;
                }

                if (_display != 0)
                {
                    wl_display_flush(_display);
                }

                if (_queue != 0)
                {
                    wl_event_queue_destroy(_queue);
                    _queue = 0;
                }
            }

            if (_self.IsAllocated)
            {
                _self.Free();
            }
        }

        // ----- Listeners -----

        private static WaylandTextInputAdapter? From(nint data) =>
            data == 0 ? null : GCHandle.FromIntPtr(data).Target as WaylandTextInputAdapter;

        [UnmanagedCallersOnly]
        private static void Global(nint data, nint registry, uint name, nint iface, uint version)
        {
            try
            {
                From(data)?.OnGlobal(name, Marshal.PtrToStringUTF8(iface) ?? string.Empty, version);
            }
            catch (Exception ex)
            {
                ImeLogging.Log("Wayland", $"global: {ex.Message}");
            }
        }

        [UnmanagedCallersOnly]
        private static void GlobalRemove(nint data, nint registry, uint name)
        {
        }

        [UnmanagedCallersOnly]
        private static void Enter(nint data, nint input, nint surface) => Guard(() => From(data)?.OnEnter(surface));

        [UnmanagedCallersOnly]
        private static void Leave(nint data, nint input, nint surface) => Guard(() => From(data)?.OnLeave(surface));

        [UnmanagedCallersOnly]
        private static void PreeditString(nint data, nint input, nint text, int cursorBegin, int cursorEnd)
        {
            if (From(data) is { } self)
            {
                self._pendingPreedit = text == 0 ? string.Empty : Marshal.PtrToStringUTF8(text) ?? string.Empty;
                self._pendingPreeditCursor = cursorBegin;
            }
        }

        [UnmanagedCallersOnly]
        private static void CommitString(nint data, nint input, nint text)
        {
            if (From(data) is { } self)
            {
                self._pendingCommit = text == 0 ? null : Marshal.PtrToStringUTF8(text);
            }
        }

        [UnmanagedCallersOnly]
        private static void DeleteSurroundingText(nint data, nint input, uint before, uint after)
        {
            // No surrounding text is sent, so an input method has none to delete.
        }

        [UnmanagedCallersOnly]
        private static void Done(nint data, nint input, uint serial) => Guard(() => From(data)?.OnDone());

        private static void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                // An exception must not unwind into libwayland.
                ImeLogging.Log("Wayland", $"listener: {ex.Message}");
            }
        }

        private static readonly nint s_registryListener = CreateListener(
            (nint)(delegate* unmanaged<nint, nint, uint, nint, uint, void>)&Global,
            (nint)(delegate* unmanaged<nint, nint, uint, void>)&GlobalRemove);

        private static readonly nint s_inputListener = CreateListener(
            (nint)(delegate* unmanaged<nint, nint, nint, void>)&Enter,
            (nint)(delegate* unmanaged<nint, nint, nint, void>)&Leave,
            (nint)(delegate* unmanaged<nint, nint, nint, int, int, void>)&PreeditString,
            (nint)(delegate* unmanaged<nint, nint, nint, void>)&CommitString,
            (nint)(delegate* unmanaged<nint, nint, uint, uint, void>)&DeleteSurroundingText,
            (nint)(delegate* unmanaged<nint, nint, uint, void>)&Done);

        private static nint CreateListener(params nint[] functions)
        {
            nint listener = Marshal.AllocHGlobal(nint.Size * functions.Length);
            Marshal.Copy(functions, 0, listener, functions.Length);
            return listener;
        }

        // ----- Protocol description, as wayland-scanner would generate it -----

        private static void EnsureInterfaces()
        {
            lock (s_interfacesGate)
            {
                if (s_managerInterface != 0)
                {
                    return;
                }

                nint manager = AllocInterface();
                nint input = AllocInterface();
                nint none = Types(0, 0, 0, 0);

                FillInterface(manager, "zwp_text_input_manager_v3", 1,
                    [("destroy", "", none), ("get_text_input", "no", Types(input, WlSeatInterface))],
                    []);
                FillInterface(input, "zwp_text_input_v3", 1,
                    [
                        ("destroy", "", none),
                        ("enable", "", none),
                        ("disable", "", none),
                        ("set_surrounding_text", "sii", none),
                        ("set_text_change_cause", "u", none),
                        ("set_content_type", "uu", none),
                        ("set_cursor_rectangle", "iiii", none),
                        ("commit", "", none),
                    ],
                    [
                        ("enter", "o", Types(WlSurfaceInterface)),
                        ("leave", "o", Types(WlSurfaceInterface)),
                        ("preedit_string", "?sii", none),
                        ("commit_string", "?s", none),
                        ("delete_surrounding_text", "uu", none),
                        ("done", "u", none),
                    ]);
                s_inputInterface = input;
                s_managerInterface = manager;
            }
        }

        // struct wl_interface { const char *name; int version; int method_count; const struct wl_message *methods;
        //                       int event_count; const struct wl_message *events; }
        private static nint AllocInterface() => Marshal.AllocHGlobal(nint.Size * 6);

        private static void FillInterface(
            nint iface, string name, int version,
            (string Name, string Signature, nint Types)[] methods,
            (string Name, string Signature, nint Types)[] events)
        {
            var p = (byte*)iface;
            *(nint*)p = Marshal.StringToCoTaskMemUTF8(name);
            *(int*)(p + nint.Size) = version;
            *(int*)(p + nint.Size + 4) = methods.Length;
            *(nint*)(p + nint.Size * 2) = Messages(methods);
            *(int*)(p + nint.Size * 3) = events.Length;
            *(nint*)(p + nint.Size * 4) = Messages(events);
        }

        // struct wl_message { const char *name; const char *signature; const struct wl_interface **types; }
        private static nint Messages((string Name, string Signature, nint Types)[] messages)
        {
            if (messages.Length == 0)
            {
                return 0;
            }

            nint array = Marshal.AllocHGlobal(nint.Size * 3 * messages.Length);
            var p = (nint*)array;
            foreach (var (name, signature, types) in messages)
            {
                *p++ = Marshal.StringToCoTaskMemUTF8(name);
                *p++ = Marshal.StringToCoTaskMemUTF8(signature);
                *p++ = types;
            }

            return array;
        }

        private static nint Types(params nint[] interfaces)
        {
            nint array = Marshal.AllocHGlobal(nint.Size * Math.Max(1, interfaces.Length));
            Marshal.Copy(interfaces, 0, array, interfaces.Length);
            return array;
        }

        private static nint s_libwayland;

        private static nint Export(string name)
        {
            if (s_libwayland == 0)
            {
                s_libwayland = NativeLibrary.Load(Library);
            }

            return NativeLibrary.GetExport(s_libwayland, name);
        }

        private static nint WlRegistryInterface => Export("wl_registry_interface");

        private static nint WlSeatInterface => Export("wl_seat_interface");

        private static nint WlSurfaceInterface => Export("wl_surface_interface");

        // ----- libwayland-client -----

        private const short PollIn = 1;

        [StructLayout(LayoutKind.Sequential)]
        private struct PollFd
        {
            public int Fd;
            public short Events;
            public short Revents;
        }

        [DllImport("libc", EntryPoint = "poll")]
        private static extern int Poll(PollFd* fds, nuint count, int timeout);

        [DllImport(Library)]
        private static extern nint wl_display_create_queue(nint display);

        [DllImport(Library)]
        private static extern void wl_event_queue_destroy(nint queue);

        [DllImport(Library)]
        private static extern nint wl_proxy_create_wrapper(nint proxy);

        [DllImport(Library)]
        private static extern void wl_proxy_wrapper_destroy(nint wrapper);

        [DllImport(Library)]
        private static extern void wl_proxy_set_queue(nint proxy, nint queue);

        [DllImport(Library)]
        private static extern void wl_proxy_destroy(nint proxy);

        [DllImport(Library)]
        private static extern int wl_proxy_add_listener(nint proxy, nint implementation, nint data);

        // union wl_argument is 8 bytes; requests are sent without varargs.
        [DllImport(Library)]
        private static extern nint wl_proxy_marshal_array_flags(
            nint proxy, uint opcode, nint iface, uint version, uint flags, ulong* args);

        [DllImport(Library)]
        private static extern int wl_display_roundtrip_queue(nint display, nint queue);

        [DllImport(Library)]
        private static extern int wl_display_dispatch_queue_pending(nint display, nint queue);

        [DllImport(Library)]
        private static extern int wl_display_prepare_read_queue(nint display, nint queue);

        [DllImport(Library)]
        private static extern int wl_display_read_events(nint display);

        [DllImport(Library)]
        private static extern void wl_display_cancel_read(nint display);

        [DllImport(Library)]
        private static extern int wl_display_flush(nint display);

        [DllImport(Library)]
        private static extern int wl_display_get_fd(nint display);
    }
}
