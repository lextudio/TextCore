using System;
using Android.Content;
using Android.Runtime;
using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Java.Lang;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// Android adapter: the on-screen keyboard talks to the view that draws the text through an
    /// <see cref="IInputConnection"/>, which this adapter makes.
    /// </summary>
    internal sealed class AndroidTextInputAdapter : IPlatformTextInputAdapter
    {
        private readonly View _view;
        private readonly CoreTextEditContext _context;
        private readonly TouchKeyboardSession _session;
        private readonly InputConnections _connections = new();
        private bool _focused;
        private bool _disconnecting;
        private bool _reportPending;
        private bool _disposed;

        public AndroidTextInputAdapter(View view, CoreTextEditContext context)
        {
            _view = view;
            _context = context;
            _session = new TouchKeyboardSession(context);
            _session.Changed += ScheduleReport;
        }

        private InputMethodManager? InputMethods =>
            _view.Context?.GetSystemService(Context.InputMethodService).JavaCast<InputMethodManager>();

        /// <summary>A view, not a window handle, takes the keyboard on Android.</summary>
        public bool Attach(nint windowHandle, nint displayHandle, CoreTextEditContext context) => false;

        // The keyboards draw their candidates themselves, not at the caret.
        public void NotifyCaretRectChanged(double x, double y, double width, double height, double scale) { }

        public void NotifySelectionChanged(CoreTextRange range)
        {
            if (_focused)
            {
                bool composing = _session.IsComposing;
                _session.OnSelectionChanged(range);
                RestartIfUnseenCompositionEnded(composing);
            }
        }

        public void NotifyTextChanged()
        {
            if (_focused)
            {
                _session.OnHostChanged();
            }
        }

        public void NotifyFocusEnter()
        {
            if (_disposed)
            {
                return;
            }

            // Also for another element of the same view: the keyboard reads its kind of text when it reconnects.
            _focused = true;
            _view.RequestFocus();
            Restart(_session.IsComposing);
            _session.Start();
            if (_context.InputPaneDisplayPolicy == CoreTextInputPaneDisplayPolicy.Automatic)
            {
                InputMethods?.ShowSoftInput(_view, ShowFlags.Implicit);
            }
        }

        public void NotifyFocusLeave()
        {
            if (!_focused)
            {
                return;
            }

            _focused = false;
            _session.EndComposition();
            _connections.Disconnect();
            if (_context.InputPaneDisplayPolicy == CoreTextInputPaneDisplayPolicy.Automatic)
            {
                InputMethods?.HideSoftInputFromWindow(_view.WindowToken, HideSoftInputFlags.None);
            }

            InputMethods?.RestartInput(_view);
        }

        public bool EndComposition()
        {
            if (_session.IsComposing)
            {
                _session.EndComposition();
                Restart(true);
            }

            return true;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                NotifyFocusLeave();
                _disposed = true;
            }
        }

        // The keyboard cannot see where a caret went whose text it does not know, so it has to start again.
        private void RestartIfUnseenCompositionEnded(bool wasComposing)
        {
            if (wasComposing && !_session.IsComposing && _session.Known is null)
            {
                Restart(true);
            }
        }

        // An input method takes the new connection of a view for the same text, and puts what it was composing there.
        // Without a connection in between, it ends the composition first.
        private void Restart(bool composing)
        {
            _connections.Disconnect();
            if (InputMethods is not { } inputMethods)
            {
                return;
            }

            if (composing)
            {
                _disconnecting = true;
                try
                {
                    inputMethods.RestartInput(_view);
                }
                finally
                {
                    _disconnecting = false;
                }
            }

            inputMethods.RestartInput(_view);
        }

        // Once for all the edits of one message, as an EditText does after a batch.
        private void ScheduleReport()
        {
            if (_reportPending)
            {
                return;
            }

            _reportPending = _view.Post(() =>
            {
                _reportPending = false;
                if (!_connections.Any || _session.Known is not { } document)
                {
                    return;
                }

                InputMethods?.UpdateSelection(
                    _view,
                    document.SelectionStart,
                    document.SelectionEnd,
                    _session.IsComposing ? _session.CompositionStart : -1,
                    _session.IsComposing ? _session.CompositionEnd : -1);
            });
        }

        public IInputConnection? CreateInputConnection(EditorInfo? info)
        {
            if (!_focused || _disconnecting || _disposed || info is null)
            {
                return null;
            }

            TouchKeyboardSession.Document? document = _session.GetDocument();
            info.InputType = GetInputType(document != null);
            info.ImeOptions = (ImeFlags)(int)(_context.AcceptsReturn ? ImeAction.None
                : _context.InputScope.GetKeyboard() == KeyboardKind.Search ? ImeAction.Search : ImeAction.Done) | ImeFlags.NoExtractUi;
            if (_context.InputScope.GetKeyboard() == KeyboardKind.Private && OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                info.ImeOptions |= ImeFlags.NoPersonalizedLearning;
            }

            info.InitialSelStart = document?.SelectionStart ?? -1;
            info.InitialSelEnd = document?.SelectionEnd ?? -1;
            return new Connection(this);
        }

        private InputTypes GetInputType(bool seesText)
        {
            InputTypes type = _context.InputScope.GetKeyboard() switch
            {
                KeyboardKind.Password => InputTypes.ClassText | InputTypes.TextVariationPassword,
                KeyboardKind.PinDigits => InputTypes.ClassNumber | InputTypes.NumberVariationPassword,
                KeyboardKind.Digits => InputTypes.ClassNumber,
                KeyboardKind.Number => InputTypes.ClassNumber | InputTypes.NumberFlagDecimal | InputTypes.NumberFlagSigned,
                KeyboardKind.Phone => InputTypes.ClassPhone,
                KeyboardKind.Email => InputTypes.ClassText | InputTypes.TextVariationEmailAddress,
                KeyboardKind.Url => InputTypes.ClassText | InputTypes.TextVariationUri,
                KeyboardKind.Plain or KeyboardKind.Private => InputTypes.ClassText | InputTypes.TextFlagNoSuggestions,
                _ when !_context.IsTextPredictionEnabled => InputTypes.ClassText | InputTypes.TextFlagNoSuggestions,
                KeyboardKind.Search => InputTypes.ClassText | (seesText ? InputTypes.TextFlagAutoCorrect : 0),
                // Correcting a word takes the text around the caret.
                _ => InputTypes.ClassText | InputTypes.TextFlagCapSentences | (seesText ? InputTypes.TextFlagAutoCorrect : 0),
            };
            if (_context.AcceptsReturn && (type & InputTypes.MaskClass) == InputTypes.ClassText)
            {
                type |= InputTypes.TextFlagMultiLine;
            }

            return type;
        }

        /// <summary>What the keyboard calls. A connection that was closed or replaced still gets a last call; it does nothing.</summary>
        private sealed class Connection : BaseInputConnection
        {
            private readonly AndroidTextInputAdapter _adapter;
            private readonly InputConnections.Entry _entry;

            public Connection(AndroidTextInputAdapter adapter)
                : base(adapter._view, false)
            {
                _adapter = adapter;
                _entry = adapter._connections.Open();
            }

            public override void CloseConnection() => _entry.Close(base.CloseConnection);

            private TouchKeyboardSession Session => _adapter._session;

            private bool Edit(Action<TouchKeyboardSession> edit)
            {
                if (!_entry.IsOpen || !_adapter._context.IsInputActiveNow())
                {
                    return false;
                }

                edit(Session);
                _adapter.ScheduleReport();
                return true;
            }

            private TouchKeyboardSession.Document? GetDocument() =>
                _entry.IsOpen ? Session.GetDocument() : null;

            public override bool CommitText(ICharSequence? text, int newCursorPosition)
            {
                string value = text?.ToString() ?? string.Empty;
                return Edit(session =>
                {
                    if (value == "\n" && !session.IsComposing && session.Command("insertNewline:"))
                    {
                        return;
                    }

                    session.Commit(value);
                });
            }

            public override bool SetComposingText(ICharSequence? text, int newCursorPosition)
            {
                string value = text?.ToString() ?? string.Empty;
                return Edit(session => session.Compose(value, value.Length, value.Length));
            }

            public override bool SetComposingRegion(int start, int end) => Edit(session => session.ComposeOver(start, end));

            public override bool FinishComposingText() => Edit(session => session.EndComposition());

            public override bool DeleteSurroundingText(int beforeLength, int afterLength) =>
                Edit(session => session.DeleteAround(beforeLength, afterLength));

            // Android 14: a suggestion replaces a word in place. The base class would edit its own, empty, text.
            public override bool ReplaceText(int start, int end, ICharSequence text, int newCursorPosition, TextAttribute? textAttribute)
            {
                string value = text?.ToString() ?? string.Empty;
                return Edit(session => session.ReplaceRange(start, end, value));
            }

            public override bool SetSelection(int start, int end) => Edit(session => session.Select(start, end));

            public override ICharSequence? GetTextBeforeCursorFormatted(int n, [GeneratedEnum] GetTextFlags flags)
            {
                if (GetDocument() is not { } document)
                {
                    return ToJava(Tail(Session.ComposedText, n));
                }

                return ToJava(Tail(document.Text[..document.SelectionStart], n));
            }

            public override ICharSequence? GetTextAfterCursorFormatted(int n, [GeneratedEnum] GetTextFlags flags)
            {
                if (GetDocument() is not { } document)
                {
                    return ToJava(string.Empty);
                }

                int length = System.Math.Clamp(n, 0, document.Text.Length - document.SelectionEnd);
                return ToJava(document.Text.Substring(document.SelectionEnd, length));
            }

            public override ICharSequence? GetSelectedTextFormatted([GeneratedEnum] GetTextFlags flags) =>
                GetDocument() is { } document && document.SelectionEnd > document.SelectionStart
                    ? ToJava(document.Text[document.SelectionStart..document.SelectionEnd])
                    : null;

            public override ExtractedText? GetExtractedText(ExtractedTextRequest? request, [GeneratedEnum] GetTextFlags flags) =>
                GetDocument() is { } document
                    ? new ExtractedText
                    {
                        Text = ToJava(document.Text),
                        StartOffset = 0,
                        PartialStartOffset = -1,
                        PartialEndOffset = -1,
                        SelectionStart = document.SelectionStart,
                        SelectionEnd = document.SelectionEnd,
                    }
                    : null;

            public override bool PerformEditorAction([GeneratedEnum] ImeAction actionCode) => Edit(session =>
            {
                session.EndComposition();
                session.Command("insertNewline:");
            });

            // A key goes to the view, as one of a hardware keyboard does. A modifier alone leaves the composition.
            public override bool SendKeyEvent(KeyEvent? e)
            {
                if (e is null)
                {
                    return false;
                }

                if (e.Action == KeyEventActions.Down && !KeyEvent.IsModifierKey(e.KeyCode))
                {
                    Edit(session => session.EndComposition());
                }

                return base.SendKeyEvent(e);
            }

            private static string Tail(string text, int length) => text[^System.Math.Clamp(length, 0, text.Length)..];

            private static Java.Lang.String ToJava(string text) => new(text);
        }
    }
}
