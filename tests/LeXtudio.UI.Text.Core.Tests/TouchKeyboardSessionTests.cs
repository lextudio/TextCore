using System.Collections.Generic;
using LeXtudio.UI.Text.Core;
using Xunit;

public class TouchKeyboardSessionTests
{
    /// <summary>An editor as a host connects it: with its text visible to the keyboard, or only its caret, or nothing.</summary>
    private sealed class Editor
    {
        public readonly CoreTextEditContext Context = new();
        public readonly TouchKeyboardSession Session;
        public readonly List<string> Log = new();
        public string Text;
        public int Start;
        public int End;
        public int Changes;
        public bool Refuses;

        public Editor(string text, int caret, bool showsText = true, bool reportsCaret = true)
        {
            Text = text;
            Start = End = caret;
            if (showsText)
            {
                Context.TextRequested += (_, e) => e.Request.Text = Text;
            }

            if (reportsCaret)
            {
                Context.SelectionRequested += (_, e) =>
                {
                    e.Request.StartCaretPosition = Start;
                    e.Request.EndCaretPosition = End;
                };
            }

            Context.TextUpdating += (_, e) =>
            {
                if (Refuses)
                {
                    e.Result = CoreTextTextUpdatingResult.Failed;
                    return;
                }

                Log.Add($"{e.Range.StartCaretPosition}-{e.Range.EndCaretPosition} '{e.NewText}'");
                if (reportsCaret)
                {
                    Text = Text[..e.Range.StartCaretPosition] + e.NewText + Text[e.Range.EndCaretPosition..];
                    // A caret passes through other places while the text changes, and hosts report that.
                    Move(Text.Length);
                    Start = e.NewSelection.StartCaretPosition;
                    End = e.NewSelection.EndCaretPosition;
                }
            };
            Context.SelectionUpdating += (_, e) =>
            {
                Start = e.NewStart;
                End = e.NewStart + e.NewLength;
            };
            Context.CommandReceived += (_, e) =>
            {
                Log.Add(e.Command);
                e.Handled = true;
            };
            Context.CompositionStarted += (_, _) => Log.Add("started");
            Context.CompositionCompleted += (_, _) => Log.Add("completed");
            Session = new TouchKeyboardSession(Context);
            Session.Changed += () => Changes++;
            Session.Start();
        }

        public void Move(int caret)
        {
            Start = End = caret;
            Session.OnSelectionChanged(new CoreTextRange(caret, caret));
        }

        public void Compose(string text) => Session.Compose(text, text.Length, text.Length);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ComposedTextIsReplacedByTheChosenOne(bool showsText)
    {
        var editor = new Editor("one two", 3, showsText);
        editor.Compose("n");
        editor.Compose("ni");
        Assert.Equal("oneni two", editor.Text);
        editor.Session.Commit("你");
        Assert.Equal("one你 two", editor.Text);
        Assert.False(editor.Session.IsComposing);
        Assert.Equal(["started", "3-3 'n'", "3-4 'ni'", "3-5 '你'", "completed"], editor.Log);
        Assert.Equal(0, editor.Changes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MovingTheCaretAwayLeavesTheComposedTextAndStartsAfresh(bool showsText)
    {
        var editor = new Editor("one two", 3, showsText);
        editor.Compose("ni");
        editor.Move(9);
        Assert.False(editor.Session.IsComposing);
        Assert.Equal(1, editor.Changes);
        editor.Compose("h");
        editor.Session.Commit("好");
        Assert.Equal("oneni two好", editor.Text);
    }

    [Fact]
    public void AHostThatReportsNothingGetsRangesFromTheStartOfTheComposition()
    {
        var editor = new Editor("", 0, showsText: false, reportsCaret: false);
        editor.Compose("ni");
        editor.Compose("nih");
        Assert.Equal(["started", "0-0 'ni'", "0-2 'nih'"], editor.Log);
        Assert.Equal("nih", editor.Session.ComposedText);
        Assert.True(editor.Context.EndComposition() is false, "The context itself has no adapter here.");
        editor.Session.EndComposition();
        Assert.Equal("", editor.Session.ComposedText);
    }

    [Fact]
    public void AWordIsCorrectedInPlace()
    {
        var editor = new Editor("teh cat", 7);
        editor.Session.ReplaceRange(0, 3, "the");
        Assert.Equal("the cat", editor.Text);

        editor.Session.ComposeOver(4, 7);
        Assert.Equal((4, 7), (editor.Session.CompositionStart, editor.Session.CompositionEnd));
        editor.Session.Commit("car");
        Assert.Equal("the car", editor.Text);
    }

    [Fact]
    public void AnEmptyCompositionRemovesTheComposedText()
    {
        var editor = new Editor("ab", 1);
        editor.Compose("ni");
        editor.Compose("");
        Assert.Equal("ab", editor.Text);
        Assert.False(editor.Session.IsComposing);
    }

    [Fact]
    public void TypingReplacesTheSelection()
    {
        var editor = new Editor("one two", 0) { Start = 0, End = 3 };
        editor.Compose("ni");
        editor.Session.Commit("你");
        Assert.Equal("你 two", editor.Text);
    }

    [Fact]
    public void DeletingAroundASelectionKeepsIt()
    {
        var editor = new Editor("abcdef", 0) { Start = 2, End = 4 };
        editor.Session.DeleteAround(1, 1);
        Assert.Equal("acdf", editor.Text);
        Assert.Equal((1, 3), (editor.Start, editor.End));
    }

    [Fact]
    public void DeletingInAHiddenTextGoesByKeys()
    {
        var editor = new Editor("abc", 3, showsText: false);
        editor.Session.DeleteAround(2, 1);
        Assert.Equal(["deleteBackward:", "deleteBackward:", "deleteForward:"], editor.Log);
    }

    [Fact]
    public void AChangeByTheHostEndsTheComposition()
    {
        var editor = new Editor("one", 3);
        editor.Compose("ni");
        editor.Text = "";
        editor.Start = editor.End = 0;
        editor.Session.OnHostChanged();
        Assert.False(editor.Session.IsComposing);
        Assert.Equal(1, editor.Changes);
        editor.Compose("a");
        Assert.Equal("a", editor.Text);
    }

    [Fact]
    public void APasswordIsNeverShown()
    {
        var editor = new Editor("secret", 6);
        editor.Context.InputScope = CoreTextInputScope.Password;
        Assert.Null(editor.Session.GetDocument());
    }

    [Fact]
    public void TheUnderlineFollowsTheComposition()
    {
        var editor = new Editor("ab", 1);
        var ranges = new List<(int, int)>();
        editor.Context.FormatUpdating += (_, e) => ranges.Add((e.Range.StartCaretPosition, e.Range.EndCaretPosition));
        editor.Compose("ni");
        editor.Session.Commit("你");
        Assert.Equal([(1, 3), (1, 1)], ranges);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARefusedUpdateEndsTheCompositionAndTheKeyboardReadsTheTextAgain(bool showsText)
    {
        var editor = new Editor("one", 3, showsText);
        editor.Compose("n");
        editor.Refuses = true;
        editor.Compose("ni");
        Assert.False(editor.Session.IsComposing);
        Assert.Equal(1, editor.Changes);
        editor.Session.Commit("x");
        Assert.Equal(2, editor.Changes);
        Assert.Equal("onen", editor.Text);
        Assert.Equal((4, 4), editor.Session.GetSelection());
        editor.Refuses = false;
        editor.Session.Commit("x");
        Assert.Equal("onenx", editor.Text);
        Assert.Equal(["started", "3-3 'n'", "completed", "4-4 'x'"], editor.Log);
    }
}
