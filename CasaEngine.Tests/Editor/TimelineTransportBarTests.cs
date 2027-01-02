#nullable enable

using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The shared playback bar of the timelines (ADR-0550), with a fake preview.</summary>
public sealed class TimelineTransportBarTests
{
    private readonly ContentBrowserViewTestHarness _harness;
    private readonly FakeTimelineTransport _transport = new();
    private readonly TimelineTransportBar _bar;
    private readonly TimelineControl _timeline;
    private int _clock;

    public TimelineTransportBarTests() : this(900)
    {
    }

    private TimelineTransportBarTests(int width)
    {
        _harness = ContentBrowserViewTestHarness.Create(width, 500, surfaceHeight: 500, surfaceWidth: width);
        _bar = new TimelineTransportBar(_harness.Window);
        _timeline = new TimelineControl(_harness.Window) { IsFocusable = true, Transport = _transport };
        _bar.Timeline = _timeline;
        _bar.Transport = _transport;
        var root = new MGDockPanel(_harness.Window);
        root.TryAddChild(_bar.Element, Dock.Top);
        root.TryAddChild(_timeline, Dock.Left);
        _harness.Window.SetContent(root);
        Frames(3);
    }

    [Fact]
    public void EachButton_AsksItsAction()
    {
        _transport.TimeSeconds = 1;

        Click(_bar.StartButton);
        Click(_bar.PreviousButton);
        Click(_bar.PlayButton);
        Assert.True(_bar.ShowsPause);
        Click(_bar.PlayButton);
        Assert.False(_bar.ShowsPause);
        Click(_bar.NextButton);
        Click(_bar.EndButton);
        Click(_bar.LoopButton);

        Assert.Equal(["start", "step -1", "toggle", "toggle", "step 1", "seek 2", "loop True"], _transport.Requests);
        Assert.True(_bar.LoopButton.IsChecked);
    }

    [Fact]
    public void PlayingAtTheEnd_StartsAgainFromZero()
    {
        _transport.TimeSeconds = 2;

        Click(_bar.PlayButton);

        Assert.Equal(["start", "toggle"], _transport.Requests);
    }

    [Fact]
    public void ChoosingASpeed_SetsIt()
    {
        _bar.SpeedCombo.SelectedItem = "x0.5";
        Frames(2);

        Assert.Equal(["speed 0.5"], _transport.Requests);
    }

    [Fact]
    public void AnUnavailablePreview_GreysTheButtons_AndSaysWhy()
    {
        _transport.UnavailableReason = "No preview here.";
        _bar.Update();
        Frames(2);

        Assert.False(_bar.PlayButton.IsEnabled);
        Assert.False(_bar.StartButton.IsEnabled);
        Assert.False(_bar.TimeBox.IsEnabled);
        Assert.Equal("No preview here.", _bar.StateText);

        _bar.Transport = null;
        Assert.False(_bar.PlayButton.IsEnabled);
        Assert.Equal("No document is open.", _bar.StateText);
    }

    [Fact]
    public void APreviewWithNoEnd_ShowsNoDuration_AndGreysEnd()
    {
        _transport.DurationSeconds = null;
        _bar.Update();

        Assert.False(_bar.EndButton.IsEnabled);
        Assert.Equal(string.Empty, _bar.DurationText);
    }

    [Theory]
    [InlineData("1.5", "seek 1.5")]
    [InlineData("1,5", "seek 1.5")]
    [InlineData("9", "seek 2")]
    [InlineData("-1", "seek 0")]
    public void ATypedTime_GoesThere_WithinTheBounds(string typed, string request)
    {
        TypeTime(typed);
        Press(Keys.Enter);

        Assert.Equal([request], _transport.Requests);
        Assert.Equal(_transport.TimeSeconds.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture), _bar.TimeText);
    }

    [Fact]
    public void AnUnreadableTime_MovesNothing_AndTheBoxShowsTheTimeAgain()
    {
        _transport.TimeSeconds = 0.5;
        _bar.Update();
        TypeTime("abc");

        Press(Keys.Enter);

        Assert.Empty(_transport.Requests);
        Assert.Equal("0.500", _bar.TimeText);
    }

    [Fact]
    public void WhileTyping_PlaybackDoesNotReplaceTheText()
    {
        TypeTime("1.2");
        _transport.TimeSeconds = 0.75;

        _bar.Update();

        Assert.Equal("1.2", _bar.TimeText);
    }

    [Fact]
    public void TheUnit_SwitchesBetweenSecondsAndImages()
    {
        _transport.TimeSeconds = 0.5;
        _bar.Update();
        Assert.Equal("0.500", _bar.TimeText);

        Click(_bar.UnitButton);
        Assert.Equal("30", _bar.TimeText);
        Assert.Equal("/ 120", _bar.DurationText);

        TypeTime("60");
        Press(Keys.Enter);
        Assert.Equal(["seek 1"], _transport.Requests);
    }

    [Fact]
    public void AMoveInProgress_ShowsItsProgress_AndCanBeCancelled()
    {
        _transport.Status = TimelineTransportStatus.Seeking;
        _transport.SeekProgress = 0.45f;
        _bar.Update();
        Frames(2);
        Assert.Equal("Seeking 45 %", _bar.StateText);
        Assert.Equal(Visibility.Visible, _bar.CancelButton.Visibility);

        Click(_bar.CancelButton);

        Assert.Equal(["cancel"], _transport.Requests);
        Assert.Equal(Visibility.Collapsed, _bar.CancelButton.Visibility);
    }

    [Fact]
    public void ThePanelMessage_IsShownWhenThereIsNothingElseToSay()
    {
        _bar.Message = "That edit is refused.";

        Assert.Equal("That edit is refused.", _bar.StateText);
    }

    [Fact]
    public void AClickOnAButton_ThenSpace_PlaysAndAsksNothingElse()
    {
        Click(_bar.NextButton);
        _transport.Requests.Clear();

        Press(Keys.Space);

        Assert.Equal(["toggle"], _transport.Requests);
    }

    [Fact]
    public void AtFourHundredPixels_TheBarWraps_AndNoButtonIsCut()
    {
        var narrow = new TimelineTransportBarTests(400);
        var extras = new MGElement[4];
        for (int index = 0; index < extras.Length; index++)
        {
            extras[index] = new MGButton(narrow._harness.Window) { PreferredWidth = 140 };
            narrow._bar.Extras.TryAddChild(extras[index]);
        }

        narrow._transport.Status = TimelineTransportStatus.Seeking;
        narrow._bar.Update();
        narrow.Frames(3);
        MGElement[] controls = [narrow._bar.StartButton, narrow._bar.PreviousButton, narrow._bar.PlayButton, narrow._bar.NextButton,
            narrow._bar.EndButton, narrow._bar.LoopButton, narrow._bar.TimeBox, narrow._bar.UnitButton, narrow._bar.SpeedCombo, narrow._bar.CancelButton,
            .. extras];

        Assert.All(controls, control =>
        {
            var bounds = control.ActualLayoutBounds;
            Assert.True(bounds.Width > 0 && bounds.Left >= 0 && bounds.Right <= 400, $"{control.GetType().Name} {bounds}");
        });
        Assert.True(controls.Select(control => control.ActualLayoutBounds.Center.Y).Max()
            > narrow._bar.StartButton.ActualLayoutBounds.Bottom);
    }

    [Fact]
    public void ATimeLeftWithoutEnter_ShowsTheTimeOfThePreviewAgain()
    {
        TypeTime("1.5");
        _bar.Update();

        _timeline.Focus();
        Frames(3);
        _bar.Update();

        Assert.Equal("0.000", _bar.TimeText);
        Assert.Empty(_transport.Requests);
    }

    [Fact]
    public void UpdatingAPausedPreview_AllocatesNothing()
    {
        _bar.Update();
        _bar.Update();
        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 100; frame++)
        {
            _bar.Update();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private void TypeTime(string text)
    {
        _bar.TimeBox.Focus();
        Frames(3);
        _bar.TimeBox.SetText(text);
        Frames(1);
    }

    private void Click(MGElement element)
    {
        _clock = _harness.Click(_clock + 16, element.ActualLayoutBounds.Center);
        Frames(2);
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
