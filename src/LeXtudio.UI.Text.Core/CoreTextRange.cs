using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>A range of text as two caret positions: position 0 is before the first character.</summary>
    public struct CoreTextRange : IEquatable<CoreTextRange>
    {
        /// <summary>The caret position before the first character of the range.</summary>
        public int StartCaretPosition;

        /// <summary>The caret position after the last character of the range.</summary>
        public int EndCaretPosition;

        /// <summary>Initializes a range from its two caret positions.</summary>
        public CoreTextRange(int _StartCaretPosition, int _EndCaretPosition)
        {
            StartCaretPosition = _StartCaretPosition;
            EndCaretPosition = _EndCaretPosition;
        }

        /// <summary>The smaller position, for a range whose ends the host gave in either order.</summary>
        internal readonly int Low => Math.Min(StartCaretPosition, EndCaretPosition);

        internal readonly int High => Math.Max(StartCaretPosition, EndCaretPosition);

        /// <inheritdoc />
        public readonly bool Equals(CoreTextRange other) =>
            StartCaretPosition == other.StartCaretPosition && EndCaretPosition == other.EndCaretPosition;

        /// <inheritdoc />
        public override readonly bool Equals(object? obj) => obj is CoreTextRange other && Equals(other);

        /// <inheritdoc />
        public override readonly int GetHashCode() => HashCode.Combine(StartCaretPosition, EndCaretPosition);

        /// <summary>Whether two ranges have the same ends.</summary>
        public static bool operator ==(CoreTextRange left, CoreTextRange right) => left.Equals(right);

        /// <summary>Whether two ranges differ.</summary>
        public static bool operator !=(CoreTextRange left, CoreTextRange right) => !left.Equals(right);
    }
}
