using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// macOS adapter: takes the AppKit text input (NSTextInputClient) of the window's content view, whatever
    /// toolkit made it, so no native helper library is needed.
    /// </summary>
    /// <remarks>
    /// <para>
    /// On <see cref="Attach"/> the adapter replaces, through the Objective-C runtime, the NSTextInputClient methods
    /// of the content view's class (<c>setMarkedText:selectedRange:replacementRange:</c>,
    /// <c>insertText:replacementRange:</c>, <c>unmarkText</c>, <c>hasMarkedText</c>, <c>markedRange</c>,
    /// <c>selectedRange</c>, <c>firstRectForCharacterRange:actualRange:</c>, <c>doCommandBySelector:</c>) and its
    /// <c>keyDown:</c>. A view whose context has the focus (<see cref="NotifyFocusEnter"/>) turns them into
    /// <see cref="CoreTextEditContext"/> events; every other view, and every view while its context does not have
    /// the focus, keeps the class's own behaviour.
    /// </para>
    /// <para>
    /// The view's class must implement NSTextInputClient and pass key presses to <c>interpretKeyEvents:</c> or its
    /// input context, as the content views of GLFW, SDL and Uno Platform do. While text is being composed, key
    /// presses go only to the input method: the host does not see the keys that edit the composition.
    /// </para>
    /// <para>All calls arrive on the main thread, where AppKit sends them.</para>
    /// </remarks>
    internal sealed unsafe partial class MacOSTextInputAdapter : IPlatformTextInputAdapter
    {
        private const string ObjectiveCLibrary = "/usr/lib/libobjc.A.dylib";
        private static readonly nuint NotFound = (nuint)nint.MaxValue;

        private static readonly nint s_send = NativeLibrary.GetExport(NativeLibrary.Load(ObjectiveCLibrary), "objc_msgSend");

        // By view, in the order they attached: a window can have several, such as its toolkit's and an editor's.
        private static readonly Dictionary<nint, List<MacOSTextInputAdapter>> s_adapters = new();
        private static readonly Dictionary<(nint Class, string Selector), nint> s_originals = new();

        private CoreTextEditContext? _context;
        private nint _window;
        private nint _view;
        private bool _focused;
        private bool _disposed;
        private double _caretX;
        private double _caretY;
        private double _caretWidth;
        private double _caretHeight = 16;
        private int _selectionStart;
        private int _selectionEnd;
        private bool _isComposing;
        private int _compositionStart;
        private int _compositionLength;
        private bool _updating;

        [StructLayout(LayoutKind.Sequential)]
        private struct NSRange
        {
            public nuint Location;
            public nuint Length;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NSRect
        {
            public double X;
            public double Y;
            public double Width;
            public double Height;
        }

        /// <param name="windowHandle">The NSWindow*.</param>
        public bool Attach(nint windowHandle, nint displayHandle, CoreTextEditContext context)
        {
            if (windowHandle == 0)
            {
                Log("Attach failed: window handle is zero.");
                return false;
            }

            nint view = Send(windowHandle, Sel("contentView"));
            // -class sees through the subclasses AppKit makes at run time for key-value observing.
            nint cls = Send(view, Sel("class"));
            if (cls == 0 || !ConformsToTextInputClient(cls))
            {
                Log("Attach failed: the window's content view does not implement NSTextInputClient.");
                return false;
            }

            Hook(cls);
            _context = context;
            _window = windowHandle;
            _view = view;
            if (!s_adapters.TryGetValue(view, out var adapters))
            {
                s_adapters[view] = adapters = new List<MacOSTextInputAdapter>();
            }

            adapters.Remove(this); // Attached again: it moves to the end.
            adapters.Add(this);
            Log($"Attach succeeded: view class {Marshal.PtrToStringUTF8(GetClassName(cls))}.");
            return true;
        }

        public void NotifyCaretRectChanged(double x, double y, double width, double height, double scale)
        {
            // Points from the top left of the content view; AppKit asks for the caret when it places a candidate window.
            _caretX = x;
            _caretY = y;
            _caretWidth = width;
            _caretHeight = height;
            NotifyLayoutChanged();
        }

        public void NotifyLayoutChanged()
        {
            if (_focused && _view != 0)
            {
                // The input method asks for the caret again.
                Send(Send(_view, Sel("inputContext")), Sel("invalidateCharacterCoordinates"));
            }
        }

        public void NotifySelectionChanged(CoreTextRange range)
        {
            _selectionStart = range.Low;
            _selectionEnd = range.High;
            // While the host applies an update its caret can pass through other places.
            if (!_updating && IsSelectionOutsideComposition)
            {
                EndComposition();
            }
        }

        private bool IsSelectionOutsideComposition => _isComposing &&
            (_selectionStart < _compositionStart || _selectionEnd > _compositionStart + _compositionLength);

        /// <summary>The text stays as the host has it, and the input method drops its own copy of it.</summary>
        public bool EndComposition()
        {
            if (_isComposing)
            {
                // Ended first: AppKit may call back into the view while it discards the text.
                FinishComposition();
                Send(Send(_view, Sel("inputContext")), Sel("discardMarkedText"));
            }

            return true;
        }

        public void NotifyFocusEnter()
        {
            if (_view != 0)
            {
                _focused = true;
            }
        }

        public void NotifyFocusLeave()
        {
            if (!_focused)
            {
                return;
            }

            EndComposition();
            _focused = false;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            NotifyFocusLeave();
            _disposed = true;
            if (_view != 0 && s_adapters.TryGetValue(_view, out var adapters) && adapters.Remove(this) && adapters.Count == 0)
            {
                s_adapters.Remove(_view);
            }

            _view = 0;
            _window = 0;
            _context = null;
        }

        // ----- Composition, as the host sees it -----

        private void SetMarkedText(string text, NSRange selected)
        {
            SyncSelectionFromContext();
            if (text.Length == 0)
            {
                if (_isComposing)
                {
                    Replace(string.Empty, 0, 0, isFinal: false);
                    FinishComposition();
                }

                return;
            }

            if (IsSelectionOutsideComposition)
            {
                // The host moved the selection out of the composition: what was composed stays.
                FinishComposition();
            }

            if (!_isComposing)
            {
                _compositionStart = _selectionStart;
                _compositionLength = _selectionEnd - _selectionStart;
                _isComposing = true;
                _context!.RaiseCompositionStarted();
            }

            int selectedStart = selected.Location == NotFound
                ? text.Length
                : (int)Math.Min(selected.Location, (nuint)text.Length);
            int selectedEnd = (int)Math.Min((nuint)selectedStart + selected.Length, (nuint)text.Length);
            Replace(text, selectedStart, selectedEnd, isFinal: false);
        }

        private void InsertText(string text)
        {
            SyncSelectionFromContext();
            if (text.Length > 0 || _isComposing)
            {
                Replace(text, text.Length, text.Length, isFinal: true);
            }

            if (_isComposing)
            {
                FinishComposition();
            }
        }

        private void UnmarkText()
        {
            if (_isComposing)
            {
                // The marked text is accepted as it is.
                FinishComposition();
            }
        }

        /// <summary>Replaces the composition, or the selection, with text, and selects within it.</summary>
        private void Replace(string text, int selectedStart, int selectedEnd, bool isFinal)
        {
            int start = _isComposing ? _compositionStart : _selectionStart;
            int end = _isComposing ? _compositionStart + _compositionLength : _selectionEnd;
            (int oldStart, int oldEnd, int oldLength) = (_selectionStart, _selectionEnd, _compositionLength);
            var selection = new CoreTextRange(start + selectedStart, start + selectedEnd);
            var args = new CoreTextTextUpdatingEventArgs(text, new(start, end), selection);
            if (_isComposing)
            {
                _compositionLength = text.Length;
            }

            _selectionStart = selection.StartCaretPosition;
            _selectionEnd = selection.EndCaretPosition;
            _updating = true;
            try
            {
                if (!_context!.UpdateText(args, isFinal))
                {
                    _compositionLength = oldLength;
                    if (_selectionStart == selection.StartCaretPosition && _selectionEnd == selection.EndCaretPosition)
                    {
                        (_selectionStart, _selectionEnd) = (oldStart, oldEnd);
                    }
                }
            }
            finally
            {
                _updating = false;
            }
        }

        private void FinishComposition()
        {
            _isComposing = false;
            _compositionLength = 0;
            _context?.RaiseCompositionCompleted();
        }

        private void SyncSelectionFromContext()
        {
            if (_context is null)
            {
                return;
            }

            try
            {
                var request = new CoreTextSelectionRequest
                {
                    StartCaretPosition = _selectionStart,
                    EndCaretPosition = _selectionEnd,
                };
                _context.RaiseSelectionRequested(new CoreTextSelectionRequestedEventArgs(request));
                _selectionStart = Math.Min(request.StartCaretPosition, request.EndCaretPosition);
                _selectionEnd = Math.Max(request.StartCaretPosition, request.EndCaretPosition);
            }
            catch (Exception ex)
            {
                Log($"SelectionRequested failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Where the characters an input method asks about are on the screen, in AppKit's coordinates (origin at the
        /// bottom left of the primary screen): from the host, when it answers <see cref="CoreTextEditContext.LayoutRequested"/>,
        /// otherwise the caret.
        /// </summary>
        private NSRect BoundsOnScreen(NSRange range)
        {
            if (_context is { } context)
            {
                var request = new CoreTextLayoutRequest();
                int start = range.Location == NotFound ? _selectionStart : (int)Math.Min(range.Location, (nuint)int.MaxValue);
                request.Range = new(start, start + (int)Math.Min(range.Length, (nuint)(int.MaxValue - start)));
                context.RaiseLayoutRequested(new CoreTextLayoutRequestedEventArgs(request));
                CoreTextRect text = request.LayoutBounds.TextBounds;
                if (!request.IsCanceled && !text.IsEmpty)
                {
                    nint screens = Send(GetClass("NSScreen"), Sel("screens"));
                    nint primary = screens == 0 ? 0 : ((delegate* unmanaged<nint, nint, nuint, nint>)s_send)(screens, Sel("objectAtIndex:"), 0);
                    double primaryHeight = primary == 0 ? 0 : SendRect(primary, Sel("frame")).Height;
                    return new NSRect
                    {
                        X = text.X,
                        Y = primaryHeight - text.Y - text.Height,
                        Width = Math.Max(1, text.Width),
                        Height = Math.Max(1, text.Height),
                    };
                }

                CoreTextRect inContent = request.LayoutBoundsVisualPixels.TextBounds;
                if (!request.IsCanceled && !inContent.IsEmpty)
                {
                    return OnScreen(inContent);
                }
            }

            return CaretOnScreen();
        }

        /// <summary>The caret on the screen, in AppKit's coordinates (origin at the bottom left of the primary screen).</summary>
        private NSRect CaretOnScreen() => OnScreen(new CoreTextRect(_caretX, _caretY, _caretWidth, _caretHeight));

        /// <summary>A rectangle of the window's content (from its top left) on the screen, in AppKit's coordinates.</summary>
        private NSRect OnScreen(CoreTextRect rect)
        {
            NSRect bounds = SendRect(_view, Sel("bounds"));
            bool flipped = ((delegate* unmanaged<nint, nint, byte>)s_send)(_view, Sel("isFlipped")) != 0;
            var inView = new NSRect
            {
                X = rect.X,
                Y = flipped ? rect.Y : bounds.Height - rect.Y - rect.Height,
                Width = Math.Max(1, rect.Width),
                Height = Math.Max(1, rect.Height),
            };
            NSRect inWindow = SendRect(_view, Sel("convertRect:toView:"), inView, 0);
            return SendRect(_window, Sel("convertRectToScreen:"), inWindow);
        }

        // ----- Objective-C method replacements -----

        /// <summary>
        /// The adapter that gets the text: of those with the focus, the last one attached. A toolkit may keep the focus for
        /// an editor that brings its own.
        /// </summary>
        private static MacOSTextInputAdapter? Active(nint view)
        {
            if (s_adapters.TryGetValue(view, out var adapters))
            {
                for (int i = adapters.Count - 1; i >= 0; i--)
                {
                    if (adapters[i]._focused)
                    {
                        return adapters[i]._context is { } context && context.IsInputActiveNow() ? adapters[i] : null;
                    }
                }
            }

            return null;
        }

        private static void Hook(nint cls)
        {
            if (s_originals.ContainsKey((cls, "keyDown:")))
            {
                return;
            }

            Replace(cls, "keyDown:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&KeyDown);
            Replace(cls, "setMarkedText:selectedRange:replacementRange:",
                (nint)(delegate* unmanaged<nint, nint, nint, NSRange, NSRange, void>)&SetMarkedText);
            Replace(cls, "insertText:replacementRange:",
                (nint)(delegate* unmanaged<nint, nint, nint, NSRange, void>)&InsertText);
            Replace(cls, "unmarkText", (nint)(delegate* unmanaged<nint, nint, void>)&UnmarkText);
            Replace(cls, "hasMarkedText", (nint)(delegate* unmanaged<nint, nint, byte>)&HasMarkedText);
            Replace(cls, "markedRange", (nint)(delegate* unmanaged<nint, nint, NSRange>)&MarkedRange);
            Replace(cls, "selectedRange", (nint)(delegate* unmanaged<nint, nint, NSRange>)&SelectedRange);
            Replace(cls, "firstRectForCharacterRange:actualRange:",
                (nint)(delegate* unmanaged<nint, nint, NSRange, NSRange*, NSRect>)&FirstRect);
            Replace(cls, "doCommandBySelector:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&DoCommand);
        }

        private static void Replace(nint cls, string selector, nint implementation)
        {
            nint sel = Sel(selector);
            nint method = GetInstanceMethod(cls, sel);
            if (method == 0)
            {
                return;
            }

            // An inherited implementation stays on the parent class; this class gets its own.
            nint original = GetImplementation(method);
            ReplaceMethod(cls, sel, implementation, GetTypeEncoding(method));
            s_originals[(cls, selector)] = original;
        }

        // The view's class at run time may be a subclass of the hooked one, such as one AppKit makes for key-value
        // observing after the hook went in: the hooked class is found up its chain.
        private static nint Original(nint self, string selector)
        {
            for (nint cls = GetObjectClass(self); cls != 0; cls = GetSuperclass(cls))
            {
                if (s_originals.TryGetValue((cls, selector), out nint original))
                {
                    return original;
                }
            }

            return 0;
        }

        [UnmanagedCallersOnly]
        private static void KeyDown(nint self, nint command, nint keyEvent)
        {
            try
            {
                if (Active(self) is { _isComposing: true })
                {
                    // The input method takes the keys that edit the composition; the host must not act on them too.
                    nint inputContext = Send(self, Sel("inputContext"));
                    if (inputContext != 0 &&
                        ((delegate* unmanaged<nint, nint, nint, byte>)s_send)(inputContext, Sel("handleEvent:"), keyEvent) != 0)
                    {
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"keyDown: {ex.Message}");
            }

            nint original = Original(self, "keyDown:");
            if (original != 0)
            {
                ((delegate* unmanaged<nint, nint, nint, void>)original)(self, command, keyEvent);
            }
        }

        [UnmanagedCallersOnly]
        private static void SetMarkedText(nint self, nint command, nint text, NSRange selected, NSRange replacement)
        {
            if (Active(self) is { } adapter)
            {
                Guard(() => adapter.SetMarkedText(ToManaged(text), selected));
                return;
            }

            nint original = Original(self, "setMarkedText:selectedRange:replacementRange:");
            if (original != 0)
            {
                ((delegate* unmanaged<nint, nint, nint, NSRange, NSRange, void>)original)(
                    self, command, text, selected, replacement);
            }
        }

        [UnmanagedCallersOnly]
        private static void InsertText(nint self, nint command, nint text, NSRange replacement)
        {
            if (Active(self) is { } adapter)
            {
                Guard(() => adapter.InsertText(ToManaged(text)));
                return;
            }

            nint original = Original(self, "insertText:replacementRange:");
            if (original != 0)
            {
                ((delegate* unmanaged<nint, nint, nint, NSRange, void>)original)(self, command, text, replacement);
            }
        }

        [UnmanagedCallersOnly]
        private static void UnmarkText(nint self, nint command)
        {
            if (Active(self) is { } adapter)
            {
                Guard(adapter.UnmarkText);
                return;
            }

            nint original = Original(self, "unmarkText");
            if (original != 0)
            {
                ((delegate* unmanaged<nint, nint, void>)original)(self, command);
            }
        }

        [UnmanagedCallersOnly]
        private static byte HasMarkedText(nint self, nint command)
        {
            if (Active(self) is { } adapter)
            {
                return adapter._isComposing ? (byte)1 : (byte)0;
            }

            nint original = Original(self, "hasMarkedText");
            return original != 0 ? ((delegate* unmanaged<nint, nint, byte>)original)(self, command) : (byte)0;
        }

        [UnmanagedCallersOnly]
        private static NSRange MarkedRange(nint self, nint command)
        {
            if (Active(self) is { } adapter)
            {
                return adapter._isComposing
                    ? new NSRange { Location = (nuint)adapter._compositionStart, Length = (nuint)adapter._compositionLength }
                    : new NSRange { Location = NotFound, Length = 0 };
            }

            nint original = Original(self, "markedRange");
            return original != 0
                ? ((delegate* unmanaged<nint, nint, NSRange>)original)(self, command)
                : new NSRange { Location = NotFound, Length = 0 };
        }

        [UnmanagedCallersOnly]
        private static NSRange SelectedRange(nint self, nint command)
        {
            if (Active(self) is { } adapter)
            {
                return new NSRange
                {
                    Location = (nuint)adapter._selectionStart,
                    Length = (nuint)(adapter._selectionEnd - adapter._selectionStart),
                };
            }

            nint original = Original(self, "selectedRange");
            return original != 0
                ? ((delegate* unmanaged<nint, nint, NSRange>)original)(self, command)
                : new NSRange { Location = NotFound, Length = 0 };
        }

        [UnmanagedCallersOnly]
        private static NSRect FirstRect(nint self, nint command, NSRange range, NSRange* actual)
        {
            if (Active(self) is { } adapter)
            {
                try
                {
                    if (actual != null)
                    {
                        *actual = range;
                    }

                    return adapter.BoundsOnScreen(range);
                }
                catch (Exception ex)
                {
                    Log($"firstRectForCharacterRange: {ex.Message}");
                    return default;
                }
            }

            nint original = Original(self, "firstRectForCharacterRange:actualRange:");
            return original != 0
                ? ((delegate* unmanaged<nint, nint, NSRange, NSRange*, NSRect>)original)(self, command, range, actual)
                : default;
        }

        [UnmanagedCallersOnly]
        private static void DoCommand(nint self, nint command, nint selector)
        {
            if (Active(self) is { _context: { } context })
            {
                bool handled = false;
                Guard(() =>
                {
                    var args = new CoreTextCommandReceivedEventArgs(
                        Marshal.PtrToStringUTF8(GetSelectorName(selector)) ?? string.Empty);
                    context.RaiseCommandReceived(args);
                    handled = args.Handled;
                });
                if (handled)
                {
                    return;
                }
            }

            nint original = Original(self, "doCommandBySelector:");
            if (original != 0)
            {
                ((delegate* unmanaged<nint, nint, nint, void>)original)(self, command, selector);
            }
        }

        private static void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                // An exception must not unwind into AppKit.
                Log($"text input: {ex}");
            }
        }

        // ----- Objective-C helpers -----

        private static bool ConformsToTextInputClient(nint cls)
        {
            nint protocol = GetProtocol("NSTextInputClient");
            return (protocol != 0 && ConformsToProtocol(cls, protocol)) ||
                   GetInstanceMethod(cls, Sel("setMarkedText:selectedRange:replacementRange:")) != 0;
        }

        /// <summary>The text of an NSString or an NSAttributedString.</summary>
        private static string ToManaged(nint value)
        {
            if (value == 0)
            {
                return string.Empty;
            }

            if (((delegate* unmanaged<nint, nint, nint, byte>)s_send)(
                    value, Sel("isKindOfClass:"), GetClass("NSAttributedString")) != 0)
            {
                value = Send(value, Sel("string"));
            }

            nint utf8 = Send(value, Sel("UTF8String"));
            return utf8 == 0 ? string.Empty : Marshal.PtrToStringUTF8(utf8) ?? string.Empty;
        }

        // On x86-64 a struct this large comes back through memory the caller passes, from objc_msgSend_stret.
        private static readonly nint s_sendStructReturn =
            RuntimeInformation.ProcessArchitecture == Architecture.X64
                ? NativeLibrary.GetExport(NativeLibrary.Load(ObjectiveCLibrary), "objc_msgSend_stret")
                : 0;

        private static NSRect SendRect(nint receiver, nint selector)
        {
            NSRect result;
            if (s_sendStructReturn != 0)
            {
                ((delegate* unmanaged<NSRect*, nint, nint, void>)s_sendStructReturn)(&result, receiver, selector);
            }
            else
            {
                result = ((delegate* unmanaged<nint, nint, NSRect>)s_send)(receiver, selector);
            }

            return result;
        }

        private static NSRect SendRect(nint receiver, nint selector, NSRect rect)
        {
            NSRect result;
            if (s_sendStructReturn != 0)
            {
                ((delegate* unmanaged<NSRect*, nint, nint, NSRect, void>)s_sendStructReturn)(&result, receiver, selector, rect);
            }
            else
            {
                result = ((delegate* unmanaged<nint, nint, NSRect, NSRect>)s_send)(receiver, selector, rect);
            }

            return result;
        }

        private static NSRect SendRect(nint receiver, nint selector, NSRect rect, nint argument)
        {
            NSRect result;
            if (s_sendStructReturn != 0)
            {
                ((delegate* unmanaged<NSRect*, nint, nint, NSRect, nint, void>)s_sendStructReturn)(
                    &result, receiver, selector, rect, argument);
            }
            else
            {
                result = ((delegate* unmanaged<nint, nint, NSRect, nint, NSRect>)s_send)(receiver, selector, rect, argument);
            }

            return result;
        }

        private static nint Send(nint receiver, nint selector) =>
            receiver == 0 ? 0 : ((delegate* unmanaged<nint, nint, nint>)s_send)(receiver, selector);

        private static nint Sel(string name) => RegisterName(name);

        private static void Log(string message) => ImeLogging.Log("MacOSAdapter", message);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
        private static partial nint RegisterName(string name);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "sel_getName")]
        private static partial nint GetSelectorName(nint selector);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8)]
        private static partial nint GetClass(string name);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "objc_getProtocol", StringMarshalling = StringMarshalling.Utf8)]
        private static partial nint GetProtocol(string name);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "class_conformsToProtocol")]
        [return: MarshalAs(UnmanagedType.U1)]
        private static partial bool ConformsToProtocol(nint cls, nint protocol);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "object_getClass")]
        private static partial nint GetObjectClass(nint instance);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "class_getSuperclass")]
        private static partial nint GetSuperclass(nint cls);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "class_getName")]
        private static partial nint GetClassName(nint cls);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "class_getInstanceMethod")]
        private static partial nint GetInstanceMethod(nint cls, nint selector);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "method_getImplementation")]
        private static partial nint GetImplementation(nint method);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "method_getTypeEncoding")]
        private static partial nint GetTypeEncoding(nint method);

        [LibraryImport(ObjectiveCLibrary, EntryPoint = "class_replaceMethod")]
        private static partial nint ReplaceMethod(nint cls, nint selector, nint implementation, nint types);
    }
}
