#nullable enable

using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Every element of the playback bar has the height of the playback buttons, in the five timelines.</summary>
public sealed class TimelineBarHeightTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData("animation2d")]
    [InlineData("particle")]
    [InlineData("effect")]
    [InlineData("cutscene")]
    [InlineData("clip")]
    public void EveryElementOfTheBar_HasTheHeightOfTheButtons_AndSitsOnTheirLine(string timeline)
    {
        var harness = ContentBrowserViewTestHarness.Create(1400, 500, surfaceHeight: 500, surfaceWidth: 1400);
        var (content, bar) = Create(harness.Window, timeline);
        harness.Window.SetContent(content);
        // A long time, a duration and the cancel button: everything the bar can show is there.
        bar.Transport = new FakeTimelineTransport { TimeSeconds = 12345.678, DurationSeconds = 23456.789, Status = TimelineTransportStatus.Seeking };
        for (int frame = 1; frame <= 4; frame++)
        {
            harness.AdvanceFrame(frame * 16);
        }

        var elements = new List<MGElement>
        {
            bar.StartButton, bar.PreviousButton, bar.PlayButton, bar.NextButton, bar.EndButton, bar.LoopButton,
            bar.TimeBox, bar.UnitButton, bar.SpeedCombo, bar.CancelButton,
        };
        elements.AddRange(bar.Extras.Children);
        // The duration is shown in a box of its own.
        elements.Add(bar.DurationElement);

        var reference = bar.PlayButton.ActualLayoutBounds;
        Assert.Equal(TimelineTransportBar.ControlHeight, reference.Height);
        Assert.All(elements, element =>
        {
            var bounds = element.ActualLayoutBounds;
            Assert.True(bounds.Width > 0 && bounds.Height == reference.Height && bounds.Top == reference.Top,
                $"{element.GetType().Name} {bounds}, buttons {reference}");
        });
    }

    private static (MGElement Content, TimelineTransportBar Bar) Create(MGWindow window, string timeline)
    {
        switch (timeline)
        {
            case "particle":
                var particle = new ParticleTimelinePanel(window);
                return (particle.CreateContent(), particle.Bar);
            case "effect":
                var effect = new VisualEffectTimelinePanel(window);
                return (effect.CreateContent(), effect.Bar);
            case "clip":
                var clip = new AnimationClipTimelinePanel(window);
                return (clip.CreateContent(), clip.Bar);
            case "cutscene":
                var cutscene = new CutsceneTimelinePanel(window);
                var content = cutscene.CreateContent();
                // The extras of a cutscene, as the panel makes them.
                typeof(CutsceneTimelinePanel).GetMethod("AddSoundButton", Members)!
                    .Invoke(cutscene, [new Func<bool>(() => true)]);
                typeof(CutsceneTimelinePanel).GetMethod("AddRestartButton", Members)!
                    .Invoke(cutscene, [new Action(() => { })]);
                typeof(CutsceneTimelinePanel).GetMethod("AddExtraButton", Members)!
                    .Invoke(cutscene, ["Press \"attack\"", new Func<bool>(() => true)]);
                return (content, cutscene.Bar!);
            default:
                var animation = new Animation2dAssetInspectorPanel(window, null!, null!, null!);
                var panel = (MGElement)typeof(Animation2dAssetInspectorPanel).GetMethod("CreateTimelinePanel", Members)!.Invoke(animation, null)!;
                var animationBar = (TimelineTransportBar)typeof(Animation2dAssetInspectorPanel).GetField("_transportBar", Members)!.GetValue(animation)!;
                return (panel, animationBar);
        }
    }
}
