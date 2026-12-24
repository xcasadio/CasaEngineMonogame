using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.Yarn;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

public sealed class DialogueServiceTests
{
    [Fact]
    public void TryOpen_OpensDialogueWithCurrentLine()
    {
        var service = new DialogueService();

        bool opened = service.TryOpen("Bonjour depuis CasaEngine.");

        Assert.True(opened);
        Assert.True(service.IsOpen);
        Assert.Equal(DialogueRuntimeState.Open, service.State);
        Assert.Equal("Bonjour depuis CasaEngine.", service.CurrentLine.Text);
    }

    [Fact]
    public void Close_ClosesOpenDialogueAndClearsLine()
    {
        var service = new DialogueService();
        service.TryOpen("Line");

        bool closed = service.Close();

        Assert.True(closed);
        Assert.False(service.IsOpen);
        Assert.Equal(DialogueRuntimeState.Closed, service.State);
        Assert.True(service.CurrentLine.IsEmpty);
    }

    [Fact]
    public void TryOpen_ReturnsFalseWhenAlreadyOpen()
    {
        var service = new DialogueService();
        service.TryOpen("First");

        bool opened = service.TryOpen("Second");

        Assert.False(opened);
        Assert.True(service.IsOpen);
        Assert.Equal("First", service.CurrentLine.Text);
    }

    [Fact]
    public void ShowLine_UpdatesCurrentLineWhenAlreadyOpen()
    {
        var service = new DialogueService();
        service.TryOpen("First");

        bool shown = service.ShowLine(new DialogueLine("Second"));

        Assert.True(shown);
        Assert.True(service.IsOpen);
        Assert.Equal("Second", service.CurrentLine.Text);
    }

    [Fact]
    public void Close_IsIdempotentWhenAlreadyClosed()
    {
        var service = new DialogueService();

        bool closed = service.Close();

        Assert.False(closed);
        Assert.False(service.IsOpen);
        Assert.True(service.CurrentLine.IsEmpty);
    }

    [Fact]
    public void StateChanged_RaisesOnlyForStateTransitions()
    {
        var service = new DialogueService();
        int eventCount = 0;
        DialogueStateChangedEventArgs lastArgs = null;
        service.StateChanged += (_, args) =>
        {
            eventCount++;
            lastArgs = args;
        };

        service.TryOpen("Line");
        service.TryOpen("Ignored");
        service.Close();
        service.Close();

        Assert.Equal(2, eventCount);
        Assert.NotNull(lastArgs);
        Assert.Equal(DialogueRuntimeState.Open, lastArgs.PreviousState);
        Assert.Equal(DialogueRuntimeState.Closed, lastArgs.CurrentState);
        Assert.True(lastArgs.CurrentLine.IsEmpty);
    }

    [Fact]
    public void PresentationChanged_RaisesForLineUpdates()
    {
        var service = new DialogueService();
        int eventCount = 0;
        service.PresentationChanged += (_, _) => eventCount++;

        service.ShowLine(new DialogueLine("First"));
        service.ShowLine(new DialogueLine("Second"));
        service.Close();

        Assert.Equal(3, eventCount);
    }

    [Theory]
    [InlineData("[speed=0]abc[/speed]")]
    [InlineData("ab[pause=-1/]cd")]
    public void ShowLine_InvalidRevealMarkup_IsRefusedBeforeAnythingChanges(string raw)
    {
        var service = new DialogueService();
        var first = new DialogueLine("First.");
        service.TryOpen(first);
        int events = 0;
        service.StateChanged += (_, _) => events++;
        service.PresentationChanged += (_, _) => events++;

        FormatException error = Assert.Throws<FormatException>(() => service.ShowLine(YarnLineTextParser.Parse(raw)));

        Assert.Contains(raw.Contains("pause") ? "'pause'" : "'speed'", error.Message);
        Assert.Same(first, service.CurrentLine);
        Assert.Equal(DialogueRuntimeState.Open, service.State);
        Assert.Equal(0, events);
    }

    [Fact]
    public void TryOpen_InvalidRevealMarkup_IsRefusedAndTheDialogueStaysClosed()
    {
        var service = new DialogueService();
        int events = 0;
        service.StateChanged += (_, _) => events++;
        service.PresentationChanged += (_, _) => events++;

        Assert.Throws<FormatException>(() => service.TryOpen(YarnLineTextParser.Parse("[speed=fast]abc[/speed]")));
        Assert.Throws<FormatException>(() => service.ShowLine(YarnLineTextParser.Parse("[speed=fast]abc[/speed]")));

        Assert.False(service.IsOpen);
        Assert.True(service.CurrentLine.IsEmpty);
        Assert.Equal(0, events);
    }

    [Theory]
    [InlineData("ab[space=0/]cd")]
    [InlineData("ab[space=10000/]cd")]
    [InlineData("ab[space=2.5/]cd")]
    [InlineData("ab[space=wide/]cd")]
    [InlineData("ab[space/]cd")]
    public void ShowLine_InvalidSpaceWidth_IsRefusedBeforeAnythingChanges(string raw)
    {
        var service = new DialogueService();
        var first = new DialogueLine("First.");
        service.TryOpen(first);
        int events = 0;
        service.StateChanged += (_, _) => events++;
        service.PresentationChanged += (_, _) => events++;

        FormatException error = Assert.Throws<FormatException>(() => service.ShowLine(YarnLineTextParser.Parse(raw)));

        Assert.Contains("'space'", error.Message);
        Assert.Same(first, service.CurrentLine);
        Assert.Equal(0, events);
    }
}
