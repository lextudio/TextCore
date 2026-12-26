using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>What kind of text a <see cref="CoreTextEditContext.FormatUpdating"/> event is about.</summary>
    public enum CoreTextFormatUpdatingReason
    {
        /// <summary>Not known, or nothing is being composed any more.</summary>
        None = 0,

        /// <summary>Text being composed that is not converted yet.</summary>
        CompositionUnconverted = 1,

        /// <summary>Text being composed that is converted.</summary>
        CompositionConverted = 2,

        /// <summary>The part of the composition the user is working on, not converted.</summary>
        CompositionTargetUnconverted = 3,

        /// <summary>The part of the composition the user is working on, converted.</summary>
        CompositionTargetConverted = 4,
    }

    /// <summary>What a host made of <see cref="CoreTextEditContext.FormatUpdating"/>.</summary>
    public enum CoreTextFormatUpdatingResult
    {
        /// <summary>The host shows the format.</summary>
        Succeeded = 0,

        /// <summary>The host does not show it. The input method goes on in the same way.</summary>
        Failed = 1,
    }

    /// <summary>Event arguments that tell the host which text is being composed, so it can underline it.</summary>
    public sealed class CoreTextFormatUpdatingEventArgs : EventArgs
    {
        /// <summary>Creates a new instance for the range being composed.</summary>
        public CoreTextFormatUpdatingEventArgs(CoreTextRange range)
            : this(range, CoreTextFormatUpdatingReason.None)
        {
        }

        /// <summary>Creates a new instance for a range and the kind of text it holds.</summary>
        public CoreTextFormatUpdatingEventArgs(CoreTextRange range, CoreTextFormatUpdatingReason reason)
        {
            Range = range;
            Reason = reason;
        }

        /// <summary>The text to underline. An empty range means that nothing is being composed any more.</summary>
        public CoreTextRange Range { get; }

        /// <summary>
        /// The kind of text in the range. On-screen keyboards do not tell whether they have converted it, so the range of a
        /// composition is always <see cref="CoreTextFormatUpdatingReason.CompositionUnconverted"/>.
        /// </summary>
        public CoreTextFormatUpdatingReason Reason { get; }

        /// <summary>Whether the host shows the format.</summary>
        public CoreTextFormatUpdatingResult Result { get; set; }

        /// <summary>Always <c>false</c>.</summary>
        public bool IsCanceled => false;

        /// <summary>Gets a deferral. Nothing waits for it.</summary>
        public CoreTextDeferral GetDeferral() => new();
    }
}
