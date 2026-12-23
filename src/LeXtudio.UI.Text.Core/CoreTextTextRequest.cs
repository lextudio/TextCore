using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// Represents a mutable text request used by <see cref="CoreTextEditContext"/> handlers.
    /// </summary>
    public class CoreTextTextRequest
    {
        /// <summary>Initializes a new instance with the provided text.</summary>
        public CoreTextTextRequest(string text) => _text = text;

        private string _text;

        /// <summary>The text payload for the request. Handlers may set this value.</summary>
        public string Text
        {
            get => _text;
            set
            {
                _text = value;
                IsTextAvailable = true;
            }
        }

        /// <summary>
        /// Whether a handler set <see cref="Text"/>. A host that leaves it alone keeps its text to itself: the input
        /// method then works without the words around the caret, so there is no autocorrection.
        /// </summary>
        public bool IsTextAvailable { get; private set; }

        /// <summary>
        /// Compatibility alias: WinUI uses a `Range` with `StartCaretPosition`/`EndCaretPosition`.
        /// Handlers may set this to indicate the requested range.
        /// </summary>
        public CoreTextRange Range { get; set; } = new CoreTextRange();

        /// <summary>Gets a deferral that can be used to signal asynchronous completion.</summary>
        public CoreTextDeferral GetDeferral() => new CoreTextDeferral();
    }
}
