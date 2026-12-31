using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline.Editing;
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
    public void The_Duration_Is_Read_Only_And_The_Events_Can_Be_Edited()
    {
        var (timeline, document) = Open();

        TimelineModel model = timeline.Timeline.Model!;
        Assert.Equal(2f, model.DurationSeconds);
        Assert.Equal(new[] { "Duration", "Events" }, model.Tracks.Select(track => track.Label));
        Assert.Equal(new[] { false, true }, model.Tracks.Select(track => track.IsEditable));
        Assert.Equal(new[] { 0f, 0.3f, 1.2f }, model.Items.Select(item => item.StartTime));
        Assert.Equal(new[] { "Walk", "Step", "Hit" }, model.Items.Select(item => item.DisplayName));
        Assert.False(model.Items[0].CanMove || model.Items[0].IsEditable);
        Assert.All(model.Items.Skip(1), item => Assert.True(item.CanMove && item.IsEditable));
        Assert.Same(document, timeline.Bar.Transport);
        Assert.Same(document, timeline.Timeline.Transport);
    }

    [Fact]
    public void A_Duplicate_At_The_Playhead_Lands_On_An_Image()
    {
        var (timeline, document) = Open();
        Select(timeline, 0);

        Assert.True(timeline.Timeline.TryDuplicateSelectedItem(0.3427f));

        Assert.Equal(21f / 60f, document.ClipEvents[1].TimeSeconds, 5);
    }

    [Fact]
    public void A_Dragged_Event_Goes_To_An_Image_Or_Sticks_Within_Eight_Pixels_Of_The_Playhead_And_The_Events()
    {
        var (timeline, _) = Open();
        float pixel = 1f / timeline.Timeline.ViewTransform.PixelsPerSecond;
        timeline.Timeline.SetCurrentTimeSeconds(0.7213f);

        Assert.Equal(0.5f, Snap(timeline, 0, 0.5037f), 5);
        // Attracted by the playhead at 0.7213 s, then put on the image of the playhead.
        Assert.Equal(43f / 60f, Snap(timeline, 0, 0.7213f + 6f * pixel), 5);
        Assert.Equal(1.2f, Snap(timeline, 0, 1.2f - 6f * pixel), 5);
        float far = 0.7213f + 12f * pixel;
        Assert.Equal(MathF.Round(far * 60f) / 60f, Snap(timeline, 0, far), 5);
    }

    [Fact]
    public void A_Dragged_Event_Stays_Between_The_First_Image_And_The_End_Of_The_Clip()
    {
        var (timeline, _) = Open();

        Assert.Equal(1f / 60f, Snap(timeline, 0, -1f), 5);
        Assert.Equal(2f, Snap(timeline, 0, 5f), 5);
    }

    [Fact]
    public void A_Dragged_Group_Stays_In_The_Clip_As_A_Block()
    {
        var (timeline, _) = Open();
        Select(timeline, 0);
        timeline.Timeline.ToggleItemSelection(Events(timeline)[1].Id, true);

        // The events are 0.9 s apart: the first one stops there before the end.
        Assert.Equal(1.1f, Snap(timeline, 0, 5f), 5);
        Assert.Equal(1f / 60f, Snap(timeline, 0, -1f), 5);
        Assert.Equal(1f / 60f + 0.9f, Snap(timeline, 1, -1f), 5);
    }

    private static float Snap(AnimationClipTimelinePanel timeline, int index, float time)
        => timeline.Timeline.EditPolicy!.SnapTime(time, new TimelineSnapContext
        {
            Model = timeline.Timeline.Model!,
            Item = Events(timeline)[index],
            SnapSettings = timeline.Timeline.SnapSettings,
        });

    private static TimelineItem[] Events(AnimationClipTimelinePanel timeline)
        => timeline.Timeline.Model!.Items.Where(item => item.Source is int).ToArray();

    private static string[] Names(AnimationClipPreviewPanel document) => document.ClipEvents.Select(item => item.EventName).ToArray();

    private static void Select(AnimationClipTimelinePanel timeline, int index)
        => timeline.Timeline.SetSelectedItemId(Events(timeline)[index].Id, true);

    [Fact]
    public void A_Clip_Without_Events_Has_Its_Track_And_Takes_A_First_Event()
    {
        var (timeline, document) = Open();
        document.ShowClipEvents(Array.Empty<AnimationEventAsset>());
        timeline.Update();

        Assert.Equal(new[] { "Duration", "Events" }, timeline.Timeline.Model!.Tracks.Select(track => track.Label));
        Assert.True(timeline.AddButton.IsEnabled);
        Assert.True(timeline.Timeline.TryInsertAtSelectedTrack(0.5f));

        Assert.Equal(new[] { "NewEvent" }, Names(document));
        Assert.Equal(new[] { document.EditableEvents[0].Id }, document.SelectedEventIds);
        Assert.Equal(AnimationClipTimelinePanel.GetItemId(document.EditableEvents[0].Id), timeline.Timeline.ViewState.SelectedItemId);
    }

    [Fact]
    public void The_Keys_Of_The_Control_Delete_Duplicate_Copy_And_Paste()
    {
        var (timeline, document) = Open();
        Select(timeline, 0);
        Assert.Equal(new[] { document.EditableEvents[0].Id }, document.SelectedEventIds);

        Assert.True(timeline.Timeline.TryDuplicateSelectedItem(0.6f));
        Assert.Equal(new[] { 0.3f, 0.6f, 1.2f }, document.ClipEvents.Select(item => item.TimeSeconds));
        Assert.True(timeline.Timeline.TryCopySelectedItem());
        Assert.True(timeline.Timeline.TryPasteToSelectedTrack(1.5f));
        Assert.Equal(new[] { "Step", "Step", "Hit", "Step" }, Names(document));
        Assert.True(timeline.Timeline.TryDeleteSelectedItem());
        Assert.Equal(new[] { "Step", "Step", "Hit" }, Names(document));
    }

    [Fact]
    public void A_Group_Moves_And_Is_Deleted_Together()
    {
        var (timeline, document) = Open();
        Select(timeline, 0);
        timeline.Timeline.ToggleItemSelection(Events(timeline)[1].Id, true);
        Assert.Equal(2, document.SelectedEventIds.Count);

        timeline.Timeline.CommitDraggedItems(Events(timeline)[0].Id, 0.5f);
        Assert.Equal(new[] { 0.5f, 1.4f }, document.ClipEvents.Select(item => MathF.Round(item.TimeSeconds, 3)));
        Assert.True(timeline.Timeline.TryDeleteSelectedItem());
        Assert.Empty(document.ClipEvents);
    }

    [Fact]
    public void Events_Of_One_Instant_Stay_Within_Reach_Of_The_Menu()
    {
        var (timeline, document) = Open();
        document.ShowClipEvents(new[] { new AnimationEventAsset(0.3f, "Step"), new AnimationEventAsset(0.3f, "Dust") });
        timeline.Update();
        TimelineItem top = Events(timeline)[1];
        Assert.Contains("Step", top.ToolTipText);
        Assert.Contains("Dust", top.ToolTipText);

        var menu = timeline.BuildMenu(timeline.Timeline.Model!.Tracks[1], top, 0.3f);
        menu.Single(entry => entry.Label == "Select Step").Run!();

        Assert.Equal(new[] { document.EditableEvents[0].Id }, document.SelectedEventIds);
    }

    [Fact]
    public void An_Event_Is_Pasted_In_Another_Clip_With_Its_Sound()
    {
        var (timeline, document) = Open();
        var sound = new AnimationEventSoundAsset(Guid.NewGuid(), Volume: 0.5f);
        document.ShowClipEvents(new[] { new AnimationEventAsset(0.3f, "Step") { Sound = sound } });
        timeline.Update();
        Select(timeline, 0);
        Assert.True(timeline.Timeline.TryCopySelectedItem());

        var (_, other) = Open();
        other.ShowClipEvents(Array.Empty<AnimationEventAsset>());
        timeline.SetDocument(other);
        Assert.True(timeline.Timeline.TryPasteToSelectedTrack(1f));

        AnimationEventAsset pasted = Assert.Single(other.ClipEvents);
        Assert.Equal(1f, pasted.TimeSeconds, 3);
        Assert.Equal(sound, pasted.Sound);
        Assert.Single(document.ClipEvents);
    }

    [Fact]
    public void The_Timeline_Follows_A_Selection_Made_By_The_Document()
    {
        var (timeline, document) = Open();
        Select(timeline, 1);

        document.SelectEvents(Array.Empty<int>());
        timeline.Update();

        Assert.Null(timeline.Timeline.ViewState.SelectedItemId);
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
