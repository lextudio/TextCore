using System;
using CoreGraphics;
using Foundation;
using UIKit;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// UITextInput over the host's text. Its document is the host's, or only the text being composed when the host does
    /// not show its text; positions count from the start of that document.
    /// </summary>
    internal sealed class IosTextInputView : UIView, IUITextInput
    {
        // For a host that shows and hides the keyboard itself: the view is the first responder without one.
        private static readonly UIView s_noKeyboard = new(CGRect.Empty);

        private readonly CoreTextEditContext _context;
        private readonly TouchKeyboardSession _session;
        private UITextInputStringTokenizer? _tokenizer;
        private int _markedSelectionStart;
        private int _markedSelectionEnd;
        private bool _announcing;

        public IosTextInputView(CoreTextEditContext context, TouchKeyboardSession session)
            : base(new CGRect(0, 0, 1, 1))
        {
            _context = context;
            _session = session;
            _session.Changed += OnHostChanged;
            BackgroundColor = UIColor.Clear;
            AccessibilityElementsHidden = true;
        }

        public CGRect Caret { get; set; }

        public bool TakesKeyboard { get; set; }

        public override bool CanBecomeFirstResponder => TakesKeyboard;

        public override UIView? InputView =>
            _context.InputPaneDisplayPolicy == CoreTextInputPaneDisplayPolicy.Manual ? s_noKeyboard : null;

        // Touches belong to the host's view.
        public override bool PointInside(CGPoint point, UIEvent? uievent) => false;

        /// <summary>UIKit drops the composition it holds when the text and the selection change without it.</summary>
        public void RestartKeyboard()
        {
            InputDelegate?.SelectionWillChange(this);
            InputDelegate?.TextWillChange(this);
            InputDelegate?.TextDidChange(this);
            InputDelegate?.SelectionDidChange(this);
        }

        // The host has changed already, but UIKit must still see the state before it when it is told that a change is
        // coming: it then accepts a pending correction, for which it reads the selection and collapses it. Until the
        // session's known document moves on, the selection reads as UIKit last saw it, and what UIKit selects is dropped.
        private void OnHostChanged()
        {
            _announcing = true;
            try
            {
                InputDelegate?.SelectionWillChange(this);
                InputDelegate?.TextWillChange(this);
            }
            finally
            {
                _announcing = false;
            }

            InputDelegate?.TextDidChange(this);
            InputDelegate?.SelectionDidChange(this);
        }

        private bool Accepts => TakesKeyboard && _context.IsInputActiveNow();

        // Where position 0 of UIKit's document is in the host's text.
        private (string Text, int Origin) Document() =>
            _session.GetDocument() is { } document
                ? (document.Text, 0)
                : (_session.ComposedText, _session.IsComposing ? _session.CompositionStart : 0);

        private int DocumentLength => Document().Text.Length;

        [Export("hasText")]
        public bool HasText => true;

        [Export("insertText:")]
        public void InsertText(string text)
        {
            if (!Accepts)
            {
                return;
            }

            if (text == "\n")
            {
                _session.EndComposition();
                if (_session.Command("insertNewline:"))
                {
                    return;
                }
            }

            _session.Commit(text);
        }

        [Export("deleteBackward")]
        public void DeleteBackward()
        {
            if (!Accepts)
            {
                return;
            }

            if (_session.IsComposing)
            {
                string marked = TextInRange(MarkedTextRange!);
                int length = marked.Length == 0 ? 0 : marked.Length - LastCharacterLength(marked);
                SetMarkedText(marked[..length], new NSRange(length, 0));
                return;
            }

            if (!_session.Command("deleteBackward:") && _session.GetDocument() is { } document)
            {
                int start = document.SelectionStart;
                if (start == document.SelectionEnd)
                {
                    start -= start == 0 ? 0 : LastCharacterLength(document.Text[..start]);
                }

                _session.ReplaceRange(start, document.SelectionEnd, string.Empty);
            }
        }

        private static int LastCharacterLength(string text) =>
            text.Length > 1 && char.IsSurrogatePair(text[^2], text[^1]) ? 2 : 1;

        [Export("setMarkedText:selectedRange:")]
        public void SetMarkedText(string? markedText, NSRange selectedRange)
        {
            if (!Accepts)
            {
                return;
            }

            string text = markedText ?? string.Empty;
            _markedSelectionStart = (int)Math.Clamp((long)selectedRange.Location, 0, text.Length);
            _markedSelectionEnd = (int)Math.Clamp((long)_markedSelectionStart + selectedRange.Length, _markedSelectionStart, text.Length);
            _session.Compose(text, _markedSelectionStart, _markedSelectionEnd);
        }

        [Export("unmarkText")]
        public void UnmarkText() => _session.EndComposition();

        [Export("markedTextRange")]
        public UITextRange? MarkedTextRange
        {
            get
            {
                if (!_session.IsComposing)
                {
                    return null;
                }

                int origin = Document().Origin;
                return TextRange.Create(_session.CompositionStart - origin, _session.CompositionEnd - origin);
            }
        }

        [Export("markedTextStyle")]
        public NSDictionary? MarkedTextStyle { get; set; }

        [Export("selectedTextRange")]
        public UITextRange? SelectedTextRange
        {
            get
            {
                if (_session.IsComposing)
                {
                    int start = _session.CompositionStart - Document().Origin;
                    return TextRange.Create(start + _markedSelectionStart, start + _markedSelectionEnd);
                }

                return (_announcing ? _session.Known : _session.GetDocument()) is { } document
                    ? TextRange.Create(document.SelectionStart, document.SelectionEnd)
                    : TextRange.Create(0, 0);
            }
            set
            {
                if (!_announcing && Accepts && !_session.IsComposing && value is TextRange range)
                {
                    _session.Select(range.StartOffset, range.EndOffset);
                }
            }
        }

        [Export("textInRange:")]
        public string TextInRange(UITextRange range)
        {
            string text = Document().Text;
            (int start, int end) = TextRange.Bounds(range, text.Length);
            return text[start..end];
        }

        [Export("replaceRange:withText:")]
        public void ReplaceText(UITextRange range, string text)
        {
            if (Accepts)
            {
                (int start, int end) = TextRange.Bounds(range, DocumentLength);
                _session.ReplaceRange(start, end, text);
            }
        }

        [Export("beginningOfDocument")]
        public UITextPosition BeginningOfDocument => new TextPosition(0);

        [Export("endOfDocument")]
        public UITextPosition EndOfDocument => new TextPosition(DocumentLength);

        [Export("textRangeFromPosition:toPosition:")]
        public UITextRange? GetTextRange(UITextPosition fromPosition, UITextPosition toPosition) =>
            TextRange.Create(TextPosition.Of(fromPosition), TextPosition.Of(toPosition));

        [Export("positionFromPosition:offset:")]
        public UITextPosition? GetPosition(UITextPosition fromPosition, nint offset)
        {
            long position = TextPosition.Of(fromPosition) + offset;
            return position < 0 || position > DocumentLength ? null : new TextPosition((int)position);
        }

        [Export("positionFromPosition:inDirection:offset:")]
        public UITextPosition? GetPosition(UITextPosition fromPosition, UITextLayoutDirection inDirection, nint offset) =>
            GetPosition(fromPosition, IsBackward(inDirection) ? -offset : offset);

        [Export("comparePosition:toPosition:")]
        public NSComparisonResult ComparePosition(UITextPosition first, UITextPosition second) =>
            TextPosition.Of(first).CompareTo(TextPosition.Of(second)) switch
            {
                < 0 => NSComparisonResult.Ascending,
                > 0 => NSComparisonResult.Descending,
                _ => NSComparisonResult.Same,
            };

        [Export("offsetFromPosition:toPosition:")]
        public nint GetOffsetFromPosition(UITextPosition fromPosition, UITextPosition toPosition) =>
            TextPosition.Of(toPosition) - TextPosition.Of(fromPosition);

        [Export("positionWithinRange:farthestInDirection:")]
        public UITextPosition? GetPositionWithinRange(UITextRange range, UITextLayoutDirection direction)
        {
            (int start, int end) = TextRange.Bounds(range, DocumentLength);
            return new TextPosition(IsBackward(direction) ? start : end);
        }

        [Export("characterRangeByExtendingPosition:inDirection:")]
        public UITextRange? GetCharacterRange(UITextPosition byExtendingPosition, UITextLayoutDirection direction)
        {
            int position = TextPosition.Of(byExtendingPosition);
            return IsBackward(direction) ? TextRange.Create(0, position) : TextRange.Create(position, DocumentLength);
        }

        private static bool IsBackward(UITextLayoutDirection direction) =>
            direction is UITextLayoutDirection.Left or UITextLayoutDirection.Up;

        [Export("baseWritingDirectionForPosition:inDirection:")]
        public NSWritingDirection GetBaseWritingDirection(UITextPosition forPosition, UITextStorageDirection direction) =>
            NSWritingDirection.LeftToRight;

        [Export("setBaseWritingDirection:forRange:")]
        public void SetBaseWritingDirectionforRange(NSWritingDirection writingDirection, UITextRange range) { }

        // The candidates of a hardware keyboard's input method open at the caret.
        [Export("firstRectForRange:")]
        public CGRect GetFirstRectForRange(UITextRange range) => Caret;

        [Export("caretRectForPosition:")]
        public CGRect GetCaretRectForPosition(UITextPosition? position) => Caret;

        [Export("selectionRectsForRange:")]
        public UITextSelectionRect[] GetSelectionRects(UITextRange range) => [];

        [Export("closestPositionToPoint:")]
        public UITextPosition? GetClosestPositionToPoint(CGPoint point) => new TextPosition(CaretOffset);

        [Export("closestPositionToPoint:withinRange:")]
        public UITextPosition? GetClosestPositionToPoint(CGPoint point, UITextRange withinRange) => new TextPosition(CaretOffset);

        private int CaretOffset => _session.GetDocument()?.SelectionEnd ?? _session.ComposedText.Length;

        [Export("characterRangeAtPoint:")]
        public UITextRange? GetCharacterRangeAtPoint(CGPoint point) => null;

        [Export("inputDelegate")]
        public IUITextInputDelegate? InputDelegate { get; set; }

        [Export("tokenizer")]
        public IUITextInputTokenizer Tokenizer => _tokenizer ??= new UITextInputStringTokenizer(this);

        // ----- The kind of keyboard -----

        private bool IsProse => _context.IsTextPredictionEnabled &&
            _context.InputScope.GetKeyboard() == KeyboardKind.Text;

        // Correcting a word takes the text around the caret.
        private bool Corrects => IsProse && _session.GetDocument() != null;

        [Export("keyboardType")]
        public UIKeyboardType KeyboardType => _context.InputScope.GetKeyboard() switch
        {
            KeyboardKind.Digits or KeyboardKind.PinDigits => UIKeyboardType.NumberPad,
            KeyboardKind.Number => UIKeyboardType.DecimalPad,
            KeyboardKind.Phone => UIKeyboardType.PhonePad,
            KeyboardKind.Email => UIKeyboardType.EmailAddress,
            KeyboardKind.Url => UIKeyboardType.Url,
            _ => UIKeyboardType.Default,
        };

        [Export("secureTextEntry")]
        public bool SecureTextEntry => _context.InputScope.IsSecret();

        [Export("autocorrectionType")]
        public UITextAutocorrectionType AutocorrectionType =>
            Corrects ? UITextAutocorrectionType.Default : UITextAutocorrectionType.No;

        [Export("spellCheckingType")]
        public UITextSpellCheckingType SpellCheckingType =>
            Corrects ? UITextSpellCheckingType.Default : UITextSpellCheckingType.No;

        [Export("autocapitalizationType")]
        public UITextAutocapitalizationType AutocapitalizationType =>
            IsProse ? UITextAutocapitalizationType.Sentences : UITextAutocapitalizationType.None;

        [Export("smartQuotesType")]
        public UITextSmartQuotesType SmartQuotesType =>
            _context.IsTextPredictionEnabled ? UITextSmartQuotesType.Default : UITextSmartQuotesType.No;

        [Export("smartDashesType")]
        public UITextSmartDashesType SmartDashesType =>
            _context.IsTextPredictionEnabled ? UITextSmartDashesType.Default : UITextSmartDashesType.No;

        [Export("returnKeyType")]
        public UIReturnKeyType ReturnKeyType => _context.AcceptsReturn ? UIReturnKeyType.Default
            : _context.InputScope.GetKeyboard() == KeyboardKind.Search ? UIReturnKeyType.Search : UIReturnKeyType.Done;

        private sealed class TextPosition(int offset) : UITextPosition
        {
            public int Offset { get; } = offset;

            public static int Of(UITextPosition? position) => (position as TextPosition)?.Offset ?? 0;
        }

        private sealed class TextRange(TextPosition start, TextPosition end) : UITextRange
        {
            public int StartOffset => start.Offset;

            public int EndOffset => end.Offset;

            public override UITextPosition Start => start;

            public override UITextPosition End => end;

            public override bool IsEmpty => start.Offset == end.Offset;

            public static TextRange Create(int a, int b) =>
                new(new TextPosition(Math.Min(a, b)), new TextPosition(Math.Max(a, b)));

            public static (int Start, int End) Bounds(UITextRange? range, int length)
            {
                if (range is not TextRange known)
                {
                    return (0, length);
                }

                int start = Math.Clamp(known.StartOffset, 0, length);
                return (start, Math.Clamp(known.EndOffset, start, length));
            }
        }
    }
}
