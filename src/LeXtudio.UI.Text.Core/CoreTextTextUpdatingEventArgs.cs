using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>Event arguments for a text-updating operation.</summary>
    public sealed class CoreTextTextUpdatingEventArgs : EventArgs
    {
        /// <summary>Creates a new instance with the new text.</summary>
        public CoreTextTextUpdatingEventArgs(string newText) => NewText = newText;

        /// <summary>Creates a new instance for the replacement of a range.</summary>
        /// <param name="newText">The new text.</param>
        /// <param name="range">The text it replaces.</param>
        /// <param name="newSelection">The selection after the update.</param>
        public CoreTextTextUpdatingEventArgs(string newText, CoreTextRange range, CoreTextRange newSelection)
            : this(newText)
        {
            Range = range;
            NewSelection = newSelection;
        }

        /// <summary>The new text; the same as <see cref="Text"/>.</summary>
        public string NewText { get; set; }

        /// <summary>The text to replace.</summary>
        public CoreTextRange Range { get; set; }

        /// <summary>The selection after the update.</summary>
        public CoreTextRange NewSelection { get; set; }

        /// <summary>The new text, under the name it has in Windows.</summary>
        public string Text { get => NewText; set => NewText = value; }

        /// <summary>
        /// Set it to <see cref="CoreTextTextUpdatingResult.Failed"/> when the host left its text and selection as they were,
        /// for example because the range is read-only. The input method then goes on from there.
        /// </summary>
        public CoreTextTextUpdatingResult Result { get; set; }

        /// <summary>Always <c>false</c>: typed text is the host's to keep, now or later.</summary>
        public bool IsCanceled => false;

        /// <summary>
        /// Gets a deferral. Nothing waits for it: <see cref="Result"/> counts as it is when the handler returns, and more
        /// text can come before the host has applied this one.
        /// </summary>
        public CoreTextDeferral GetDeferral() => new();
    }
}
