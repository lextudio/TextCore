using System;
using System.Collections.Generic;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>Event arguments raised when text composition completes.</summary>
    public sealed class CoreTextCompositionCompletedEventArgs : EventArgs
    {
        /// <summary>Creates a new instance without segments.</summary>
        public CoreTextCompositionCompletedEventArgs()
            : this([])
        {
        }

        internal CoreTextCompositionCompletedEventArgs(IReadOnlyList<CoreTextCompositionSegment> segments) =>
            CompositionSegments = segments;

        /// <summary>
        /// The text the composition left in the document, as one segment; the input methods this package talks to do not
        /// tell the segments apart. Empty when the composition left nothing.
        /// </summary>
        public IReadOnlyList<CoreTextCompositionSegment> CompositionSegments { get; }

        /// <summary>Always <c>false</c>.</summary>
        public bool IsCanceled => false;

        /// <summary>Gets a deferral. Nothing waits for it.</summary>
        public CoreTextDeferral GetDeferral() => new();
    }

    /// <summary>A part of a finished composition.</summary>
    public sealed class CoreTextCompositionSegment
    {
        internal CoreTextCompositionSegment(CoreTextRange range, string preconversionString)
        {
            Range = range;
            PreconversionString = preconversionString;
        }

        /// <summary>
        /// The text before its conversion, such as the pinyin of Chinese characters. On Windows it is the reading the input
        /// method gives. Elsewhere it is the text as it was last composed, which an input method that converts while it
        /// composes has already converted.
        /// </summary>
        public string PreconversionString { get; }

        /// <summary>Where the text is.</summary>
        public CoreTextRange Range { get; }
    }
}
