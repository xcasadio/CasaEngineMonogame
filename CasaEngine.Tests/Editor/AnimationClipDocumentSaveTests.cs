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
/// Saving the events of a clip (ADR-0557): only the <c>events</c> key of the file changes, and nothing is written when the
/// game would refuse to load an event. The editor history and the project path are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AnimationClipDocumentSaveTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.AnimationClip, "animation-clip-save-tests");

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-clip-save-" + Guid.NewGuid().ToString("N"));
    private readonly string _file;

    public AnimationClipDocumentSaveTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
        _file = Path.Combine(_directory, "Walk.skeletonAnim");
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    private static JObject ClipDocument() => new()
    {
        ["id"] = "0f1d1c4e-6a53-4d9e-9d5b-0a4f7c5a2b11",
        ["name"] = "Walk",
        ["skeleton_asset_id"] = "4f4b4a1e-2a7e-4a57-8d3b-9f0f4f2a9c10",
        ["duration_seconds"] = 2.0,
        ["joint_tracks"] = new JArray(new JObject { ["joint_name"] = "Root" }),
        ["editor_note"] = "kept",
    };

    private AnimationClipPreviewPanel Open()
    {
        File.WriteAllText(_file, ClipDocument().ToString());

        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var document = new AnimationClipPreviewPanel(window, null, runtime);
        document.SetHistoryContextId(Context.Id);

        var skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });
        var asset = new AnimationClipAsset();
        asset.Load(JsonHelper.ParseObject(File.ReadAllText(_file)));
        Set(document, "_animationClipAsset", asset);
        Set(document, "_loadedRelativePath", "Walk.skeletonAnim");
        Set(document, "_selectedClip", new AnimationClip("Walk", skeleton, Array.Empty<JointAnimationTrack>(), 2f));
        document.ShowClipEvents(asset.Events);
        EditorHistoryService.Current.SetActiveContext(Context);
        return document;
    }

    private static void Set(AnimationClipPreviewPanel document, string field, object value)
        => typeof(AnimationClipPreviewPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(document, value);

    private static void Add(AnimationClipPreviewPanel document, AnimationEventAsset value)
        => document.ApplyEventEdit("Add event", AnimationEventListEdits.Insert(document.EditableEvents, new[] { value }, value.TimeSeconds, 2f));

    private JObject ReadFile() => JsonHelper.ParseObject(File.ReadAllText(_file));

    [Fact]
    public void OnlyTheEventsKeyChanges()
    {
        var document = Open();
        Add(document, new AnimationEventAsset(0.5f, "Step"));

        Assert.True(document.TrySaveDocument(out string error), error);

        JObject saved = ReadFile();
        Assert.Equal("Step", (string?)saved["events"]![0]!["event_name"]);
        saved.Remove("events");
        Assert.True(JToken.DeepEquals(ClipDocument(), saved), saved.ToString());
    }

    [Fact]
    public void AFileChangedSinceTheOpeningKeepsItsNewContent()
    {
        var document = Open();
        Add(document, new AnimationEventAsset(0.5f, "Step"));
        JObject changed = ClipDocument();
        changed["duration_seconds"] = 3.0;
        File.WriteAllText(_file, changed.ToString());

        Assert.True(document.TrySaveDocument(out string error), error);

        Assert.Equal(3.0, (double)ReadFile()["duration_seconds"]!);
        Assert.NotNull(ReadFile()["events"]);
    }

    [Theory]
    [InlineData("bone", "Tail")]
    [InlineData("sound", "sound.sound_asset_id")]
    [InlineData("surfaces", "twice")]
    public void ARefusedEventIsNamedAndTheFileStaysUntouched(string fault, string expected)
    {
        var document = Open();
        Guid soundId = Guid.NewGuid();
        AnimationEventSoundAsset sound = fault switch
        {
            "bone" => new AnimationEventSoundAsset(soundId, BoneName: "Tail"),
            "sound" => new AnimationEventSoundAsset(Guid.Empty),
            _ => new AnimationEventSoundAsset(soundId)
            {
                Surfaces = new[] { new AnimationEventSurfaceSoundAsset("wood", soundId), new AnimationEventSurfaceSoundAsset("Wood", soundId) },
            },
        };
        Add(document, new AnimationEventAsset(0.5f, "Footstep") { Sound = sound });
        string before = File.ReadAllText(_file);

        Assert.False(document.TrySaveDocument(out string error));

        Assert.Contains("Footstep", error);
        Assert.Contains(expected, error);
        Assert.Equal(before, File.ReadAllText(_file));
    }

    [Fact]
    public void ADeletedFileIsNotWrittenBack()
    {
        var document = Open();
        Add(document, new AnimationEventAsset(0.5f, "Step"));
        File.Delete(_file);

        Assert.False(document.TrySaveDocument(out string error));

        Assert.Contains("no longer exists", error);
        Assert.False(File.Exists(_file));
    }

    [Fact]
    public void ReloadDropsTheChangesAndTheirHistory()
    {
        var document = Open();
        Add(document, new AnimationEventAsset(0.5f, "Step"));
        Assert.True(EditorDirtyStateService.Current.IsDirty(Context));

        Assert.True(document.ReloadFromDisk());

        Assert.Empty(document.ClipEvents);
        Assert.False(EditorDirtyStateService.Current.IsDirty(Context));
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void AChangeTheHistoryCannotRecordStillMarksTheDocument()
    {
        var document = Open();
        EditorHistoryService.Current.IsSuspended = true;
        try
        {
            Add(document, new AnimationEventAsset(0.5f, "Step"));
        }
        finally
        {
            EditorHistoryService.Current.IsSuspended = false;
        }

        Assert.True(document.HasUnrecordedChanges);
        Assert.True(document.TrySaveDocument(out string error), error);
        Assert.False(document.HasUnrecordedChanges);
    }
}
