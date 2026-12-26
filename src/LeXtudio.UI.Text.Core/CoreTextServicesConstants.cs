namespace LeXtudio.UI.Text.Core
{
    /// <summary>Constants of the text input services.</summary>
    public static class CoreTextServicesConstants
    {
        /// <summary>
        /// The character a host puts in the place of each one it hides when it answers
        /// <see cref="CoreTextEditContext.TextRequested"/>, so that all positions stay right: U+F8FD.
        /// </summary>
        public static char HiddenCharacter => '\uF8FD';
    }
}
