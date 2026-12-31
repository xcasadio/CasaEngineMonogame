using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Serialization;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Animations;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The events of a clip through whole gestures: saved, closed and opened again; undone to the start and redone; copied to
/// another clip and saved there. The editor history and the project path are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AnimationClipEventRoundTripTests : IDisposable
{
    private const float Duration = 2f;
    private static readonly EditorHistoryContext Walk = new(EditorHistoryContextKind.AnimationClip, "animation-clip-round-trip-walk");
    private static readonly EditorHistoryContext Run = new(EditorHistoryContextKind.AnimationClip, "animation-clip-round-trip-run");

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-clip-round-trip-" + Guid.NewGuid().ToString("N"));

    public AnimationClipEventRoundTripTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
        Forget();
        WriteClip("Walk");
        WriteClip("Run");
    }

    public void Dispose()
    {
        Forget();
        EditorHistoryService.Current.Deactivate();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    private static void Forget()
    {
        foreach (var context in new[] { Walk, Run })
        {
            EditorHistoryService.Current.Remove(context);
            EditorDirtyStateService.Current.Remove(context);
        }
    }

    private string FileOf(string clip) => Path.Combine(_directory, clip + ".skeletonAnim");

    private void WriteClip(string name)
        => File.WriteAllText(FileOf(name), new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = name,
            ["skeleton_asset_id"] = "4f4b4a1e-2a7e-4a57-8d3b-9f0f4f2a9c10",
            ["duration_seconds"] = Duration,
            ["joint_tracks"] = new JArray(new JObject { ["joint_name"] = "Root" }),
        }.ToString());

    /// <summary>A new document on the file of a clip, as a tab opened on it after the previous one was closed.</summary>
    private AnimationClipPreviewPanel Open(string clip, EditorHistoryContext context)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var document = new AnimationClipPreviewPanel(window, null, runtime);
        document.SetHistoryContextId(context.Id);

        var skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });
        var asset = new AnimationClipAsset();
        asset.Load(JsonHelper.ParseObject(File.ReadAllText(FileOf(clip))));
        Set(document, "_animationClipAsset", asset);
        Set(document, "_loadedRelativePath", clip + ".skeletonAnim");
        Set(document, "_selectedClip", new AnimationClip(clip, skeleton, Array.Empty<JointAnimationTrack>(), Duration));
        document.ShowClipEvents(asset.Events);
        EditorHistoryService.Current.SetActiveContext(context);
        return document;
    }

    private static void Set(AnimationClipPreviewPanel document, string field, object value)
        => typeof(AnimationClipPreviewPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(document, value);

    private static void Add(AnimationClipPreviewPanel document, AnimationEventAsset value)
        => document.ApplyEventEdit("Add event",
            AnimationEventListEdits.Insert(document.EditableEvents, new[] { value }, value.TimeSeconds, Duration));

    private static AnimationEventAsset FullEvent() => new(0.5f, "Footstep", Guid.NewGuid(), "left_foot")
    {
        Sound = new AnimationEventSoundAsset(Guid.NewGuid(), 0.25f, "Root", true, "steps")
        {
            Surfaces = new[] { new AnimationEventSurfaceSoundAsset("wood", Guid.NewGuid()) },
        },
    };

    private static void AssertSameEvent(AnimationEventAsset expected, AnimationEventAsset actual)
    {
        Assert.Equal(expected.TimeSeconds, actual.TimeSeconds, 4);
        Assert.Equal(expected.EventName, actual.EventName);
        Assert.Equal(expected.SpriteAssetId, actual.SpriteAssetId);
        Assert.Equal(expected.TargetPartId, actual.TargetPartId);
        Assert.Equal(expected.Sound?.SoundAssetId, actual.Sound?.SoundAssetId);
        Assert.Equal(expected.Sound?.Volume, actual.Sound?.Volume);
        Assert.Equal(expected.Sound?.BoneName, actual.Sound?.BoneName);
        Assert.Equal(expected.Sound?.Follow, actual.Sound?.Follow);
        Assert.Equal(expected.Sound?.Group, actual.Sound?.Group);
        Assert.Equal(expected.Sound?.Surfaces, actual.Sound?.Surfaces);
    }

    [Fact]
    public void ASavedEventIsAllThereWhenTheClipIsOpenedAgain()
    {
        AnimationEventAsset written = FullEvent();
        var document = Open("Walk", Walk);
        Add(document, written);
        Assert.True(document.TrySaveDocument(out string error), error);

        var reopened = Open("Walk", Run);

        AssertSameEvent(written, Assert.Single(reopened.ClipEvents));
    }

    [Fact]
    public void EverythingIsUndoneToTheStartThenRedoneAndSaved()
    {
        var document = Open("Walk", Walk);
        Add(document, new AnimationEventAsset(0.3f, "Step"));
        Add(document, FullEvent());
        int first = document.EditableEvents[0].Id;
        document.ApplyEventEdit("Move event", AnimationEventListEdits.Move(document.EditableEvents, new[] { first }, 1f, Duration));
        document.ApplyEventEdit("Remove event", AnimationEventListEdits.Delete(document.EditableEvents, new[] { first }));
        AnimationEventAsset[] last = document.ClipEvents.ToArray();

        int undone = 0;
        while (EditorHistoryService.Current.Undo())
        {
            undone++;
        }

        Assert.Equal(4, undone);
        Assert.Empty(document.ClipEvents);

        while (EditorHistoryService.Current.Redo())
        {
        }

        Assert.Equal(last, document.ClipEvents);
        Assert.True(document.TrySaveDocument(out string error), error);
        AssertSameEvent(Assert.Single(last), Assert.Single(Open("Walk", Run).ClipEvents));
    }

    [Fact]
    public void AnEventPastedInAnotherClipIsSavedThereAndLeavesTheFirstClipUnchanged()
    {
        AnimationEventAsset written = FullEvent();
        var walk = Open("Walk", Walk);
        Add(walk, written);
        Assert.True(walk.TrySaveDocument(out string error), error);
        string walkFile = File.ReadAllText(FileOf("Walk"));

        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 320);
        desktop.Windows.Add(window);
        var timeline = new AnimationClipTimelinePanel(window);
        window.SetContent(timeline.CreateContent());
        timeline.SetDocument(walk);
        timeline.Update();
        timeline.Timeline.SetSelectedItemId(AnimationClipTimelinePanel.GetItemId(walk.EditableEvents[0].Id), true);
        Assert.True(timeline.Timeline.TryCopySelectedItem());

        var run = Open("Run", Run);
        timeline.SetDocument(run);
        Assert.True(timeline.Timeline.TryPasteToSelectedTrack(1.5f));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Empty(run.ClipEvents);
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.True(run.TrySaveDocument(out error), error);

        AssertSameEvent(written with { TimeSeconds = 1.5f }, Assert.Single(Open("Run", Walk).ClipEvents));
        Assert.Equal(walkFile, File.ReadAllText(FileOf("Walk")));
    }
}
