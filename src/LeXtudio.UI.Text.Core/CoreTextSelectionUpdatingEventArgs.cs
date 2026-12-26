using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>Event arguments used when updating the current selection.</summary>
    public sealed class CoreTextSelectionUpdatingEventArgs : EventArgs
    {
        /// <summary>The proposed new start offset for the selection.</summary>
        public int NewStart { get; set; }

        /// <summary>The proposed new length for the selection.</summary>
        public int NewLength { get; set; }

        /// <summary>
        /// Compatibility alias: WinUI exposes a `Selection` that is a `CoreTextRange`.
        /// Map this to the existing `NewStart`/`NewLength` fields for source compatibility.
        /// </summary>
        public CoreTextRange Selection
        {
            get => new CoreTextRange(NewStart, NewStart + NewLength);
            set
            {
                NewStart = value.StartCaretPosition;
                NewLength = System.Math.Max(0, value.EndCaretPosition - value.StartCaretPosition);
            }
        }

        /// <summary>
        /// Set it to <see cref="CoreTextSelectionUpdatingResult.Failed"/> when the selection stays as it was: the input
        /// method then reads it again.
        /// </summary>
        public CoreTextSelectionUpdatingResult Result { get; set; }

        /// <summary>Always <c>false</c>: the selection is the host's to change, now or later.</summary>
        public bool IsCanceled => false;

        /// <summary>
        /// Gets a deferral. Nothing waits for it: <see cref="Result"/> counts as it is when the handler returns.
        /// </summary>
        public CoreTextDeferral GetDeferral() => new();
    }
}
