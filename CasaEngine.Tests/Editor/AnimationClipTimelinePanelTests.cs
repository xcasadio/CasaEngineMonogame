using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The read-only timeline of a skeletal clip and its playback bar (ADR-0550).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AnimationClipTimelinePanelTests
{
    [Fact]
    public void The_Timeline_Shows_The_Duration_And_The_Events_Without_Any_Edit()
    {
        var (timeline, document) = Open();

        TimelineModel model = timeline.Timeline.Model!;
        Assert.Equal(2f, model.DurationSeconds);
        Assert.Equal(new[] { "Duration", "Events" }, model.Tracks.Select(track => track.Label));
        Assert.Equal(new[] { 0f, 0.3f, 1.2f }, model.Items.Select(item => item.StartTime));
        Assert.Equal(new[] { "Walk", "Step", "Hit" }, model.Items.Select(item => item.DisplayName));
        Assert.All(model.Items, item =>
        {
            Assert.False(item.CanMove);
            Assert.False(item.IsEditable);
            Assert.False(item.CanResizeStart || item.CanResizeEnd);
        });
        Assert.Same(document, timeline.Bar.Transport);
        Assert.Same(document, timeline.Timeline.Transport);
    }

    [Fact]
    public void Moving_Pauses_The_Preview_At_A_Time_Of_The_Clip()
    {
        var (timeline, document) = Open();
        ITimelineTransport transport = document;
        Assert.Equal(TimelineTransportStatus.Playing, transport.Status);
        Assert.Equal(2d, transport.DurationSeconds);
        Assert.True(transport.Loop);
        Assert.Equal(1f, transport.Speed);

        transport.SeekTo(1.5);
        Assert.Equal(TimelineTransportStatus.Paused, transport.Status);
        Assert.Equal(1.5, transport.TimeSeconds, 4);

        transport.StepFrame(1);
        Assert.Equal(1.5 + (1d / 60d), transport.TimeSeconds, 4);
        transport.StepFrame(-1);
        Assert.Equal(1.5, transport.TimeSeconds, 4);

        transport.SeekTo(10);
        Assert.Equal(2d, transport.TimeSeconds, 4);
        transport.GoToStart();
        Assert.Equal(0d, transport.TimeSeconds);
        transport.StepFrame(-1);
        Assert.Equal(2d - (1d / 60d), transport.TimeSeconds, 4);

        transport.SetLoop(false);
        transport.GoToStart();
        transport.StepFrame(-1);
        Assert.Equal(0d, transport.TimeSeconds);

        transport.SetSpeed(0.5f);
        Assert.Equal(0.5f, transport.Speed);
        transport.TogglePlayPause();
        Assert.Equal(TimelineTransportStatus.Playing, transport.Status);

        timeline.Update();
        timeline.SetDocument(null);
        Assert.Null(timeline.Bar.Transport);
        Assert.Null(timeline.Timeline.Model);
    }

    [Fact]
    public void The_Blend_Partner_Follows_The_Time_Of_The_Previewed_Clip()
    {
        var (_, document) = Open();
        var partner = new AnimationClipNode(Clip("Idle", 4f));
        Set(document, "_blendReferenceClipNode", partner);

        ((ITimelineTransport)document).SeekTo(1.25);

        Assert.Equal(1.25f, partner.TimeSeconds);
    }

    [Fact]
    public void A_Document_Without_A_Clip_Says_Why_It_Cannot_Play()
    {
        var (timeline, document) = Open(withClip: false);

        Assert.NotNull(((ITimelineTransport)document).UnavailableReason);
        Assert.Null(timeline.Timeline.Model);
    }

    private static AnimationClip Clip(string name, float duration)
    {
        var skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });
        return new AnimationClip(name, skeleton, Array.Empty<JointAnimationTrack>(), duration);
    }

    private static (AnimationClipTimelinePanel Timeline, AnimationClipPreviewPanel Document) Open(bool withClip = true)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 320);
        desktop.Windows.Add(window);

        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var document = new AnimationClipPreviewPanel(window, null, runtime);
        if (withClip)
        {
            AnimationClip clip = Clip("Walk", 2f);
            Set(document, "_selectedClip", clip);
            Set(document, "_selectedClipNode", new AnimationClipNode(clip));
            Set(document, "_skinnedMeshComponent", new SkinnedMeshComponent());
            document.ShowClipEvents(new[] { new AnimationEventAsset(0.3f, "Step"), new AnimationEventAsset(1.2f, "Hit") });
        }

        var timeline = new AnimationClipTimelinePanel(window);
        window.SetContent(timeline.CreateContent());
        timeline.SetDocument(document);
        return (timeline, document);
    }

    private static void Set(AnimationClipPreviewPanel document, string field, object value)
        => typeof(AnimationClipPreviewPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(document, value);
}
