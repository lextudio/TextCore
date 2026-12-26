using System.Collections.Generic;
using LeXtudio.UI.Text.Core;
using Xunit;

public class CoreTextEditContextTests
{
    private sealed class Adapter : IPlatformTextInputAdapter
    {
        public readonly List<string> Log = new();

        public bool Attach(nint windowHandle, nint displayHandle, CoreTextEditContext context) => true;

        public void NotifyCaretRectChanged(double x, double y, double width, double height, double scale) { }

        public void NotifyFocusEnter() => Log.Add("enter");

        public void NotifyFocusLeave() => Log.Add("leave");

        public bool ProcessKeyEvent(int virtualKey, bool shiftPressed, bool controlPressed, char? unicodeKey) => false;

        public void Dispose() { }
    }

    private static CoreTextTextUpdatingEventArgs Edit(string text, int start, int end) =>
        new(text, new CoreTextRange(start, end), new CoreTextRange(start + text.Length, start + text.Length));

    [Fact]
    public void AReadOnlyContextHasNoInputMethodAndGetsNoText()
    {
        var adapter = new Adapter();
        var context = new CoreTextEditContext(adapter);
        int updates = 0;
        context.TextUpdating += (_, _) => updates++;

        context.IsReadOnly = true;
        Assert.Empty(adapter.Log);
        context.NotifyFocusEnter();
        var edit = Edit("a", 0, 0);
        context.RaiseTextUpdating(edit);
        Assert.Equal(CoreTextTextUpdatingResult.Failed, edit.Result);
        Assert.Equal(0, updates);

        context.IsReadOnly = false;
        context.RaiseTextUpdating(Edit("a", 0, 0));
        Assert.Equal(1, updates);
        context.IsReadOnly = true;
        context.NotifyFocusLeave();
        context.IsReadOnly = false;
        Assert.Equal(["leave", "enter", "leave", "leave"], adapter.Log);
    }

    [Fact]
    public void LeavingTheFocusIsReportedAfterTheInputMethodLetGo()
    {
        var adapter = new Adapter();
        var context = new CoreTextEditContext(adapter);
        context.NotifyFocusLeaveCompleted += (_, _) => adapter.Log.Add("completed");
        context.NotifyFocusLeave();
        Assert.Equal(["leave", "completed"], adapter.Log);
    }

    [Fact]
    public void AnOpenDeferralCancelsTheRequest()
    {
        var context = new CoreTextEditContext();
        CoreTextDeferral? open = null;
        context.TextRequested += (_, e) =>
        {
            Assert.False(e.Request.IsCanceled);
            open = e.Request.GetDeferral();
        };
        var request = new CoreTextTextRequest(string.Empty);
        context.RaiseTextRequested(new CoreTextTextRequestedEventArgs(request));
        Assert.NotNull(open);
        Assert.True(request.IsCanceled);
    }

    [Fact]
    public void ACompletedDeferralDoesNot()
    {
        var context = new CoreTextEditContext();
        context.TextRequested += (_, e) =>
        {
            using CoreTextDeferral deferral = e.Request.GetDeferral();
            e.Request.Text = "text";
        };
        var request = new CoreTextTextRequest(string.Empty);
        context.RaiseTextRequested(new CoreTextTextRequestedEventArgs(request));
        Assert.False(request.IsCanceled);
        Assert.True(request.IsTextAvailable);
    }

    [Theory]
    [InlineData(null, "ni")]
    [InlineData("nǐ", "nǐ")]
    public void AFinishedCompositionTellsWhatItLeftAndWhatWasTyped(string? reading, string expected)
    {
        var context = new CoreTextEditContext();
        CoreTextCompositionSegment? segment = null;
        context.CompositionCompleted += (_, e) => segment = Assert.Single(e.CompositionSegments);
        context.RaiseCompositionStarted();
        context.UpdateText(Edit("n", 3, 5), isFinal: false);
        context.UpdateText(Edit("ni", 3, 4), isFinal: false);
        context.UpdateText(Edit(string.Empty, 3, 5), isFinal: false);
        context.UpdateText(Edit("你", 3, 3), isFinal: true, reading);
        context.RaiseCompositionCompleted();
        Assert.Equal(new CoreTextRange(3, 4), segment!.Range);
        Assert.Equal(expected, segment.PreconversionString);
    }

    [Fact]
    public void ADroppedOrRefusedCompositionLeavesNoSegment()
    {
        var context = new CoreTextEditContext();
        var counts = new List<int>();
        bool refuse = false;
        context.TextUpdating += (_, e) => e.Result = refuse ? CoreTextTextUpdatingResult.Failed : CoreTextTextUpdatingResult.Succeeded;
        context.CompositionCompleted += (_, e) => counts.Add(e.CompositionSegments.Count);
        context.RaiseCompositionStarted();
        context.UpdateText(Edit("n", 0, 0), isFinal: false);
        context.UpdateText(Edit(string.Empty, 0, 1), isFinal: false);
        context.RaiseCompositionCompleted();
        refuse = true;
        context.RaiseCompositionStarted();
        context.UpdateText(Edit("n", 0, 0), isFinal: false);
        context.RaiseCompositionCompleted();
        Assert.Equal([0, 0], counts);
    }

    [Theory]
    [InlineData(CoreTextInputScope.Default, 0u, 0u)]
    [InlineData(CoreTextInputScope.Chat, 0u, 0u)]
    [InlineData(CoreTextInputScope.TimeHour, 0u, 2u)]
    [InlineData(CoreTextInputScope.CurrencyAmount, 0u, 3u)]
    [InlineData(CoreTextInputScope.TelephoneAreaCode, 0u, 4u)]
    [InlineData(CoreTextInputScope.EmailUserNameOrAddress, 0u, 6u)]
    [InlineData(CoreTextInputScope.PinAlphanumeric, 0xC0u, 8u)]
    [InlineData(CoreTextInputScope.PasswordNumeric, 0xC0u, 9u)]
    [InlineData(CoreTextInputScope.Private, 0x80u, 0u)]
    public void EachScopeGetsItsKeyboard(CoreTextInputScope scope, uint hint, uint purpose) =>
        Assert.Equal((hint, purpose), WaylandTextInputAdapter.GetContentType(scope));

    [Fact]
    public void AfterARefusedUpdateTheCompositionGoesOnFromWhereItWas()
    {
        var context = new CoreTextEditContext();
        using var adapter = new WaylandTextInputAdapter { _context = context };
        var log = new List<string>();
        bool refuse = false;
        context.TextUpdating += (_, e) =>
        {
            log.Add($"{e.Range.StartCaretPosition}-{e.Range.EndCaretPosition} '{e.NewText}'");
            e.Result = refuse ? CoreTextTextUpdatingResult.Failed : CoreTextTextUpdatingResult.Succeeded;
        };
        adapter.NotifySelectionChanged(new CoreTextRange(5, 3));
        adapter.ApplyComposition("n", null);
        refuse = true;
        adapter.ApplyComposition("nih", null);
        refuse = false;
        adapter.ApplyComposition("ni", null);
        adapter.ApplyComposition(string.Empty, "你");
        adapter.ApplyComposition(string.Empty, "好");
        Assert.Equal(["3-5 'n'", "3-4 'nih'", "3-4 'ni'", "3-5 '你'", "4-4 '好'"], log);
    }
}
