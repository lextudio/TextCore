namespace LeXtudio.UI.Text.Core
{
    /// <summary>Represents a request for layout measurement with a given size.</summary>
    public sealed class CoreTextLayoutRequest
    {
        private readonly CoreTextDeferrals _deferrals = new();

        /// <summary>The available width for layout (back-compat).</summary>
        public double Width { get; set; }

        /// <summary>The available height for layout (back-compat).</summary>
        public double Height { get; set; }

        /// <summary>
        /// The characters the platform asks about, such as the start of the composition, where an input method places
        /// its candidate window. Mirrors WinUI's <c>CoreTextLayoutRequest.Range</c>.
        /// </summary>
        public CoreTextRange Range { get; set; }

        /// <summary>
        /// Layout bounds carrying exact screen rectangles for text and control areas.
        /// This mirrors the WinUI layout request shape (TextBounds / ControlBounds): screen coordinates in logical
        /// units, from the top left of the primary screen. A handler that leaves <c>TextBounds</c> empty lets the adapter
        /// use the caret given to <see cref="CoreTextEditContext.NotifyCaretRectChanged(double, double, double, double)"/>.
        /// </summary>
        public CoreTextLayoutBounds LayoutBounds { get; set; } = new CoreTextLayoutBounds();

        /// <summary>
        /// The same rectangles relative to the top left of the window's content, in logical units, as
        /// <see cref="CoreTextEditContext.NotifyCaretRectChanged(double, double, double, double)"/> takes them. For a handler
        /// that does not know where its window is; <see cref="LayoutBounds"/> wins when both are set.
        /// </summary>
        public CoreTextLayoutBounds LayoutBoundsVisualPixels { get; } = new CoreTextLayoutBounds();

        /// <summary>Whether the input method went on without the answer; see <see cref="CoreTextDeferral"/>.</summary>
        public bool IsCanceled => _deferrals.IsCanceled;

        /// <summary>Gets a deferral, to be completed before the handler returns; see <see cref="CoreTextDeferral"/>.</summary>
        public CoreTextDeferral GetDeferral() => _deferrals.Take();

        internal void Close() => _deferrals.Close();
    }
}
