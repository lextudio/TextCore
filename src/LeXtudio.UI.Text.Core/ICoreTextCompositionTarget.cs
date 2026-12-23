namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// An element, such as a code editor, that shows itself which of its text an input method is composing. A host that types
    /// the composed text into the focused element without knowing the element's text tells it through this interface.
    /// </summary>
    public interface ICoreTextCompositionTarget
    {
        /// <summary>
        /// The last <paramref name="length"/> UTF-16 characters before the caret are being composed. The host calls this on
        /// the UI thread, after the text is in the element, for every change of the composition, and with 0 when the
        /// composition completes or is dropped, or the focus leaves.
        /// </summary>
        /// <remarks>
        /// The length can be greater than the text before the caret, because the element may refuse or change what was typed.
        /// While the host replaces the text, the last length still stands until the next call.
        /// </remarks>
        void SetComposition(int length);
    }
}
