using LeXtudio.UI.Text.Core;
using Xunit;

public class InputConnectionsTests
{
    private readonly InputConnections _connections = new();

    [Fact]
    public void AConnectionStaysOpenWhenAndroidAsksForAnotherOneAndDropsIt()
    {
        // The calls when the user chooses another input method.
        InputConnections.Entry before = _connections.Open();
        InputConnections.Entry closedAtOnce = _connections.Open();
        before.Close(() => { });
        closedAtOnce.Close(() => { });
        InputConnections.Entry used = _connections.Open();
        _connections.Open();

        Assert.True(used.IsOpen);
        Assert.False(before.IsOpen);
        Assert.False(closedAtOnce.IsOpen);
    }

    [Fact]
    public void AConnectionThatWasReplacedIsNotOpenWhileItCloses()
    {
        InputConnections.Entry old = _connections.Open();
        _connections.Open();
        bool? open = null;
        old.Close(() => open = old.IsOpen);
        Assert.False(open);
    }

    [Fact]
    public void TheLatestConnectionIsOpenWhileItCloses()
    {
        InputConnections.Entry entry = _connections.Open();
        bool? open = null;
        entry.Close(() => open = entry.IsOpen);
        Assert.True(open);
        Assert.False(entry.IsOpen);
        entry.Close(() => open = entry.IsOpen);
        Assert.False(open);
    }

    [Fact]
    public void DisconnectingEndsAllConnections()
    {
        InputConnections.Entry first = _connections.Open(), second = _connections.Open();
        Assert.True(_connections.Any);
        _connections.Disconnect();
        Assert.False(_connections.Any);
        Assert.False(first.IsOpen);
        Assert.False(second.IsOpen);
        Assert.True(_connections.Open().IsOpen);
    }
}
