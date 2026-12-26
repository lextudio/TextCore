using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>Event arguments raised when text composition starts.</summary>
    public sealed class CoreTextCompositionStartedEventArgs : EventArgs
    {
        /// <summary>Always <c>false</c>.</summary>
        public bool IsCanceled => false;

        /// <summary>Gets a deferral. Nothing waits for it.</summary>
        public CoreTextDeferral GetDeferral() => new();
    }
}
