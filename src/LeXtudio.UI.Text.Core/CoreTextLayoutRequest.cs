namespace LeXtudio.UI.Text.Core
{
    /// <summary>Represents a request for layout measurement with a given size.</summary>
    public class CoreTextLayoutRequest
    {
        /// <summary>The available width for layout (back-compat).</summary>
        public double Width { get; set; }

        /// <summary>The available height for layout (back-compat).</summary>
        public double Height { get; set; }

        /// <summary>
        /// The characters the platform asks about, such as the start of the composition, where an input method places
        /// its candidate window. Mirrors WinUI's <c>CoreTextLayoutRequest.Range</c>.
        /// </summary>
        public CoreTextRange Range { get; set; } = new CoreTextRange();

        /// <summary>
        /// Layout bounds carrying exact screen rectangles for text and control areas.
        /// This mirrors the WinUI layout request shape (TextBounds / ControlBounds): screen coordinates in logical
        /// units, from the top left of the primary screen. A handler that leaves <c>TextBounds</c> empty lets the adapter
        /// use the caret given to <see cref="CoreTextEditContext.NotifyCaretRectChanged"/>.
        /// </summary>
        public CoreTextLayoutBounds LayoutBounds { get; set; } = new CoreTextLayoutBounds();
    }
}
