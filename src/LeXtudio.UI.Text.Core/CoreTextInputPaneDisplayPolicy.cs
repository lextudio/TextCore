namespace LeXtudio.UI.Text.Core
{
    /// <summary>Who shows and hides the on-screen keyboard of a phone or tablet.</summary>
    public enum CoreTextInputPaneDisplayPolicy
    {
        /// <summary>The keyboard comes and goes with the focus of the context.</summary>
        Automatic = 0,

        /// <summary>The host shows and hides it.</summary>
        Manual = 1,
    }
}
