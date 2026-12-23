using LeXtudio.UI.Text.Core;

/// <summary>A text, its selection and the part being composed.</summary>
public sealed class ProbeEditor(string name)
{
    public string Name { get; } = name;

    public string Text { get; set; } = string.Empty;

    public int Start { get; set; }

    public int End { get; set; }

    public int CompositionStart { get; set; }

    public int CompositionEnd { get; set; }

    /// <summary>Whether the keyboard sees the text around the caret, which is what it corrects words with.</summary>
    public bool ShowsText { get; init; }

    public CoreTextInputScope Scope { get; init; }

    public bool AcceptsReturn { get; init; }

    public string Display => Scope == CoreTextInputScope.Password ? new string('*', Text.Length) : Text.Replace('\n', '\u21b5');
}

/// <summary>Three editors in one view, which share one context.</summary>
public sealed class ProbeEditors
{
    private readonly Action _redraw;

    public ProbeEditors(CoreTextEditContext context, Action redraw)
    {
        Context = context;
        _redraw = redraw;
        context.TextRequested += (_, e) =>
        {
            if (Current.ShowsText)
            {
                e.Request.Text = Current.Text;
            }
        };
        context.SelectionRequested += (_, e) =>
        {
            e.Request.StartCaretPosition = Current.Start;
            e.Request.EndCaretPosition = Current.End;
        };
        context.TextUpdating += (_, e) =>
        {
            Current.Text = Current.Text[..e.Range.StartCaretPosition] + e.NewText + Current.Text[e.Range.EndCaretPosition..];
            Current.Start = e.NewSelection.StartCaretPosition;
            Current.End = e.NewSelection.EndCaretPosition;
            Log($"text {e.Range.StartCaretPosition}-{e.Range.EndCaretPosition} '{e.NewText}'");
        };
        context.SelectionUpdating += (_, e) =>
        {
            Current.Start = e.NewStart;
            Current.End = e.NewStart + e.NewLength;
            Log("select");
        };
        context.FormatUpdating += (_, e) =>
        {
            Current.CompositionStart = e.Range.StartCaretPosition;
            Current.CompositionEnd = e.Range.EndCaretPosition;
            _redraw();
        };
        context.CommandReceived += (_, e) => e.Handled = Execute(e.Command);
        context.FocusRemoved += (_, _) => Log("focus removed");
    }

    public CoreTextEditContext Context { get; }

    public ProbeEditor[] Items { get; } =
    [
        new("Prose") { ShowsText = true },
        new("Code") { AcceptsReturn = true },
        new("Password") { Scope = CoreTextInputScope.Password },
    ];

    public ProbeEditor Current { get; private set; } = new("none");

    /// <summary>A tap: moves the caret of the editor, and the keyboard to it.</summary>
    public void Tap(ProbeEditor editor, int caret)
    {
        if (editor != Current)
        {
            Context.EndComposition();
            Current = editor;
            Context.InputScope = editor.Scope;
            Context.IsTextPredictionEnabled = editor.ShowsText;
            Context.AcceptsReturn = editor.AcceptsReturn;
            editor.Start = editor.End = Math.Clamp(caret, 0, editor.Text.Length);
            Context.NotifyFocusEnter();
        }
        else
        {
            editor.Start = editor.End = Math.Clamp(caret, 0, editor.Text.Length);
            Context.NotifySelectionChanged(new CoreTextRange { StartCaretPosition = editor.Start, EndCaretPosition = editor.End });
        }

        Log("tap");
    }

    public bool Execute(string command)
    {
        ProbeEditor editor = Current;
        int start = editor.Start;
        int end = editor.End;
        string text = string.Empty;
        switch (command)
        {
            case "deleteBackward:":
                start = start == end ? Math.Max(0, start - 1) : start;
                break;
            case "deleteForward:":
                end = start == end ? Math.Min(editor.Text.Length, end + 1) : end;
                break;
            case "insertNewline:" when editor.AcceptsReturn:
                text = "\n";
                break;
            case "insertNewline:":
                Context.NotifyFocusLeave();
                Current = new("none");
                Log("done");
                return true;
            default:
                return false;
        }

        editor.Text = editor.Text[..start] + text + editor.Text[end..];
        editor.Start = editor.End = start + text.Length;
        Context.NotifyTextChanged(
            new CoreTextRange { StartCaretPosition = start, EndCaretPosition = end },
            text.Length,
            new CoreTextRange { StartCaretPosition = editor.Start, EndCaretPosition = editor.End });
        Log(command);
        return true;
    }

    private void Log(string what)
    {
        ProbeEditor e = Current;
        Console.WriteLine($"PHONEPROBE {e.Name}: {what} -> '{e.Text.Replace("\n", "\\n")}' caret {e.Start}-{e.End}");
        _redraw();
    }
}
