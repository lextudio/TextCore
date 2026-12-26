namespace LeXtudio.UI.Text.Core
{
    /// <summary>What a host made of <see cref="CoreTextEditContext.TextUpdating"/>.</summary>
    public enum CoreTextTextUpdatingResult
    {
        /// <summary>The host did what the event says.</summary>
        Succeeded = 0,

        /// <summary>The host changed nothing.</summary>
        Failed = 1,
    }
}
