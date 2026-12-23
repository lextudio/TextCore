using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// The part of the Android and iOS adapters that is the same on both: what is being composed, and the edits an
    /// on-screen keyboard makes, as events of the <see cref="CoreTextEditContext"/>.
    /// </summary>
    /// <remarks>
    /// These keyboards ask for the text around the caret at any time. A host that answers
    /// <see cref="CoreTextEditContext.TextRequested"/> gets autocorrection and suggestions. For any other host (a code
    /// editor, a password box) the keyboard sees nothing but the text it is composing; the ranges then count from the
    /// selection the host reports, or from 0 when it reports none.
    /// </remarks>
    internal sealed class TouchKeyboardSession
    {
        private readonly CoreTextEditContext _context;
        private Document? _known;
        private string _composed = string.Empty;
        private int _selectionStart;
        private int _selectionEnd;
        private bool _updating;

        /// <summary>The host's text and selection.</summary>
        internal sealed record Document(string Text, int SelectionStart, int SelectionEnd);

        public TouchKeyboardSession(CoreTextEditContext context) => _context = context;

        /// <summary>The host changed its text or selection itself, so the keyboard has to read them again.</summary>
        public event Action? Changed;

        public bool IsComposing { get; private set; }

        public int CompositionStart { get; private set; }

        public int CompositionLength { get; private set; }

        public int CompositionEnd => CompositionStart + CompositionLength;

        /// <summary>What is being composed, for a host that does not show its text; otherwise it is in the document.</summary>
        public string ComposedText => IsComposing ? _composed : string.Empty;

        /// <summary>The host's document as the keyboard last knew it.</summary>
        public Document? Known => _known;

        /// <summary>The host's text and selection now, or null when it keeps its text to itself.</summary>
        public Document? GetDocument()
        {
            if (_context.InputScope == CoreTextInputScope.Password)
            {
                return null;
            }

            var request = new CoreTextTextRequest(string.Empty);
            request.Range.EndCaretPosition = int.MaxValue;
            _context.RaiseTextRequested(new CoreTextTextRequestedEventArgs(request));
            if (!request.IsTextAvailable || request.Text is not { } text)
            {
                return null;
            }

            (int start, int end) = GetSelection();
            start = Math.Clamp(start, 0, text.Length);
            return new Document(text, start, Math.Clamp(end, start, text.Length));
        }

        /// <summary>The selection the host reports; without an answer, the one that the last edit left.</summary>
        public (int Start, int End) GetSelection()
        {
            var request = new CoreTextSelectionRequest
            {
                StartCaretPosition = _selectionStart,
                EndCaretPosition = _selectionEnd,
            };
            _context.RaiseSelectionRequested(new CoreTextSelectionRequestedEventArgs(request));
            _selectionStart = Math.Max(0, Math.Min(request.StartCaretPosition, request.EndCaretPosition));
            _selectionEnd = Math.Max(_selectionStart, Math.Max(request.StartCaretPosition, request.EndCaretPosition));
            return (_selectionStart, _selectionEnd);
        }

        /// <summary>The context got the focus, or the host focused another element with it.</summary>
        public void Start()
        {
            EndComposition();
            _known = GetDocument();
        }

        /// <summary>Replaces the composition, or the selection when nothing is composed, with text still being composed.</summary>
        /// <param name="text">The text; empty when the input method dropped what it was composing.</param>
        /// <param name="selectionStart">The start of the selection within the text.</param>
        /// <param name="selectionEnd">The end of the selection within the text.</param>
        public void Compose(string text, int selectionStart, int selectionEnd)
        {
            if (!IsComposing)
            {
                if (text.Length == 0)
                {
                    // Android composes nothing to delete the selection.
                    (int from, int to) = GetSelection();
                    if (to > from)
                    {
                        Replace(from, to, string.Empty, 0, 0);
                    }

                    return;
                }

                (int start, int end) = GetSelection();
                Begin(start, end - start);
            }

            _composed = text;
            int at = CompositionStart;
            int oldEnd = CompositionEnd;
            CompositionLength = text.Length;
            selectionStart = Math.Clamp(selectionStart, 0, text.Length);
            Replace(at, oldEnd, text, selectionStart, Math.Clamp(selectionEnd, selectionStart, text.Length));
            if (text.Length == 0)
            {
                EndComposition();
            }
            else
            {
                RaiseFormat();
            }
        }

        /// <summary>Replaces the composition, or the selection when nothing is composed, with final text.</summary>
        public void Commit(string text)
        {
            if (IsComposing)
            {
                int start = CompositionStart;
                int end = CompositionEnd;
                CompositionLength = text.Length;
                Replace(start, end, text, text.Length, text.Length);
                EndComposition();
                return;
            }

            (int from, int to) = GetSelection();
            if (text.Length > 0 || to > from)
            {
                Replace(from, to, text, text.Length, text.Length);
            }
        }

        /// <summary>The keyboard composes over text that is already there, to correct or complete a word.</summary>
        public void ComposeOver(int start, int end)
        {
            if (GetDocument() is not { } document)
            {
                return;
            }

            (start, end) = Bounds(document, start, end);
            if (IsComposing && start == CompositionStart && end == CompositionEnd)
            {
                return;
            }

            EndComposition();
            if (end > start)
            {
                Begin(start, end - start);
                RaiseFormat();
            }
        }

        /// <summary>Ends the composition; the text stays as the host has it.</summary>
        public void EndComposition()
        {
            if (!IsComposing)
            {
                return;
            }

            IsComposing = false;
            CompositionLength = 0;
            _composed = string.Empty;
            RaiseFormat();
            _context.RaiseCompositionCompleted();
        }

        /// <summary>Replaces a range of the document with final text, such as a word with its correction.</summary>
        public void ReplaceRange(int start, int end, string text)
        {
            if (GetDocument() is not { } document)
            {
                Commit(text);
                return;
            }

            (start, end) = Bounds(document, start, end);
            EndComposition();
            Replace(start, end, text, text.Length, text.Length);
        }

        /// <summary>Selects a range of the document.</summary>
        public void Select(int start, int end)
        {
            if (GetDocument() is not { } document)
            {
                return;
            }

            (start, end) = Bounds(document, start, end);
            Update(() => _context.RaiseSelectionUpdating(
                new CoreTextSelectionUpdatingEventArgs { NewStart = start, NewLength = end - start }));
        }

        /// <summary>
        /// Deletes text around the selection, by position when the host shows its text, else a key at a time.
        /// </summary>
        public void DeleteAround(int before, int after)
        {
            EndComposition();
            before = Math.Max(0, before);
            after = Math.Max(0, after);
            if (GetDocument() is { } document)
            {
                int afterEnd = (int)Math.Min(document.Text.Length, (long)document.SelectionEnd + after);
                if (afterEnd > document.SelectionEnd)
                {
                    int length = document.SelectionEnd - document.SelectionStart;
                    Replace(document.SelectionEnd, afterEnd, string.Empty, -length, 0);
                }

                int beforeStart = Math.Max(0, document.SelectionStart - before);
                if (beforeStart < document.SelectionStart)
                {
                    int length = document.SelectionEnd - document.SelectionStart;
                    Replace(beforeStart, document.SelectionStart, string.Empty, 0, length);
                }

                return;
            }

            for (int i = 0; i < before; i++)
            {
                Command("deleteBackward:");
            }

            for (int i = 0; i < after; i++)
            {
                Command("deleteForward:");
            }
        }

        /// <summary>Raises an editing command, named as on the other platforms ("deleteBackward:", "insertNewline:").</summary>
        /// <returns>Whether the host handled it.</returns>
        public bool Command(string command)
        {
            var args = new CoreTextCommandReceivedEventArgs(command);
            Update(() => _context.RaiseCommandReceived(args));
            return args.Handled;
        }

        /// <summary>The host's selection is now this one.</summary>
        public void OnSelectionChanged(CoreTextRange? range)
        {
            _selectionStart = range is null ? 0 : Math.Max(0, Math.Min(range.StartCaretPosition, range.EndCaretPosition));
            _selectionEnd = range is null ? 0 : Math.Max(_selectionStart, Math.Max(range.StartCaretPosition, range.EndCaretPosition));
            OnHostChanged();
        }

        /// <summary>The host may have changed its text or selection: a change the keyboard did not make ends its composition.</summary>
        public void OnHostChanged()
        {
            if (_updating)
            {
                return;
            }

            Document? document = GetDocument();
            if (document is null)
            {
                bool outside = IsComposing && (_selectionStart < CompositionStart || _selectionEnd > CompositionEnd);
                if (outside || _known != null)
                {
                    _known = null;
                    EndComposition();
                    Changed?.Invoke();
                }

                return;
            }

            if (document != _known)
            {
                EndComposition();
                // Known moves on only after the event: iOS reads the state before the change while it is told of it.
                Changed?.Invoke();
                _known = document;
            }
        }

        private void Begin(int start, int length)
        {
            IsComposing = true;
            CompositionStart = start;
            CompositionLength = length;
            _composed = string.Empty;
            Update(_context.RaiseCompositionStarted);
        }

        private void Replace(int start, int end, string text, int selectionStart, int selectionEnd)
        {
            var args = new CoreTextTextUpdatingEventArgs(text);
            args.Range.StartCaretPosition = start;
            args.Range.EndCaretPosition = end;
            args.NewSelection.StartCaretPosition = start + selectionStart;
            args.NewSelection.EndCaretPosition = start + selectionEnd;
            _selectionStart = args.NewSelection.StartCaretPosition;
            _selectionEnd = args.NewSelection.EndCaretPosition;
            Update(() => _context.RaiseTextUpdating(args));
        }

        // What the host changes while it handles an event is the keyboard's own edit.
        private void Update(Action raise)
        {
            bool nested = _updating;
            _updating = true;
            try
            {
                raise();
            }
            finally
            {
                _updating = nested;
            }

            if (!nested)
            {
                _known = GetDocument();
            }
        }

        private void RaiseFormat() => _context.RaiseFormatUpdating(new CoreTextFormatUpdatingEventArgs(new CoreTextRange
        {
            StartCaretPosition = CompositionStart,
            EndCaretPosition = CompositionEnd,
        }));

        private static (int Start, int End) Bounds(Document document, int start, int end)
        {
            int from = Math.Clamp(Math.Min(start, end), 0, document.Text.Length);
            return (from, Math.Clamp(Math.Max(start, end), from, document.Text.Length));
        }
    }
}
