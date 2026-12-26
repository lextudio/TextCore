using System;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Threading.Tasks;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// Browser (WebAssembly) adapter. A page that draws its own text (a canvas) has no element the browser can send
    /// an input method to, so the adapter adds a hidden <c>textarea</c> to the page, gives it the keyboard focus while
    /// the context has it, and moves it to the caret, which is where the input method opens its candidate window.
    /// The textarea's composition and input events become the context's events.
    /// </summary>
    [SupportedOSPlatform("browser")]
    internal sealed partial class BrowserTextInputAdapter : IPlatformTextInputAdapter
    {
        private const string ModuleName = "LeXtudio.UI.Text.Core/browser-text-input";

        // What the script reports (kind, data).
        private const int CompositionStart = 0;
        private const int CompositionUpdate = 1;
        private const int CompositionEnd = 2;
        private const int Text = 3;
        private const int Command = 4;
        private const int Blur = 5;

        private static Task? s_module;

        private CoreTextEditContext? _context;
        private JSObject? _state;
        private bool _focused;
        private bool _isComposing;
        private int _compositionStart;
        private int _compositionLength;
        private int _selectionStart;
        private int _selectionEnd;
        private bool _disposed;

        /// <summary>A browser has no window handle: <see cref="AttachAsync"/> attaches to an element of the page.</summary>
        public bool Attach(nint windowHandle, nint displayHandle, CoreTextEditContext context) => false;

        /// <summary>
        /// Adds the hidden textarea to the page. Caret positions are relative to the element that
        /// <paramref name="elementSelector"/> finds (the canvas the host draws into), or to the page for null.
        /// </summary>
        public async Task<bool> AttachAsync(string? elementSelector, CoreTextEditContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            if (_disposed || _state != null)
            {
                return false;
            }

            await (s_module ??= ImportModuleAsync()).ConfigureAwait(true);
            if (_disposed)
            {
                return false;
            }

            _state = AttachCore(elementSelector, OnEvent);
            if (_state == null)
            {
                ImeLogging.Log("Browser", $"Attach failed: no element matches '{elementSelector}'.");
                return false;
            }

            _context = context;
            if (_focused)
            {
                FocusCore(_state);
            }

            return true;
        }

        private static Task ImportModuleAsync()
        {
            // The script travels inside the assembly, so the package needs no static web asset.
            string url = "data:text/javascript;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(Script));
            return JSHost.ImportAsync(ModuleName, url);
        }

        /// <inheritdoc />
        public void NotifyCaretRectChanged(double x, double y, double width, double height, double scale)
        {
            if (_state != null)
            {
                SetCaretCore(_state, x, y, width, height);
            }
        }

        /// <inheritdoc />
        public void NotifyFocusEnter()
        {
            _focused = true;
            if (_state != null)
            {
                FocusCore(_state);
            }
        }

        /// <inheritdoc />
        public void NotifyFocusLeave()
        {
            _focused = false;
            if (_state != null)
            {
                BlurCore(_state);
            }
        }

        /// <inheritdoc />
        public void NotifySelectionChanged(CoreTextRange range)
        {
            _selectionStart = range.Low;
            _selectionEnd = range.High;
        }

        private void OnEvent(int kind, string data)
        {
            CoreTextEditContext? context = _context;
            if (_disposed || context == null || !context.IsInputActiveNow())
            {
                return;
            }

            ImeLogging.Log("Browser", $"Event {kind} '{data}'.");
            switch (kind)
            {
                case CompositionStart:
                    BeginComposition(context);
                    break;
                case CompositionUpdate:
                    BeginComposition(context);
                    Update(context, data, isFinal: false);
                    break;
                case CompositionEnd:
                    // The committed text, or nothing when the input method dropped what it was composing.
                    BeginComposition(context);
                    Update(context, data, isFinal: true);
                    EndComposition(context);
                    break;
                case Text:
                    Update(context, data, isFinal: false);
                    break;
                case Command:
                    context.RaiseCommandReceived(new CoreTextCommandReceivedEventArgs(data));
                    break;
                case Blur:
                    if (_isComposing)
                    {
                        EndComposition(context);
                    }

                    if (_focused)
                    {
                        // The page took the focus away (a click elsewhere, another tab), not the host.
                        _focused = false;
                        context.RaiseFocusRemoved();
                    }

                    break;
            }
        }

        private void BeginComposition(CoreTextEditContext context)
        {
            if (_isComposing)
            {
                return;
            }

            _isComposing = true;
            _compositionStart = _selectionStart;
            _compositionLength = _selectionEnd - _selectionStart;
            context.RaiseCompositionStarted();
        }

        // Replaces the text being composed, or the selection when nothing is, as the other adapters do.
        private void Update(CoreTextEditContext context, string text, bool isFinal)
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

            (int oldStart, int oldEnd, int oldLength) = (_selectionStart, _selectionEnd, _compositionLength);
            int caret = start + text.Length;
            _compositionStart = start;
            _compositionLength = text.Length;
            // The expected selection is set before the handlers run, as the macOS adapter does: a host that puts the
            // caret elsewhere tells so with NotifySelectionChanged while it handles the update, and that wins.
            _selectionStart = _selectionEnd = caret;
            if (!context.UpdateText(new CoreTextTextUpdatingEventArgs(text, new(start, end), new(caret, caret)), isFinal))
            {
                _compositionLength = oldLength;
                if (_selectionStart == caret && _selectionEnd == caret)
                {
                    (_selectionStart, _selectionEnd) = (oldStart, oldEnd);
                }
            }
        }

        private void EndComposition(CoreTextEditContext context)
        {
            _isComposing = false;
            _compositionLength = 0;
            context.RaiseCompositionCompleted();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _context = null;
            if (_state != null)
            {
                DetachCore(_state);
                _state.Dispose();
                _state = null;
            }
        }

        [JSImport("attach", ModuleName)]
        private static partial JSObject? AttachCore(
            string? selector,
            [JSMarshalAs<JSType.Function<JSType.Number, JSType.String>>] Action<int, string> onEvent);

        [JSImport("setCaret", ModuleName)]
        private static partial void SetCaretCore(JSObject state, double x, double y, double width, double height);

        [JSImport("focus", ModuleName)]
        private static partial void FocusCore(JSObject state);

        [JSImport("blur", ModuleName)]
        private static partial void BlurCore(JSObject state);

        [JSImport("detach", ModuleName)]
        private static partial void DetachCore(JSObject state);

        // Event kinds: 0 compositionstart, 1 compositionupdate, 2 compositionend, 3 text, 4 command, 5 blur.
        private const string Script = """
            export function attach(selector, onEvent) {
              const host = selector ? document.querySelector(selector) : document.body;
              if (!host) return null;
              const area = document.createElement('textarea');
              for (const [name, value] of [['autocapitalize', 'off'], ['autocomplete', 'off'], ['autocorrect', 'off'],
                ['spellcheck', 'false'], ['tabindex', '-1'], ['data-textcore', '']]) area.setAttribute(name, value);
              // 16px keeps a phone from zooming in on focus; no pointer events, so the page's own element is hit.
              area.style.cssText = 'position:fixed;left:0;top:0;width:1px;height:1em;padding:0;border:0;margin:0;' +
                'outline:none;opacity:0;resize:none;overflow:hidden;white-space:pre;font-size:16px;' +
                'caret-color:transparent;pointer-events:none;';
              document.body.appendChild(area);
              const state = { area, host, composing: false };
              area.addEventListener('compositionstart', () => { state.composing = true; onEvent(0, ''); });
              area.addEventListener('compositionupdate', e => onEvent(1, e.data || ''));
              area.addEventListener('compositionend', e => {
                state.composing = false;
                onEvent(2, e.data || '');
                area.value = '';
              });
              // Text that no composition carries: a key the page did not cancel, an emoji picker, dictation, a
              // virtual keyboard. A paste is the page's own paste event.
              area.addEventListener('beforeinput', e => {
                if (e.isComposing || state.composing) return;
                switch (e.inputType) {
                  case 'deleteContentBackward': onEvent(4, 'deleteBackward:'); e.preventDefault(); break;
                  case 'deleteContentForward': onEvent(4, 'deleteForward:'); e.preventDefault(); break;
                  case 'insertLineBreak':
                  case 'insertParagraph': onEvent(4, 'insertNewline:'); e.preventDefault(); break;
                }
              });
              area.addEventListener('input', e => {
                if (e.isComposing || state.composing) return;
                if ((e.inputType === 'insertText' || e.inputType === 'insertReplacementText' ||
                  e.inputType === 'insertFromDictation') && e.data) onEvent(3, e.data);
                area.value = '';
              });
              area.addEventListener('blur', () => onEvent(5, ''));
              return state;
            }

            export function setCaret(state, x, y, width, height) {
              const origin = state.host === document.body ? { left: 0, top: 0 } : state.host.getBoundingClientRect();
              state.area.style.left = (origin.left + x) + 'px';
              state.area.style.top = (origin.top + y) + 'px';
              state.area.style.height = Math.max(1, height) + 'px';
            }

            export function focus(state) { state.area.focus({ preventScroll: true }); }

            export function blur(state) { state.area.blur(); }

            export function detach(state) { state.area.remove(); }
            """;
    }
}
