using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using LeXtudio.UI.Text.Core;

// A one-line editor drawn by the page's script, with the text and the selection kept here: what a host that draws
// its own text (a canvas) does with CoreTextEditContext in a browser.
[SupportedOSPlatform("browser")]
public static partial class Program
{
    private static readonly System.Text.StringBuilder s_text = new();
    private static int s_caret;
    private static int s_compositionStart = -1;
    private static CoreTextEditContext? s_context;
    // ?caret=start: a host that decides where the caret goes itself (here it stays at the start), and tells the context
    // while it handles the update. Typing "abc" gives "cba" when the context follows the host.
    private static bool s_caretAtStart;

    public static async Task Main()
    {
        await JSHost.ImportAsync("probe", "../probe.js");
        s_caretAtStart = Query().Contains("caret=start", StringComparison.Ordinal);
        s_context = CoreTextServicesManager.GetForCurrentView().CreateEditContext();
        s_context.TextUpdating += (_, e) =>
        {
            int start = Math.Clamp(e.Range.StartCaretPosition, 0, s_text.Length);
            int end = Math.Clamp(e.Range.EndCaretPosition, start, s_text.Length);
            s_text.Remove(start, end - start).Insert(start, e.NewText);
            s_caret = s_caretAtStart ? 0 : e.NewSelection.EndCaretPosition;
            Log($"TextUpdating [{start},{end}) '{e.NewText}' -> '{s_text}'");
            Show();
        };
        s_context.CompositionStarted += (_, _) => { s_compositionStart = s_caret; Log("CompositionStarted"); };
        s_context.CompositionCompleted += (_, _) => { s_compositionStart = -1; Log("CompositionCompleted"); Show(); };
        s_context.CommandReceived += (_, e) =>
        {
            Log("CommandReceived " + e.Command);
            if (e.Command == "deleteBackward:" && s_caret > 0)
            {
                s_text.Remove(--s_caret, 1);
                e.Handled = true;
                Show();
            }
        };
        s_context.FocusRemoved += (_, _) => Log("FocusRemoved");
        bool attached = await s_context.AttachToBrowserElementAsync("#editor");
        Log("attached=" + attached);
        Show();
        Ready();
    }

    /// <summary>The page's editor got or lost the focus (a click on it, or elsewhere).</summary>
    [JSExport]
    public static void Focus(bool focused)
    {
        if (focused) s_context?.NotifyFocusEnter();
        else s_context?.NotifyFocusLeave();
        Log("focus=" + focused);
    }

    // Draws the text and tells the context where the selection and the caret are.
    private static void Show()
    {
        int composed = s_compositionStart < 0 ? 0 : Math.Max(0, s_caret - s_compositionStart);
        double x = Draw(s_text.ToString(), s_caret, composed);
        s_context?.NotifySelectionChanged(new CoreTextRange { StartCaretPosition = s_caret, EndCaretPosition = s_caret });
        s_context?.NotifyCaretRectChanged(x, 8, 1, 24);
    }

    private static void Log(string line) => Console.WriteLine("[Probe] " + line);

    [JSImport("draw", "probe")]
    private static partial double Draw(string text, int caret, int composed);

    [JSImport("query", "probe")]
    private static partial string Query();

    [JSImport("ready", "probe")]
    private static partial void Ready();
}
