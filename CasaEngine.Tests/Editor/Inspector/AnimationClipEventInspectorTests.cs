#nullable enable

using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a clip document follows the selected events (ADR-0557): one, several or none. The editor history is
/// global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AnimationClipEventInspectorTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.AnimationClip, "animation-clip-inspector-tests");

    public AnimationClipEventInspectorTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    [Fact]
    public void NoEventShowsTheClipWithoutItsDurationNorItsEventCount()
    {
        var rig = Open();

        Assert.Equal(new[] { "clip" }, Categories(rig));
        Assert.Equal(Visibility.Collapsed, rig.Document.BackToClipButton!.Visibility);
        Assert.True(rig.Inspector.Tree.TryFind("clip", out InspectorNode clip));
        Assert.Equal(new[] { "Skeleton", "Preview model", "Blend clip", "Root Motion Δ", "Last event" },
            clip.Children.Where(node => node.Kind == InspectorNodeKind.Property).Select(node => node.DisplayName));
        Assert.All(clip.Children.Where(node => node.Kind == InspectorNodeKind.Property), node => Assert.True(node.Property.IsReadOnly));
    }

    [Fact]
    public void TheFileOfTheClipIsWrittenInFullOnALineOfTheWholeWidth()
    {
        var rig = Open();
        Set(rig.Document, "_loadedRelativePath", @"Models\Soldier_Walk.skeletonAnim");

        rig.Document.SelectEvents(new[] { rig.Document.EditableEvents[0].Id });
        rig.Document.SelectEvents(Array.Empty<int>());

        Assert.True(rig.Inspector.Tree.TryFind("clip/file", out InspectorNode file));
        Assert.True(file.CustomElementSpansRow);
        var line = Assert.IsType<MGTextBlock>(file.CustomElement);
        Assert.True(line.WrapText);
        Assert.Equal(FTTokenizer.EscapeMarkdown(@"File: Models\Soldier_Walk.skeletonAnim"), line.Text);
    }

    [Fact]
    public void TheStatusLineDoesNotRepeatTheBlendClipRow()
    {
        var rig = Open();
        Set(rig.Document, "_blendReferenceClip", Get<AnimationClip>(rig.Document, "_selectedClip"));

        rig.Document.ShowBlendStatus();

        Assert.Equal(Visibility.Collapsed, Get<MGTextBlock>(rig.Document, "_statusText").Visibility);
    }

    [Fact]
    public void TheStatusLineSaysWhyNothingCanBeBlended()
    {
        var rig = Open();

        rig.Document.ShowBlendStatus();

        MGTextBlock status = Get<MGTextBlock>(rig.Document, "_statusText");
        Assert.Equal(Visibility.Visible, status.Visibility);
        Assert.Contains("No secondary clip", status.Text);
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(2f, false)]
    [InlineData(2.5f, true)]
    public void TheLoopPeriodIsShownOnlyPastTheDuration(float loopPeriod, bool shown)
    {
        var rig = Open(loopPeriod);

        Assert.Equal(shown, InspectorAdoptionAssert.HasNode(rig.Inspector, "clip/loop_period"));
    }

    [Fact]
    public void OneEventShowsItsFieldsAndSeveralShowTheirNumber()
    {
        var rig = Open();

        Select(rig, 0);
        Assert.Equal(new[] { "event", "sound" }, Categories(rig));
        Assert.Equal(Visibility.Visible, rig.Document.BackToClipButton!.Visibility);
        Assert.Equal("Step", Property<string>(rig, "event/name").GetValue());
        Assert.False(InspectorAdoptionAssert.HasNode(rig.Inspector, "sound/volume"));

        Select(rig, 0, 1);
        Assert.Equal(new[] { "selection" }, Categories(rig));
        Assert.Equal("2 events", Property<string>(rig, "selection/count").GetValue());
    }

    [Fact]
    public void TheButtonGoesBackToTheClipAndLeavesThePlayheadWhereItIs()
    {
        var rig = Open();
        ((ITimelineTransport)rig.Document).SeekTo(1.5);
        Select(rig, 0);

        rig.Document.BackToClipButton!.Command(rig.Document.BackToClipButton);

        Assert.Empty(rig.Document.SelectedEventIds);
        Assert.Equal(new[] { "clip" }, Categories(rig));
        Assert.Equal(1.5, ((ITimelineTransport)rig.Document).TimeSeconds, 4);
    }

    [Fact]
    public void EscapeInTheTimelineGoesBackToTheClipAndLeavesThePlayheadWhereItIs()
    {
        var rig = Open();
        var timeline = new AnimationClipTimelinePanel(rig.Window);
        timeline.SetDocument(rig.Document);
        ((ITimelineTransport)rig.Document).SeekTo(1.5);
        timeline.Timeline.SetSelectedItemId(AnimationClipTimelinePanel.GetItemId(rig.Document.EditableEvents[0].Id), true);

        var handler = timeline.Timeline.GetType().GetMethod("HandleShortcut", BindingFlags.Instance | BindingFlags.NonPublic)!;
        handler.Invoke(timeline.Timeline, new object[] { Keys.Escape, false });

        Assert.Empty(rig.Document.SelectedEventIds);
        Assert.Equal(new[] { "clip" }, Categories(rig));
        Assert.Equal(1.5, ((ITimelineTransport)rig.Document).TimeSeconds, 4);
    }

    [Fact]
    public void EachWrittenFieldIsOneEntryOfTheHistory()
    {
        var rig = Open();
        Select(rig, 0);
        Guid soundId = Guid.NewGuid();

        Assert.True(Property<string>(rig, "event/name").TrySetValue("Stomp"));
        Assert.True(Property<float>(rig, "event/time").TrySetValue(0.5f));
        Assert.True(Property<Guid>(rig, "sound/asset").TrySetValue(soundId));
        Assert.True(Property<float>(rig, "sound/volume").TrySetValue(0.5f));
        Assert.True(Property<bool>(rig, "sound/follow").TrySetValue(true));
        Assert.True(Property<string>(rig, "sound/group").TrySetValue("feet"));

        AnimationEventAsset edited = rig.Document.ClipEvents[0];
        Assert.Equal("Stomp", edited.EventName);
        Assert.Equal(0.5f, edited.TimeSeconds);
        Assert.Equal(new AnimationEventSoundAsset(soundId, 0.5f, Follow: true, Group: "feet"), edited.Sound);
        for (int undo = 0; undo < 6; undo++)
        {
            Assert.True(EditorHistoryService.Current.Undo());
        }

        Assert.False(EditorHistoryService.Current.Undo());
        Assert.Equal(new AnimationEventAsset(0.3f, "Step"), rig.Document.ClipEvents[0]);
    }

    [Fact]
    public void ClearingTheSoundRemovesAllOfIt()
    {
        var rig = Open();
        Select(rig, 0);
        Property<Guid>(rig, "sound/asset").TrySetValue(Guid.NewGuid());
        rig.Document.AddSurface();

        Property<Guid>(rig, "sound/asset").TrySetValue(Guid.Empty);

        Assert.Null(rig.Document.ClipEvents[0].Sound);
        Assert.Equal(new[] { "event", "sound" }, Categories(rig));
    }

    [Fact]
    public void SurfacesAreAddedAndRemoved()
    {
        var rig = Open();
        Select(rig, 0);
        Guid soundId = Guid.NewGuid();
        Property<Guid>(rig, "sound/asset").TrySetValue(soundId);

        rig.Document.AddSurface();
        rig.Document.AddSurface();

        Assert.Equal(new[] { new AnimationEventSurfaceSoundAsset("surface", soundId), new AnimationEventSurfaceSoundAsset("surface2", soundId) },
            rig.Document.ClipEvents[0].Sound!.Surfaces);
        Assert.Equal("surface2", Property<string>(rig, "surfaces/surface1/tag").GetValue());

        rig.Document.RemoveSurface(0);

        Assert.Equal("surface2", Property<string>(rig, "surfaces/surface0/tag").GetValue());
        Assert.False(InspectorAdoptionAssert.HasNode(rig.Inspector, "surfaces/surface1"));
    }

    [Fact]
    public void ARefusedValueStaysOutAndIsNamedUnderItsRow()
    {
        var rig = Open();
        Select(rig, 0);
        IInspectorProperty<string> name = Property<string>(rig, "event/name");

        Assert.False(name.TrySetValue(" "));

        Assert.Contains("event_name", name.ErrorMessage);
        Assert.Equal("Step", rig.Document.ClipEvents[0].EventName);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void AnEventAtTimeZeroWarnsThatTheGameNeverFiresIt()
    {
        var rig = Open();
        Select(rig, 0);
        IInspectorProperty<float> time = Property<float>(rig, "event/time");
        Assert.Null(time.ErrorMessage);

        Assert.True(time.TrySetValue(0f));

        Assert.Contains("never fires", time.ErrorMessage);
    }

    [Fact]
    public void TheShownLastEventFollowsThePlayback()
    {
        var rig = Open();
        HeadlessUiTestHarness.AdvanceFrame(rig.Runtime, rig.Window.Desktop, 0);
        HeadlessUiTestHarness.AdvanceFrame(rig.Runtime, rig.Window.Desktop, 16);
        Assert.True(rig.Inspector.Tree.TryFind("clip/last_event", out InspectorNode node));
        Assert.True(rig.Inspector.TryGetRow(node, out InspectorRow row));
        Assert.Equal("<none>", InspectorAdoptionAssert.TextBoxOf(row.Editor).Text);

        var clipNode = (AnimationClipNode)typeof(AnimationClipPreviewPanel)
            .GetField("_selectedClipNode", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(rig.Document)!;
        clipNode.TimeSeconds = 0.4f;
        Invoke(rig, "RecordCrossedEvent", 0.2f);
        Invoke(rig, "RefreshMetricsText");

        Assert.Equal("Step", InspectorAdoptionAssert.TextBoxOf(row.Editor).Text);
    }

    private static void Invoke(Rig rig, string method, params object[] arguments)
        => typeof(AnimationClipPreviewPanel).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(rig.Document, arguments);

    [Fact]
    public void AValueBeingTypedIsWrittenBeforeTheSelectionChanges()
    {
        var rig = Open();
        Select(rig, 0);
        HeadlessUiTestHarness.AdvanceFrame(rig.Runtime, rig.Window.Desktop, 0);
        HeadlessUiTestHarness.AdvanceFrame(rig.Runtime, rig.Window.Desktop, 16);
        Assert.True(rig.Inspector.Tree.TryFind("event/name", out InspectorNode name));
        Assert.True(rig.Inspector.TryGetRow(name, out InspectorRow row));
        IInspectorValueEditor editor = row.Editor;
        InspectorAdoptionAssert.TypeWithoutEnter(editor, "Stomp");

        Select(rig, 1);

        Assert.Equal("Stomp", rig.Document.ClipEvents[0].EventName);
    }

    [Fact]
    public void TheUndoOfARenameSaysWhatItUndoes()
    {
        var rig = Open();
        Select(rig, 0);

        Property<string>(rig, "event/name").TrySetValue("Stomp");

        Assert.Equal("Set event name", EditorHistoryService.Current.UndoDescription);
    }

    [Fact]
    public void AnEventWithABoneTheSkeletonLacksKeepsItsOtherFieldsEditableAndSaysSo()
    {
        var rig = Open();
        ShowSound(rig, new AnimationEventSoundAsset(Guid.NewGuid(), BoneName: "Tail"));

        Property<string>(rig, "event/name").TrySetValue("Stomp");

        Assert.Equal("Stomp", rig.Document.ClipEvents[0].EventName);
        Assert.True(rig.Inspector.Tree.TryFind("sound/bone", out InspectorNode bone));
        Assert.Contains("Tail", bone.Property.ErrorMessage);
    }

    [Fact]
    public void ASurfaceIsAddedToAnEventWithABoneTheSkeletonLacks()
    {
        var rig = Open();
        ShowSound(rig, new AnimationEventSoundAsset(Guid.NewGuid(), BoneName: "Tail"));

        rig.Document.AddSurface();

        Assert.Single(rig.Document.ClipEvents[0].Sound!.Surfaces);
    }

    [Fact]
    public void ARefusedSurfaceIsNamedUnderTheSurfaces()
    {
        var rig = Open();
        ShowSound(rig, new AnimationEventSoundAsset(Guid.Empty));
        Assert.True(rig.Inspector.Tree.TryFind("surfaces/error", out InspectorNode node));
        var line = Assert.IsType<MGTextBlock>(node.CustomElement);
        Assert.Equal(Visibility.Collapsed, line.Visibility);

        rig.Document.AddSurface();

        Assert.Empty(rig.Document.ClipEvents[0].Sound!.Surfaces);
        Assert.Equal(Visibility.Visible, line.Visibility);
        Assert.Contains("sound_asset_id", line.Text);
    }

    private static void ShowSound(Rig rig, AnimationEventSoundAsset sound)
    {
        rig.Document.ShowClipEvents(new[] { new AnimationEventAsset(0.3f, "Step") { Sound = sound } });
        Select(rig, 0);
    }

    private sealed record Rig(AnimationClipPreviewPanel Document, MGWindow Window, HeadlessUiTestHarness.HeadlessRuntime Runtime)
    {
        public MGInspector Inspector => Document.Inspector;
    }

    private static Rig Open(float loopPeriod = 0f)
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var editorRuntime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var document = new AnimationClipPreviewPanel(window, null, editorRuntime);
        document.SetHistoryContextId(Context.Id);

        var skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });
        var clip = new AnimationClip("Walk", skeleton, Array.Empty<JointAnimationTrack>(), 2f, loopPeriodSeconds: loopPeriod);
        Set(document, "_selectedClip", clip);
        Set(document, "_selectedClipNode", new AnimationClipNode(clip));
        Set(document, "_skinnedMeshComponent", new SkinnedMeshComponent());
        document.ShowClipEvents(new[] { new AnimationEventAsset(0.3f, "Step"), new AnimationEventAsset(1.2f, "Hit") });

        window.SetContent(document.CreateInspectorContent());
        EditorHistoryService.Current.SetActiveContext(Context);
        return new Rig(document, window, runtime);
    }

    private static void Set(AnimationClipPreviewPanel document, string field, object value)
        => typeof(AnimationClipPreviewPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(document, value);

    private static T Get<T>(AnimationClipPreviewPanel document, string field)
        => (T)typeof(AnimationClipPreviewPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(document)!;

    private static void Select(Rig rig, params int[] indexes)
        => rig.Document.SelectEvents(indexes.Select(index => rig.Document.EditableEvents[index].Id).ToArray());

    private static string[] Categories(Rig rig) => InspectorAdoptionAssert.CategoryIds(rig.Inspector).ToArray();

    private static IInspectorProperty<T> Property<T>(Rig rig, string id) => InspectorAdoptionAssert.Property<T>(rig.Inspector, id);
}
