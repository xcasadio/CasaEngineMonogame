#nullable enable

using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Space in the focused viewport of a document (ADR-0550), on an element focusable as the viewport host is.</summary>
public sealed class DocumentViewportPlaybackKeyTests
{
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(600, 300, surfaceHeight: 300, surfaceWidth: 600);
    private readonly FakeTimelineTransport _transport = new();
    private readonly MGDockPanel _viewport;
    private readonly MGTextBox _field;
    private bool _isPlayMode;
    private int _clock;

    public DocumentViewportPlaybackKeyTests()
    {
        _viewport = new MGDockPanel(_harness.Window) { IsFocusable = true, MinWidth = 200, MinHeight = 100 };
        _field = new MGTextBox(_harness.Window) { MinWidth = 80 };
        TimelineViewportKey.Attach(_viewport, () => _isPlayMode ? null : () => TimelineTransportCommands.PlayPauseFromKey(_transport));
        var root = new MGDockPanel(_harness.Window);
        root.TryAddChild(_field, Dock.Top);
        root.TryAddChild(_viewport, Dock.Left);
        _harness.Window.SetContent(root);
        Frames(2);
    }

    [Fact]
    public void Space_PlaysOrPauses_WithNoTimeline()
    {
        Focus(_viewport);

        Press(Keys.Space);
        Press(Keys.Space);

        Assert.Equal(["toggle", "toggle"], _transport.Requests);
    }

    [Fact]
    public void Space_StartsAnEndedPreviewAgain()
    {
        _transport.TimeSeconds = _transport.DurationSeconds!.Value;
        Focus(_viewport);

        Press(Keys.Space);

        Assert.Equal(["start", "toggle"], _transport.Requests);
    }

    [Fact]
    public void TheOtherKeys_StayWithTheCamera()
    {
        Focus(_viewport);

        Press(Keys.Right);
        Press(Keys.Home);

        Assert.Empty(_transport.Requests);
    }

    [Fact]
    public void ATextField_KeepsSpace()
    {
        Focus(_field);

        Press(Keys.Space);

        Assert.Empty(_transport.Requests);
    }

    [Fact]
    public void ADialog_KeepsSpace()
    {
        Focus(_viewport);
        var dialog = new MGWindow(_harness.Desktop, 10, 10, 200, 100);
        _harness.Window.ModalWindow = dialog;
        Frames(2);

        Press(Keys.Space);

        Assert.Empty(_transport.Requests);
    }

    [Fact]
    public void DuringPlay_TheViewLeavesSpaceToTheGame()
    {
        _isPlayMode = true;
        Focus(_viewport);

        Press(Keys.Space);

        Assert.Empty(_transport.Requests);
    }

    [Fact]
    public void AnUnavailablePreview_IsAskedNothing()
    {
        _transport.UnavailableReason = "Nothing to play.";
        Focus(_viewport);

        Press(Keys.Space);

        Assert.Empty(_transport.Requests);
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
