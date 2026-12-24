using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting.Coroutines;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The PlayCameraTrack and StartCameraTrack cutscene actions (ADR-0266) without a graphics device: JSON, validation, editor
/// services and the failures of a play. Their run over a real film and track is in CameraTrackCutsceneActionGpuTests.
/// </summary>
public sealed class CameraTrackCutsceneActionTests
{
    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void SaveLoad_RoundTripsTheAction(string type)
    {
        var asset = new CutsceneAsset
        {
            RootAction = new SequenceCutsceneActionData
            {
                Actions = { CutsceneActionCatalog.Create(type) },
            },
        };
        SetEntity(asset.RootAction.Actions()[0], "Camera");
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        var root = Assert.IsType<SequenceCutsceneActionData>(loaded.RootAction);
        Assert.Equal(type, root.Actions[0].Type);
        Assert.IsNotType<UnknownCutsceneActionData>(root.Actions[0]);
        var saved = (JObject)node["root_action"]!["actions"]![0]!;
        Assert.Equal(type, saved["type"]!.ToString());
        Assert.Equal("Camera", saved["entity"]!.ToString());
        Assert.Equal(CutsceneAsset.CurrentVersion, loaded.Version);
        Assert.True(loaded.Validate().IsValid);
    }

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void Validate_OfAMissingEntity_IsRefused(string type)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse($"{{\"type\":\"{type}\"}}")));

        Assert.Equal($"{type}.entity is required.", error.Message);
    }

    [Theory]
    [InlineData("PlayCameraTrack", "\"entity\":3")]
    [InlineData("PlayCameraTrack", "\"entity\":\"\"")]
    [InlineData("StartCameraTrack", "\"entity\":\"  \"")]
    [InlineData("StartCameraTrack", "\"entity\":[]")]
    public void Validate_OfAMalformedEntity_NamesTheField(string type, string field)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse($"{{\"type\":\"{type}\",{field}}}")));

        Assert.StartsWith($"{type}.entity must be a non-empty string", error.Message);
    }

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void TheReadOnlyBuilder_ShowsTheAction(string type)
    {
        var action = CutsceneActionCatalog.Create(type);
        SetEntity(action, "Camera");
        var asset = new CutsceneAsset { Name = "Track", RootAction = action };

        var document = CutsceneReadOnlyDocumentBuilder.Build(asset);

        Assert.Equal(type, document.RootAction.Type);
        Assert.Equal("Camera", document.RootAction.Properties.Single(property => property.Name == "entity").Value);
    }

    [Fact]
    public void TheCatalog_ListsTheActionsUnderCamera_AndTheSummaryNamesTheEntity()
    {
        Assert.Equal(
            ["Camera / PlayCameraTrack", "Camera / StartCameraTrack", "Camera / CameraShot", "Camera / CameraShake"],
            CutsceneActionCatalog.Kinds.Where(kind => kind.Category == CutsceneActionCatalog.CameraCategory).Select(kind => kind.DisplayName));
        Assert.Equal("PlayCameraTrack  Camera", CutsceneActionSummary.Describe(new PlayCameraTrackCutsceneActionData { EntityName = "Camera" }));
        Assert.Equal("StartCameraTrack  (none)", CutsceneActionSummary.Describe(new StartCameraTrackCutsceneActionData()));
    }

    [Fact]
    public void TheTimeline_PlacesPlayCameraTrackAsAMeasuredBarAndStartCameraTrackAsAMarker_OnTheEntityRow()
    {
        var play = new PlayCameraTrackCutsceneActionData { EntityName = "Camera" };
        var start = new StartCameraTrackCutsceneActionData { EntityName = "Camera" };
        var root = new SequenceCutsceneActionData { Actions = { start, play } };

        var layout = CutsceneTimelineProjection.Build(root);

        Assert.True(CutsceneTimelineProjection.UsesMeasuredDuration(play));
        Assert.False(CutsceneTimelineProjection.UsesMeasuredDuration(start));
        Assert.All(layout.Items.Where(item => item.Action == play || item.Action == start), item =>
        {
            Assert.Equal(CutsceneTimelineRowKind.Entity, layout.Rows[item.RowIndex].Kind);
            Assert.Equal("Camera", layout.Rows[item.RowIndex].EntityName);
        });
        Assert.Contains(layout.Items, item => item.Action == start && item.Shape == CutsceneTimelineItemShape.Marker);
        Assert.Contains(layout.Items, item => item.Action == play && item.Shape == CutsceneTimelineItemShape.Bar);
    }

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void AnUnknownEntity_FailsThePlayNamingIt(string type)
    {
        var world = new World();

        PlayAndStep(world, Action(type, "Ghost"));

        var snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal($"{type}: entity 'Ghost' was not found in the world.", snapshot.ActiveActionStopReason);
    }

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void AnEntityWithoutACameraTrack_FailsThePlayNamingIt(string type)
    {
        var world = new World();
        world.Entities.Add(new Entity { Name = "Plain", RootComponent = new PerspectiveCameraComponent() });

        PlayAndStep(world, Action(type, "Plain"));

        var snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal($"{type}: entity 'Plain' has no CameraTrackComponent.", snapshot.ActiveActionStopReason);
    }

    [Theory]
    [InlineData("PlayCameraTrack")]
    [InlineData("StartCameraTrack")]
    public void AnUninitializedCameraTrack_FailsThePlayNamingTheEntity(string type)
    {
        var world = new World();
        var entity = new Entity { Name = "Camera", RootComponent = new PerspectiveCameraComponent() };
        entity.AddComponent(new CameraTrackComponent { Track = "unit-track" });
        world.Entities.Add(entity);

        PlayAndStep(world, Action(type, "Camera"));

        var snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal(
            $"{type}: the camera track of entity 'Camera' is not loaded (the component was not initialized in a world).",
            snapshot.ActiveActionStopReason);
    }

    private static CutsceneActionData Action(string type, string entity)
    {
        var action = CutsceneActionCatalog.Create(type);
        SetEntity(action, entity);
        return action;
    }

    private static void SetEntity(CutsceneActionData action, string entity)
    {
        switch (action)
        {
            case PlayCameraTrackCutsceneActionData play:
                play.EntityName = entity;
                break;
            case StartCameraTrackCutsceneActionData start:
                start.EntityName = entity;
                break;
            default:
                throw new ArgumentException(action.Type);
        }
    }

    private static void PlayAndStep(World world, CutsceneActionData action)
    {
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "Track", RootAction = action });
        world.CoroutineManager.Update(new CoroutineUpdateContext(0.1f, 0.1f, 1f, 1));
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var node = new JObject { ["version"] = 2, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.Validate().Messages;
    }
}

internal static class SequenceActionsExtension
{
    public static List<CutsceneActionData> Actions(this CutsceneActionData sequence) => ((SequenceCutsceneActionData)sequence).Actions;
}
