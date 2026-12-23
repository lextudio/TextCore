using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>Event arguments that tell the host which text is being composed, so it can underline it.</summary>
    public class CoreTextFormatUpdatingEventArgs : EventArgs
    {
        /// <summary>Creates a new instance for the range being composed.</summary>
        public CoreTextFormatUpdatingEventArgs(CoreTextRange range) => Range = range;

        /// <summary>The text to underline. An empty range means that nothing is being composed any more.</summary>
        public CoreTextRange Range { get; }
    }
}
