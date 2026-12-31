#nullable enable

using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The keys of a focused timeline (ADR-0550).</summary>
public sealed class TimelineControlTransportKeysTests
{
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(600, 300, surfaceHeight: 300, surfaceWidth: 600);
    private readonly FakeTimelineTransport _transport = new();
    private readonly TimelineControl _timeline;
    private readonly MGTextBox _field;
    private int _clock;

    public TimelineControlTransportKeysTests()
    {
        _timeline = new TimelineControl(_harness.Window) { IsFocusable = true, Transport = _transport };
        _field = new MGTextBox(_harness.Window) { MinWidth = 80 };
        var root = new MGDockPanel(_harness.Window);
        root.TryAddChild(_field, Dock.Top);
        root.TryAddChild(_timeline, Dock.Left);
        _harness.Window.SetContent(root);
        Frames(2);
    }

    [Theory]
    [InlineData(Keys.Space, "toggle")]
    [InlineData(Keys.Home, "start")]
    [InlineData(Keys.End, "seek 2")]
    [InlineData(Keys.Left, "step -1")]
    [InlineData(Keys.Right, "step 1")]
    public void AKeyOfTheTransport_AsksItsAction(Keys key, string request)
    {
        Focus(_timeline);

        Press(key);

        Assert.Equal([request], _transport.Requests);
        Assert.Same(_timeline, _harness.Desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void Escape_CancelsAMoveInProgress()
    {
        _transport.Status = TimelineTransportStatus.Seeking;
        Focus(_timeline);

        Press(Keys.Escape);

        Assert.Equal(["cancel"], _transport.Requests);
    }

    [Fact]
    public void ATextField_KeepsItsKeys()
    {
        Focus(_field);

        Press(Keys.Space);
        Press(Keys.Home);
        Press(Keys.Right);

        Assert.Empty(_transport.Requests);
    }

    [Fact]
    public void AnUnavailablePreview_TakesTheKeys_AndAsksNothing()
    {
        _transport.UnavailableReason = "Nothing to play.";
        Focus(_timeline);

        Press(Keys.Space);
        Press(Keys.Right);

        Assert.Empty(_transport.Requests);
        Assert.Same(_timeline, _harness.Desktop.FocusedKeyboardHandler);
    }

    private void Focus(MGElement element)
    {
        element.Focus();
        Frames(3);
    }

    private void Press(Keys key)
    {
        _harness.AdvanceFrame(_clock += 16, pressedKeys: [key]);
        Frames(2);
    }

    private void Frames(int count)
    {
        for (int frame = 0; frame < count; frame++)
        {
            _harness.AdvanceFrame(_clock += 16);
        }
    }
}
