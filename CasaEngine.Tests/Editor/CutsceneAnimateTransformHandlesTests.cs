#nullable enable
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.ViewportHandles.Cutscenes;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.ContentBrowser;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0638: the movement actions of a preview that need the pose the entity had when they started.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneAnimateTransformHandlesTests : IDisposable
{
    private const string ContextId = CasaEngine.Editor.Workspaces.EditorPanelIds.CutsceneAssetDocumentPrefix + "animate";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Cutscene, ContextId);
    private static readonly Quaternion Turned = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
    private static readonly CutsceneStartPose Pose = new("hero", new Vector3(5, 0, 0), new Vector3(5, 0, 0), Quaternion.Identity, 1f);

    private readonly string _projectDirectory;
    private readonly string _previousProjectPath;
    private readonly CutsceneAssetInspectorPanel _panel;
    private readonly CutsceneViewportHandles _handles;

    public CutsceneAnimateTransformHandlesTests()
    {
        _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-cutscene-animate-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_projectDirectory);
        _previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();

        var document = JObject.Parse("""
            {
              "id": "7d6b1f0a-3c2e-4a58-9d41-2b8e5c7f9a10", "name": "Walk", "type": "CutsceneAsset",
              "root_action": { "type": "Sequence", "actions": [
                { "type": "AnimateTransform", "entity": "hero", "tracks": { "position": { "keys": [
                  { "t": 0, "v": { "x": 0, "y": 0, "z": 0 } }, { "t": 1, "v": { "x": 2, "y": 0, "z": 0 } } ] } } },
                { "type": "FollowPath", "entity": "hero", "points": [
                  { "time": 0, "position": { "x": 0, "y": 0, "z": 0 } }, { "time": 1, "position": { "x": 2, "y": 0, "z": 1 } } ] }
              ] }
            }
            """);
        document["version"] = CutsceneAsset.CurrentVersion;
        document["schema_version"] = CutsceneAsset.CurrentVersion;
        string fullPath = Path.Combine(_projectDirectory, "Walk.cutscene");
        File.WriteAllText(fullPath, document.ToString());
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(fullPath, out var session));

        var harness = ContentBrowserViewTestHarness.Create(900, 900);
        _panel = new CutsceneAssetInspectorPanel(harness.Window);
        _panel.SetHistoryContextId(ContextId);
        EditorHistoryService.Current.SetActiveContext(Context);
        _panel.LoadAsset(session!, fullPath);
        _handles = new CutsceneViewportHandles(_panel, EditorHistoryService.Current);
    }

    public void Dispose()
    {
        _handles.Dispose();
        _panel.Dispose();
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EditorDirtyStateService.Current.Remove(Context);
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();
        try
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is harmless.
        }
    }

    private CutsceneActionData Child(int index) => ((SequenceCutsceneActionData)_panel.Session!.Asset.RootAction!).Actions[index];

    private AnimateTransformCutsceneActionData Animate => (AnimateTransformCutsceneActionData)Child(0);

    private FollowPathCutsceneActionData Follow => (FollowPathCutsceneActionData)Child(1);

    private Vector3 KeyValue(int index)
    {
        Vector4 value = Animate.FindTrack(VisualEffectProperty.Position).Keys[index].Value;
        return new Vector3(value.X, value.Y, value.Z);
    }

    private IEnumerable<Vector3> Positions => _handles.Items.Select(item => item.Handle.WorldPosition);

    private void Select(CutsceneActionData action)
    {
        Assert.True(_panel.SelectAction(action));
        _handles.Refresh(true);
    }

    [Fact]
    public void WithoutAStartPose_NothingIsDrawn_AndTheStartCommandIsRefused()
    {
        Select(Animate);

        Assert.Empty(_handles.Items);
        Assert.Empty(_handles.Lines);
        Assert.Empty(_handles.Marks);
        Assert.Contains("start of this action", _panel.Message);

        Assert.NotNull(_panel.StartAtEntity(Follow));
        Assert.Equal(Vector3.Zero, Follow.Points[0].Position);
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
    }

    [Fact]
    public void ASmoothPositionTrack_IsDrawnAsItIsPlayed()
    {
        var tracks = new JObject
        {
            ["position"] = JObject.Parse("""
                { "interpolation": "smooth", "keys": [ { "t": 0, "v": { "x": 0, "y": 0, "z": 0 } },
                  { "t": 1, "v": { "x": 2, "y": 0, "z": 0 } }, { "t": 2, "v": { "x": 3, "y": 4, "z": 0 } } ] }
                """),
        };
        var json = new JObject { ["type"] = "AnimateTransform", ["entity"] = "hero", ["tracks"] = tracks };
        var root = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(), ["name"] = "Curve", ["type"] = "CutsceneAsset",
            ["version"] = CutsceneAsset.CurrentVersion, ["schema_version"] = CutsceneAsset.CurrentVersion, ["root_action"] = json,
        };
        string fullPath = Path.Combine(_projectDirectory, "Curve.cutscene");
        File.WriteAllText(fullPath, root.ToString());
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(fullPath, out var session));
        _panel.LoadAsset(session!, fullPath);
        var animate = (AnimateTransformCutsceneActionData)_panel.Session!.Asset.RootAction!;
        _panel.StartPoses.Add(animate, Pose);
        Select(animate);

        Assert.True(_handles.Lines.Count > 2);
        int steps = _handles.Lines.Count / 2;
        var played = animate.FindTrack(VisualEffectProperty.Position);
        for (int line = 0; line < _handles.Lines.Count; line++)
        {
            double time = (line + 1) / (double)steps;
            Vector3 expected = Pose.WorldPosition + played.EvaluateVector3(time);
            Assert.True(Vector3.Distance(expected, _handles.Lines[line].End) < 1e-4f, $"line {line}");
        }

        // The second segment bends away from its chord.
        Vector3 middle = _handles.Lines[steps + steps / 2 - 1].End;
        Assert.True(Vector3.Distance(middle, Pose.WorldPosition + new Vector3(2.5f, 2f, 0f)) > 0.05f);
    }

    [Fact]
    public void AMeasuredPose_ShowsTheKeys_AndADragWritesTheOffsetAsOneEntry()
    {
        Select(Animate);
        _panel.StartPoses.Add(Animate, Pose);
        _handles.Refresh(true);

        Assert.Empty(_panel.Message);
        Assert.Equal(new[] { new Vector3(5, 0, 0), new Vector3(7, 0, 0) }, Positions);
        Assert.Single(_handles.Lines);
        Assert.Equal(9, _handles.Marks.Count);

        var key = new CutsceneMovementKey(Animate, CutsceneMovementKeyKind.Position, 1);
        Assert.True(_panel.SelectKey(key));
        _handles.Refresh(true);
        Assert.True(_handles.TryGetSelectedHandle(out var target, out var handle));
        Assert.True(_handles.Session.Arm(target!, handle.Id));
        Assert.True(_handles.Session.Move(new Vector3(0, 0, 3)));
        _handles.Refresh(true);

        Assert.Equal(new Vector3(7, 0, 3), Positions.Last());
        Assert.Equal(new Vector3(2, 0, 0), KeyValue(1));

        Assert.True(_handles.Session.Commit());
        Assert.Equal(new Vector3(2, 0, 3), KeyValue(1));
        Assert.Equal(key, _panel.SelectedKey);

        EditorHistoryService.Current.Undo();
        Assert.Equal(new Vector3(2, 0, 0), KeyValue(1));
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
    }

    [Fact]
    public void APoseForgottenWithoutAReplay_IsSaid()
    {
        _panel.StartPoses.Add(Animate, Pose);
        Select(Animate);

        _panel.StartPoses.Clear();
        _handles.Refresh(true);

        Assert.Empty(_handles.Items);
        Assert.Contains("start of this action", _panel.Message);
    }

    [Fact]
    public void ABoundedTrack_IsShownButCannotBeDragged()
    {
        Animate.FindTrack(VisualEffectProperty.Position).Max = 1f;
        _panel.StartPoses.Add(Animate, Pose);
        Select(Animate);

        Assert.All(_handles.Items, item => Assert.False(item.Handle.CanMove));
        Assert.Equal(new Vector3(6, 0, 0), Positions.Last());
        Assert.Contains("Inspector", _panel.Message);
    }

    [Fact]
    public void AKeyAtThePlayhead_IsInsertedOnThePath()
    {
        _panel.StartPoses.Add(Animate, Pose);
        Select(Animate);
        _panel.SetPreviewSecondsForTests(0.5);

        Assert.Null(_handles.AddKeyAtPlayhead());

        Assert.Equal(new Vector3(1, 0, 0), KeyValue(1));
        Assert.Equal(new CutsceneMovementKey(Animate, CutsceneMovementKeyKind.Position, 1), _panel.SelectedKey);
    }

    [Fact]
    public void StartAtTheEntity_MovesTheWholePathAsOneEntry()
    {
        _panel.StartPoses.Add(Follow, Pose);

        Assert.Null(_panel.StartAtEntity(Follow));

        Assert.Equal(new Vector3?[] { new Vector3(5, 0, 0), new Vector3(7, 0, 1) }, Follow.Points.Select(point => point.Position));
        EditorHistoryService.Current.Undo();
        Assert.Equal(Vector3.Zero, Follow.Points[0].Position);
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
    }

    [Fact]
    public void AClickOnAnEntity_ChoosesItsMovement_OrSaysThereIsNone()
    {
        IReadOnlyList<string> under = ["arm", "hero"];
        _handles.PickEntity = (in Ray _) => under;
        _handles.Refresh(true);
        var ray = new Ray(Vector3.Zero, Vector3.Forward);
        _panel.SetPreviewSecondsForTests(1.5);

        ((IViewportHandleSource)_handles).PickedBeside(in ray);

        Assert.Same(Follow, _panel.SelectedAction);

        under = ["rock"];
        ((IViewportHandleSource)_handles).PickedBeside(in ray);

        Assert.Same(Follow, _panel.SelectedAction);
        Assert.Contains("'rock'", _panel.Message);
    }

    [Theory]
    [InlineData(TransformOffsetAxes.Entity)]
    [InlineData(TransformOffsetAxes.Parent)]
    public void AnOffset_GoesToTheWorldThroughTheParent_AndComesBack(TransformOffsetAxes axes)
    {
        Matrix parent = Matrix.CreateScale(2f) * Matrix.CreateRotationZ(0.7f) * Matrix.CreateTranslation(10, 0, 0);
        var frame = new AnimateTransformFrame(parent, Pose with { LocalOrientation = Turned }, axes);
        var offset = new Vector3(1, 2, 3);
        var delta = new Vector3(0.5f, -1, 0.25f);

        Vector3 local = new Vector3(5, 0, 0) + (axes == TransformOffsetAxes.Entity ? Vector3.Transform(offset, Turned) : offset);
        AssertNear(Vector3.Transform(local, parent), frame.ToWorld(offset));
        AssertNear(frame.ToWorld(offset) + delta, frame.ToWorld(offset + frame.ToOffsetDelta(delta)));
    }

    [Fact]
    public void ChoosingTheMovementOfAnEntity_KeepsTheReasonWhyNothingIsDrawn()
    {
        _panel.ShowMessage("No action moves 'wall'.");

        _panel.ChooseMovementOf(["hero"]);

        Assert.Same(Animate, _panel.SelectedAction);
        Assert.Contains("start of this action", _panel.Message);

        // A second click on the same entity chooses nothing new: the reason stays.
        _panel.ChooseMovementOf(["hero"]);
        Assert.Contains("start of this action", _panel.Message);
    }

    [Fact]
    public void AnEntityTheEngineRefuses_ShowsNoPath_AndSaysWhy()
    {
        var world = new World();
        var hero = new Entity { Name = "hero", RootComponent = new Root() };
        hero.AddComponent(new CharacterControllerComponent());
        world.AddRuntimeEntityImmediate(hero);
        Select(Animate);
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(10);
        director.ActionStarted += (in CutsceneActionNotification notification)
            => _panel.StartPoses.Record(Animate, notification.Action, world, director);

        director.Play(new CutsceneAsset { Name = "Walk", RootAction = Animate });
        director.Step();
        _handles.Refresh(true);

        Assert.Empty(_handles.Items);
        Assert.Contains("CharacterControllerComponent", _panel.Message);
    }

    [Fact]
    public void AStartPose_IsReadBeforeTheActionWrites_AndForgottenOnDemand()
    {
        var world = new World();
        var root = new Root { LocalPosition = new Vector3(1, 2, 3) };
        world.AddRuntimeEntityImmediate(new Entity { Name = "hero", RootComponent = root });
        var action = new AnimateTransformCutsceneActionData { EntityName = "hero" };
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0, new Vector3(4, 0, 0));
        action.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, track));
        var poses = new CutsceneStartPoses();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(10);
        director.ActionStarted += (in CutsceneActionNotification notification) => poses.Record(action, notification.Action, world, director);

        director.Play(new CutsceneAsset { Name = "Walk", RootAction = action });
        director.Step();

        Assert.Equal(new Vector3(5, 2, 3), root.LocalPosition);
        Assert.True(poses.TryGet(action, out CutsceneStartPose pose));
        Assert.Equal(new Vector3(1, 2, 3), pose.LocalPosition);
        Assert.Equal(new Vector3(1, 2, 3), pose.WorldPosition);

        int version = poses.Version;
        poses.Clear();
        Assert.False(poses.TryGet(action, out _));
        Assert.NotEqual(version, poses.Version);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");

    private sealed class Root : SceneComponent
    {
        public override EntityComponent Clone() => new Root();
    }
}
