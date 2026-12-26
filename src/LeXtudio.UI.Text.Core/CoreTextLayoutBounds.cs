namespace LeXtudio.UI.Text.Core
{
    /// <summary>A rectangle; stands in for <c>Windows.Foundation.Rect</c>.</summary>
    public struct CoreTextRect
    {
        /// <summary>Initializes a rectangle.</summary>
        public CoreTextRect(double x, double y, double width, double height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        /// <summary>The left edge.</summary>
        public double X { get; set; }

        /// <summary>The top edge.</summary>
        public double Y { get; set; }

        /// <summary>The width.</summary>
        public double Width { get; set; }

        /// <summary>The height.</summary>
        public double Height { get; set; }

        internal readonly bool IsEmpty => Width <= 0 && Height <= 0;
    }

    /// <summary>Where a range of text and the control that shows it are.</summary>
    public sealed class CoreTextLayoutBounds
    {
        /// <summary>The bounding box of the text.</summary>
        public CoreTextRect TextBounds { get; set; }

        /// <summary>The bounding box of the control.</summary>
        public CoreTextRect ControlBounds { get; set; }
    }
}
