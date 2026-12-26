namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// Represents a mutable text request used by <see cref="CoreTextEditContext"/> handlers.
    /// </summary>
    public sealed class CoreTextTextRequest
    {
        private readonly CoreTextDeferrals _deferrals = new();
        private string _text;

        /// <summary>Initializes a new instance with the provided text.</summary>
        public CoreTextTextRequest(string text) => _text = text;

        /// <summary>
        /// The text of <see cref="Range"/>, which a handler sets. Put <see cref="CoreTextServicesConstants.HiddenCharacter"/>
        /// in the place of characters the input method must not see.
        /// </summary>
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

        /// <summary>The text that is asked for. Its end can lie beyond the end of the document.</summary>
        public CoreTextRange Range { get; set; }

        /// <summary>Whether the input method went on without the answer; see <see cref="CoreTextDeferral"/>.</summary>
        public bool IsCanceled => _deferrals.IsCanceled;

        /// <summary>Gets a deferral, to be completed before the handler returns; see <see cref="CoreTextDeferral"/>.</summary>
        public CoreTextDeferral GetDeferral() => _deferrals.Take();

        /// <summary>Whether there is an answer to use.</summary>
        internal bool Close()
        {
            _deferrals.Close();
            return IsTextAvailable && !IsCanceled;
        }
    }
}
