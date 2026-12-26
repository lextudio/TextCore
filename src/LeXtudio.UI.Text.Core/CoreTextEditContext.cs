using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// Central event hub that raises text, selection, layout and composition events
    /// for adapters and editor hosts.
    /// Consumers obtain instances via <see cref="CoreTextServicesManager.CreateEditContext"/>.
    /// The underlying platform adapter is transparent — callers never see it.
    ///
    /// This type has no dependency on any UI framework: callers resolve the native
    /// window handle themselves (e.g. via WPF's WindowInteropHelper on Windows, or a host-specific
    /// accessor like librewpf's WpfPortableWindowActivation.TryGetNativeWindowHandle on macOS/Linux)
    /// and pass it to <see cref="AttachToWindowHandle"/> - there is no reflection-based window
    /// unwrapping here.
    /// </summary>
    public sealed partial class CoreTextEditContext : IDisposable
    {
        private IPlatformTextInputAdapter _adapter;
        private bool _hasFocus;
        private bool _isReadOnly;
        private bool _isComposing;
        private string _composedText = string.Empty;
        private string _preconversionString = string.Empty;
        private CoreTextRange _composedRange;

        /// <summary>
        /// A name for the control, best the one it has in the host's framework. Windows gives it to input processors; the
        /// ones this package talks to take none.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Whether the text cannot be edited. A read-only context has no input method and no on-screen keyboard while it has
        /// the focus, and gets no <see cref="TextUpdating"/>.
        /// </summary>
        public bool IsReadOnly
        {
            get => _isReadOnly;
            set
            {
                if (_isReadOnly != value)
                {
                    _isReadOnly = value;
                    if (_hasFocus)
                    {
                        ApplyFocus();
                    }
                }
            }
        }

        /// <summary>
        /// Input scope hint for the platform IME. Mirrors WinUI's CoreTextInputScope.
        /// Consumers may set this to inform platform keyboards/IMEs of the expected input.
        /// </summary>
        public CoreTextInputScope InputScope { get; set; } = CoreTextInputScope.Default;

        /// <summary>
        /// Whether an on-screen keyboard may suggest, correct and capitalize text. Turn it off for text that must stay
        /// as it was typed, such as code. Read when the context gets the focus.
        /// </summary>
        public bool IsTextPredictionEnabled { get; set; } = true;

        /// <summary>
        /// Whether the text has more than one line: the Return key of an on-screen keyboard then starts a new line
        /// instead of finishing the input. Read when the context gets the focus.
        /// </summary>
        public bool AcceptsReturn { get; set; }

        /// <summary>Who shows and hides the on-screen keyboard. Mirrors WinUI's property of the same name.</summary>
        public CoreTextInputPaneDisplayPolicy InputPaneDisplayPolicy { get; set; }

        /// <summary>
        /// Rasterization scale used when converting logical caret coordinates to
        /// pixel coordinates in platform adapters that require it.
        /// Defaults to 1.0.
        /// </summary>
        public double RasterizationScale { get; set; } = 1.0;

        /// <summary>
        /// Optional predicate used by platform adapters to verify that this
        /// context still owns the native text input session before consuming
        /// global IME callbacks.
        /// </summary>
        public Func<bool>? IsInputActive { get; set; }

        /// <summary>Initializes a context with no platform adapter (useful for testing).</summary>
        public CoreTextEditContext()
        {
            _adapter = new NullTextInputAdapter();
        }

        /// <summary>Initializes a context backed by the specified platform adapter.</summary>
        internal CoreTextEditContext(IPlatformTextInputAdapter adapter)
        {
            _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
        }

        // ----- Events (public surface for consumers) -----

        /// <summary>Occurs when the platform requests the current text.</summary>
        public event TypedEventHandler<CoreTextEditContext, CoreTextTextRequestedEventArgs>? TextRequested;

        /// <summary>Occurs when text is being updated by the platform.</summary>
        public event TypedEventHandler<CoreTextEditContext, CoreTextTextUpdatingEventArgs>? TextUpdating;

        /// <summary>Occurs when the platform requests the current selection.</summary>
        public event TypedEventHandler<CoreTextEditContext, CoreTextSelectionRequestedEventArgs>? SelectionRequested;

        /// <summary>Occurs when the selection is being updated by the platform.</summary>
        public event TypedEventHandler<CoreTextEditContext, CoreTextSelectionUpdatingEventArgs>? SelectionUpdating;

        /// <summary>Occurs when a layout measurement is requested by the platform.</summary>
        public event TypedEventHandler<CoreTextEditContext, CoreTextLayoutRequestedEventArgs>? LayoutRequested;

        /// <summary>Occurs when IME composition starts.</summary>
        public event TypedEventHandler<CoreTextEditContext, CoreTextCompositionStartedEventArgs>? CompositionStarted;

        /// <summary>Occurs when IME composition completes.</summary>
        public event TypedEventHandler<CoreTextEditContext, CoreTextCompositionCompletedEventArgs>? CompositionCompleted;

        /// <summary>
        /// Occurs on Android and iOS when the range of the text being composed changes, which is what the host
        /// underlines. The range is empty when the composition is over.
        /// </summary>
        public event TypedEventHandler<CoreTextEditContext, CoreTextFormatUpdatingEventArgs>? FormatUpdating;

        /// <summary>Occurs when focus is removed from the text context.</summary>
        public event TypedEventHandler<CoreTextEditContext, object>? FocusRemoved;

        /// <summary>Occurs after <see cref="NotifyFocusLeave"/>, when the input method has let go of the context.</summary>
        public event TypedEventHandler<CoreTextEditContext, object>? NotifyFocusLeaveCompleted;

        /// <summary>Occurs when a platform command is received (e.g. AppKit selectors like "deleteBackward:").</summary>
        public event EventHandler<CoreTextCommandReceivedEventArgs>? CommandReceived;

        // ----- Lifecycle (called by the host application) -----

        /// <summary>
        /// Attach this context to a native window handle so the platform adapter can start
        /// listening for IME events. On macOS <paramref name="windowHandle"/> is an NSWindow*;
        /// on Windows, an HWND; on Linux/X11, pass the X11 Window id and set
        /// <paramref name="displayHandle"/> to the X11 Display*.
        /// </summary>
        /// <returns><c>true</c> if the adapter attached successfully.</returns>
        public bool AttachToWindowHandle(nint windowHandle, nint displayHandle = 0)
            => _adapter.Attach(windowHandle, displayHandle, this);

        /// <summary>
        /// Attach this context to a native Wayland surface (Linux), so the compositor passes on the session's input
        /// method through the text-input-unstable-v3 protocol. Use it instead of <see cref="AttachToWindowHandle"/>
        /// for a window that is a Wayland surface rather than an X11 window.
        /// </summary>
        /// <param name="waylandDisplay">The host's <c>wl_display*</c>. The host keeps dispatching its own events.</param>
        /// <param name="waylandSurface">The window's <c>wl_surface*</c>.</param>
        /// <returns><c>true</c> if the compositor supports text-input-unstable-v3 and the adapter attached.</returns>
        public bool AttachToWaylandSurface(nint waylandDisplay, nint waylandSurface)
        {
            var adapter = new WaylandTextInputAdapter();
            if (!adapter.Attach(waylandSurface, waylandDisplay, this))
            {
                adapter.Dispose();
                return false;
            }

            _adapter.Dispose();
            _adapter = adapter;
            return true;
        }

        /// <summary>
        /// Attach this context to a page in a browser (WebAssembly). The adapter adds a hidden <c>textarea</c> to the
        /// page; it has the keyboard focus between <see cref="NotifyFocusEnter"/> and <see cref="NotifyFocusLeave"/>,
        /// so key events arrive on it and bubble to the document, and it follows the caret, where the input method
        /// opens its candidate window. Use it instead of <see cref="AttachToWindowHandle"/>.
        /// </summary>
        /// <param name="elementSelector">
        /// A CSS selector for the element the host draws into (its canvas): caret positions are relative to it, in
        /// CSS pixels. Null for positions relative to the page.
        /// </param>
        /// <returns><c>true</c> if the element was found and the adapter attached.</returns>
        [System.Runtime.Versioning.SupportedOSPlatform("browser")]
        public async System.Threading.Tasks.Task<bool> AttachToBrowserElementAsync(string? elementSelector = null)
        {
            var adapter = _adapter as BrowserTextInputAdapter ?? new BrowserTextInputAdapter();
            if (!await adapter.AttachAsync(elementSelector, this).ConfigureAwait(true))
            {
                if (!ReferenceEquals(adapter, _adapter))
                {
                    adapter.Dispose();
                }

                return false;
            }

            if (!ReferenceEquals(adapter, _adapter))
            {
                _adapter.Dispose();
                _adapter = adapter;
            }

            return true;
        }

        /// <summary>
        /// Notify the platform that the caret rectangle has changed so the IME
        /// candidate window can be repositioned.
        /// Uses <see cref="RasterizationScale"/> for adapters that require scale.
        /// </summary>
        public void NotifyCaretRectChanged(double x, double y, double width, double height)
            => _adapter.NotifyCaretRectChanged(x, y, width, height, RasterizationScale);

        /// <summary>
        /// Notify the platform that the caret rectangle has changed and update
        /// <see cref="RasterizationScale"/> in one call.
        /// </summary>
        public void NotifyCaretRectChanged(double x, double y, double width, double height, double scale)
        {
            RasterizationScale = scale;
            _adapter.NotifyCaretRectChanged(x, y, width, height, scale);
        }

        /// <summary>Notify the platform that this context has received keyboard focus.</summary>
        public void NotifyFocusEnter()
        {
            _hasFocus = true;
            ApplyFocus();
        }

        /// <summary>Notify the platform that this context has lost keyboard focus.</summary>
        public void NotifyFocusLeave()
        {
            _hasFocus = false;
            _adapter.NotifyFocusLeave();
            NotifyFocusLeaveCompleted?.Invoke(this, EventArgs.Empty);
        }

        private void ApplyFocus()
        {
            if (_isReadOnly)
            {
                _adapter.NotifyFocusLeave();
            }
            else
            {
                _adapter.NotifyFocusEnter();
            }
        }

        /// <summary>
        /// Notify the platform adapter that layout bounds or control geometry changed.
        /// Mirrors WinUI's `NotifyLayoutChanged` semantics.
        /// </summary>
        public void NotifyLayoutChanged() => _adapter.NotifyLayoutChanged();

        /// <summary>
        /// Notify the platform adapter that the selection changed using explicit caret positions.
        /// Mirrors WinUI's `NotifySelectionChanged` semantics.
        /// </summary>
        public void NotifySelectionChanged(CoreTextRange range) => _adapter.NotifySelectionChanged(range);

        /// <summary>
        /// Notify the platform that the host changed its text without the input method: an undo, a paste, a formatter.
        /// Mirrors WinUI's method of the same name. Calls made while handling an event of this context are not needed
        /// and are ignored.
        /// </summary>
        /// <param name="modifiedRange">The text that was replaced, in positions before the change.</param>
        /// <param name="newLength">The length of the text that replaced it.</param>
        /// <param name="newSelection">The selection after the change.</param>
        public void NotifyTextChanged(CoreTextRange modifiedRange, int newLength, CoreTextRange newSelection)
        {
            _adapter.NotifyTextChanged();
            _adapter.NotifySelectionChanged(newSelection);
        }

        /// <summary>
        /// End a composition where it is, for example before the host moves the caret of an editor that does not report
        /// its positions: the composed text stays in the host's text and the input method starts afresh.
        /// </summary>
        /// <returns>
        /// <c>true</c> on macOS, Android and iOS. The adapters for Windows, Linux and the browser cannot do it yet
        /// and return <c>false</c>.
        /// </returns>
        public bool EndComposition() => _adapter.EndComposition();

        /// <summary>
        /// Forward a key event to the platform IME for processing.
        /// Returns <c>true</c> if the IME consumed the key (caller should suppress normal handling).
        /// </summary>
        /// <param name="virtualKey">The virtual key code (cast from WPF's System.Windows.Input.Key).</param>
        /// <param name="shiftPressed">Whether the Shift modifier is active.</param>
        /// <param name="controlPressed">Whether the Control modifier is active.</param>
        /// <param name="unicodeKey">Optional Unicode character for keys that map to VirtualKey.None.</param>
        public bool ProcessKeyEvent(int virtualKey, bool shiftPressed, bool controlPressed, char? unicodeKey = null)
            => _adapter.ProcessKeyEvent(virtualKey, shiftPressed, controlPressed, unicodeKey);

        /// <inheritdoc />
        public void Dispose() => _adapter.Dispose();

        // ----- Internal raise helpers (called by adapters) -----

        /// <summary>Raise the <see cref="TextRequested"/> event.</summary>
        public void RaiseTextRequested(CoreTextTextRequestedEventArgs e)
        {
            TextRequested?.Invoke(this, e);
            e.Request.Close();
        }

        /// <summary>Raise the <see cref="TextUpdating"/> event.</summary>
        public void RaiseTextUpdating(CoreTextTextUpdatingEventArgs e) => UpdateText(e, isFinal: false);

        /// <summary>Raises <see cref="TextUpdating"/>, and remembers what is composed.</summary>
        /// <param name="e">The update.</param>
        /// <param name="isFinal">Whether the text is what the input method made of the composed text.</param>
        /// <param name="reading">The text before its conversion, when the input method gives it.</param>
        /// <returns><c>false</c> when the host left its text as it was.</returns>
        internal bool UpdateText(CoreTextTextUpdatingEventArgs e, bool isFinal, string? reading = null)
        {
            if (IsReadOnly)
            {
                e.Result = CoreTextTextUpdatingResult.Failed;
                return false;
            }

            TextUpdating?.Invoke(this, e);
            if (e.Result != CoreTextTextUpdatingResult.Succeeded)
            {
                return false;
            }

            if (_isComposing)
            {
                _composedRange = new CoreTextRange(e.Range.StartCaretPosition, e.Range.StartCaretPosition + e.NewText.Length);
                if (isFinal)
                {
                    _preconversionString = string.IsNullOrEmpty(reading) ? _composedText : reading;
                }
                else if (e.NewText.Length > 0)
                {
                    // An input method can empty the composition right before it gives the final text.
                    _preconversionString = _composedText = e.NewText;
                }
            }

            return true;
        }

        /// <summary>Raise the <see cref="SelectionRequested"/> event.</summary>
        public void RaiseSelectionRequested(CoreTextSelectionRequestedEventArgs e)
        {
            SelectionRequested?.Invoke(this, e);
            e.Request.Close();
        }

        /// <summary>Raise the <see cref="SelectionUpdating"/> event.</summary>
        public void RaiseSelectionUpdating(CoreTextSelectionUpdatingEventArgs e) => SelectionUpdating?.Invoke(this, e);

        /// <summary>Raise the <see cref="LayoutRequested"/> event.</summary>
        public void RaiseLayoutRequested(CoreTextLayoutRequestedEventArgs e)
        {
            LayoutRequested?.Invoke(this, e);
            e.Request.Close();
        }

        /// <summary>Raise the <see cref="CompositionStarted"/> event.</summary>
        public void RaiseCompositionStarted()
        {
            _isComposing = true;
            _composedText = _preconversionString = string.Empty;
            _composedRange = default;
            CompositionStarted?.Invoke(this, new CoreTextCompositionStartedEventArgs());
        }

        /// <summary>Raise the <see cref="CompositionCompleted"/> event.</summary>
        public void RaiseCompositionCompleted()
        {
            bool leftText = _isComposing && _composedRange.EndCaretPosition > _composedRange.StartCaretPosition;
            _isComposing = false;
            CompositionCompleted?.Invoke(this, leftText
                ? new CoreTextCompositionCompletedEventArgs([new CoreTextCompositionSegment(_composedRange, _preconversionString)])
                : new CoreTextCompositionCompletedEventArgs());
        }

        /// <summary>Raise the <see cref="FormatUpdating"/> event.</summary>
        public void RaiseFormatUpdating(CoreTextFormatUpdatingEventArgs e) => FormatUpdating?.Invoke(this, e);

        /// <summary>Raise the <see cref="FocusRemoved"/> event.</summary>
        public void RaiseFocusRemoved() => FocusRemoved?.Invoke(this, EventArgs.Empty);

        /// <summary>Raise the <see cref="CommandReceived"/> event.</summary>
        public void RaiseCommandReceived(CoreTextCommandReceivedEventArgs e) => CommandReceived?.Invoke(this, e);

        internal bool IsInputActiveNow()
        {
            if (IsInputActive is null)
            {
                return true;
            }

            try
            {
                return IsInputActive();
            }
            catch
            {
                return false;
            }
        }
    }
}
