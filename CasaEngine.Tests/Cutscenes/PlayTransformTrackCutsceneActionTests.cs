using System.Globalization;
using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Tests.Scene;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The PlayTransformTrack action (ADR-0478) over real tracks and a real world, without a graphics device. Runs in
/// <see cref="ProjectEnvironmentCollection"/>: the asset catalogue and the log seam are global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PlayTransformTrackCutsceneActionTests
{
    private const string Line = "\"position\":{\"keys\":[[0,0,0,0],[1,10,0,0]]}";
    private const float Tick = 0.125f;

    // ---- JSON and validator ----

    [Fact]
    public void SaveLoad_RoundTripsEveryField()
    {
        var node = Save(new PlayTransformTrackCutsceneActionData { EntityName = "$hero", TrackName = "line", RelativeToName = "$stage", Wait = PlayClipWait.None });
        var loaded = Assert.IsType<PlayTransformTrackCutsceneActionData>(Load(node));

        Assert.Equal("PlayTransformTrack", node["type"]!.ToString());
        Assert.Equal("$hero", loaded.EntityName);
        Assert.Equal("line", loaded.TrackName);
        Assert.Equal("$stage", loaded.RelativeToName);
        Assert.Equal(PlayClipWait.None, loaded.Wait);
        Assert.Empty(loaded.FormatErrors);
        Assert.Equal("$hero", CutsceneRoles.GetEntityReference(loaded));
        Assert.Equal("$stage", CutsceneRoles.GetRelativeToReference(loaded));
    }

    [Fact]
    public void TheOptionalFields_HaveDefaults_AndRelativeToIsWrittenOnlyWhenGiven()
    {
        var loaded = Assert.IsType<PlayTransformTrackCutsceneActionData>(
            Load(JObject.Parse("{\"type\":\"PlayTransformTrack\",\"entity\":\"A\",\"track\":\"line\"}")));

        Assert.Null(loaded.RelativeToName);
        Assert.Equal(PlayClipWait.End, loaded.Wait);
        Assert.Null(Save(loaded)["relative_to"]);
        Assert.Empty(new CutsceneAsset { RootAction = loaded }.Validate().Messages);
    }

    [Theory]
    [InlineData("\"track\":\"t\"", "PlayTransformTrack.entity is required.")]
    [InlineData("\"entity\":\"a\"", "PlayTransformTrack.track is required.")]
    [InlineData("\"entity\":\"a\",\"track\":\"t\",\"wait\":\"forever\"", "wait must be \"end\" or \"none\"")]
    [InlineData("\"entity\":\"a\",\"track\":\"t\",\"relative_to\":3", "relative_to must be")]
    [InlineData("\"entity\":\"a\",\"track\":\"t\",\"relative_to\":\"a\"", "relative_to must be another entity than entity")]
    [InlineData("\"entity\":\"a\",\"track\":\"t\",\"relative_to\":\"$ghost\"", "PlayTransformTrack.relative_to '$ghost' is not a declared role")]
    public void AnInvalidField_IsRefused(string fields, string expected)
    {
        var action = Load(JObject.Parse($"{{\"type\":\"PlayTransformTrack\",{fields}}}"));
        var error = Assert.Single(new CutsceneAsset { RootAction = action }.Validate().Messages);

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    // ---- Pose ----

    [Fact]
    public void TheFirstPoseIsWrittenAtTheStart_ThenThePoseOfTheTimeOfThePlay_ThenTheLastKeyExactly()
    {
        using var rig = new Rig();
        var id = rig.AddTrack("line", Line);
        rig.Play(Track("line"));

        // At the end of the update the entity is at the time of the play, without the update of delay of a gesture.
        rig.Updates(1);
        Assert.Equal(1.25f, rig.Hero.LocalPosition.X);
        Assert.Equal(1, rig.HandleCount(id));
        rig.Updates(6);
        Assert.Equal(8.75f, rig.Hero.LocalPosition.X);
        Assert.Equal(CutsceneRuntimeState.Playing, rig.State);
        rig.Updates(1);
        Assert.Equal(10f, rig.Hero.LocalPosition.X);
        Assert.Equal(0, rig.HandleCount(id));
        rig.Updates(1);
        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
    }

    [Fact]
    public void OnlyTheChannelsOfTheTrackAreWritten()
    {
        using var rig = new Rig();
        rig.AddTrack("line", Line);
        var turned = Quaternion.CreateFromAxisAngle(Vector3.Up, 1f);
        rig.Hero.LocalOrientation = turned;
        rig.Hero.LocalScale = new Vector3(2f, 3f, 4f);

        rig.Play(Track("line"));
        rig.Updates(3);

        Assert.Equal(turned, rig.Hero.LocalOrientation);
        Assert.Equal(new Vector3(2f, 3f, 4f), rig.Hero.LocalScale);
    }

    [Fact]
    public void ATrackRelativeToATurnedEntity_IsInItsFrame_WithoutItsScale()
    {
        using var rig = new Rig();
        rig.AddTrack("ahead", "\"position\":{\"keys\":[[0,0,0,1]]},\"rotation\":{\"keys\":[[0,0,0,0,1]]},\"scale\":{\"keys\":[[0,2,2,2]]}");
        rig.Stage.LocalPosition = new Vector3(10f, 0f, 0f);
        rig.Stage.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        rig.Stage.LocalScale = new Vector3(5f, 5f, 5f);

        rig.Play(Track("ahead", relativeTo: "Stage"));
        rig.Updates(1);

        AssertNear(new Vector3(11f, 0f, 0f), rig.Hero.LocalPosition);
        Assert.Equal(1f, MathF.Abs(Quaternion.Dot(rig.Stage.LocalOrientation, rig.Hero.LocalOrientation)), 5);
        Assert.Equal(new Vector3(2f, 2f, 2f), rig.Hero.LocalScale);
    }

    [Fact]
    public void ARelativeTrack_FollowsItsReference_EvenWhenAnOlderTrackMovesIt()
    {
        using var rig = new Rig();
        rig.AddTrack("line", Line);
        rig.AddTrack("above", "\"position\":{\"keys\":[[0,0,5,0],[1,0,5,0]]}");

        rig.Play(Track("line", entity: "Stage", wait: PlayClipWait.None), Track("above", relativeTo: "Stage"));
        rig.Updates(4);

        Assert.Equal(5f, rig.Stage.LocalPosition.X);
        AssertNear(new Vector3(5f, 5f, 0f), rig.Hero.LocalPosition);
    }

    [Fact]
    public void AShiftOfTheWorld_MovesTheRestOfALocalTrack_AndARelativeTrackFollowsItsReference()
    {
        using var rig = new Rig();
        rig.AddTrack("line", Line);
        rig.AddTrack("above", "\"position\":{\"keys\":[[0,0,5,0],[1,0,5,0]]}");
        var guest = rig.AddEntity("Guest");
        rig.Play(Track("line", wait: PlayClipWait.None), Track("above", entity: "Guest", relativeTo: "Stage"));
        rig.Updates(2);

        rig.World.ShiftEntities([rig.Hero.Owner, rig.Stage.Owner, guest.Owner], new Vector3(100f, 0f, 0f));
        Assert.Equal(102.5f, rig.Hero.LocalPosition.X);
        rig.Updates(2);

        Assert.Equal(105f, rig.Hero.LocalPosition.X);
        AssertNear(new Vector3(100f, 5f, 0f), guest.LocalPosition);
    }

    // ---- End ----

    [Fact]
    public void WaitNone_GoesOnInTheSameUpdate_AndTheTrackStopsWithThePlay()
    {
        using var rig = new Rig();
        var id = rig.AddTrack("line", Line);
        rig.Play(Track("line", wait: PlayClipWait.None), new WaitCutsceneActionData { Seconds = 0.5f });

        rig.Updates(3);
        Assert.Equal(3.75f, rig.Hero.LocalPosition.X);
        rig.UntilTheEnd();

        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
        var last = rig.Hero.LocalPosition;
        Assert.InRange(last.X, 5f, 6.25f);
        Assert.Equal(0, rig.HandleCount(id));
        rig.Updates(3);
        Assert.Equal(last, rig.Hero.LocalPosition);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStoppedOrReplacedPlay_LeavesThePose_AndGivesTheAssetBack(bool replaced)
    {
        using var rig = new Rig();
        var id = rig.AddTrack("line", Line);
        rig.Play(Track("line"));
        rig.Updates(4);

        if (replaced)
        {
            rig.Play(new WaitCutsceneActionData { Seconds = 5f });
        }
        else
        {
            rig.World.CutsceneDirector.Stop();
        }

        rig.Updates(3);

        Assert.Equal(5f, rig.Hero.LocalPosition.X);
        Assert.Equal(0, rig.HandleCount(id));
    }

    [Fact]
    public void ASecondTrackOnTheEntity_ReplacesTheFirst_WhoseActionEndsWithoutError()
    {
        using var rig = new Rig();
        var id = rig.AddTrack("line", Line);
        rig.AddTrack("up", "\"position\":{\"keys\":[[0,0,0,0],[1,0,8,0]]}");
        var second = new SequenceCutsceneActionData();
        second.Actions.Add(new WaitCutsceneActionData { Seconds = 0.25f });
        second.Actions.Add(Track("up"));
        rig.Play(Parallel(Track("line"), second));

        rig.Updates(4);
        Assert.Equal(0f, rig.Hero.LocalPosition.X);
        Assert.Equal(0, rig.HandleCount(id));
        rig.UntilTheEnd();

        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
        Assert.Equal(new Vector3(0f, 8f, 0f), rig.Hero.LocalPosition);
    }

    [Theory]
    [InlineData("Hero")]
    [InlineData("Stage")]
    public void AnEntityOrAReferenceThatLeavesTheWorld_FailsAWaitingPlay(string leaving)
    {
        using var rig = new Rig();
        var id = rig.AddTrack("line", Line);
        rig.Play(Track("line", relativeTo: "Stage"));
        rig.Updates(3);

        rig.World.Entities.Remove(leaving == "Hero" ? rig.Hero.Owner : rig.Stage.Owner);
        rig.Updates(2);

        rig.AssertFailed("PlayTransformTrack", $"'{leaving}' left the world", "'line'");
        Assert.Equal(0, rig.HandleCount(id));
    }

    [Fact]
    public void AnEntityThatLeavesTheWorld_StopsATrackNobodyWaitsFor_AndThePlayGoesOn()
    {
        using var rig = new Rig();
        var id = rig.AddTrack("line", Line);
        rig.Play(Track("line", wait: PlayClipWait.None), new WaitCutsceneActionData { Seconds = 1f });
        rig.Updates(3);

        rig.World.Entities.Remove(rig.Hero.Owner);
        rig.Updates(3);

        Assert.Equal(CutsceneRuntimeState.Playing, rig.State);
        Assert.Equal(3.75f, rig.Hero.LocalPosition.X);
        Assert.Equal(0, rig.HandleCount(id));
    }

    [Fact]
    public void TwoRolesBoundToTheSameEntity_AreRefused()
    {
        using var rig = new Rig();
        rig.AddTrack("line", Line);
        var asset = new CutsceneAsset { Name = "Roles", RootAction = Track("line", entity: "$a", relativeTo: "$b") };
        asset.Roles.AddRange(["a", "b"]);

        rig.World.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["a"] = rig.Hero.Owner, ["b"] = rig.Hero.Owner });
        rig.Updates(1);

        rig.AssertFailed("cannot be relative to itself");
    }

    [Theory]
    [InlineData("Ghost", "line", null, "entity 'Ghost' was not found in the world")]
    [InlineData("Hero", "line", "Ghost", "'Ghost' (relative_to) was not found in the world")]
    [InlineData("Hero", "nothing", null, "track 'nothing' cannot be played: it is not in the asset catalog")]
    [InlineData("Hero", "film", null, "is a 'mdecvideo' asset, not a transform track")]
    [InlineData("Hero", "broken", null, "cannot be loaded")]
    [InlineData("Walker", "line", null, "CharacterControllerComponent")]
    public void AnActionThatCannotStart_FailsThePlay_AndMovesNothing(string entity, string track, string relativeTo, string expected)
    {
        using var rig = new Rig();
        rig.AddTrack("line", Line);
        rig.AddTrack("broken", "\"position\":{}");
        AssetCatalog.AddInternal(new AssetInfo { Name = "film", FileName = "film.mdecvideo", AssetType = "mdecvideo" });
        rig.AddEntity("Walker").Owner.AddComponent(new CharacterControllerComponent());
        rig.Hero.LocalPosition = new Vector3(7f, 7f, 7f);

        rig.Play(Track(track, entity: entity, relativeTo: relativeTo));
        rig.Updates(1);

        rig.AssertFailed("PlayTransformTrack", expected);
        Assert.Equal(new Vector3(7f, 7f, 7f), rig.Hero.LocalPosition);
    }

    // ---- Rates ----

    [Fact]
    public void ALongTrack_GivesTheSamePosesAt30And60And144UpdatesPerSecond_AndTheSameEnd()
    {
        var reference = PlayLongTrack(30, out var end);
        foreach (var rate in new[] { 60, 144 })
        {
            var poses = PlayLongTrack(rate, out var otherEnd);
            Assert.Equal(end, otherEnd);
            Assert.Equal(reference.Count, poses.Count);
            for (var index = 0; index < poses.Count; index++)
            {
                AssertNear(reference[index].Position, poses[index].Position, $"{rate} updates per second, pose {index}");
                AssertNear(reference[index].Scale, poses[index].Scale, $"{rate} updates per second, scale {index}");
                Assert.Equal(1f, MathF.Abs(Quaternion.Dot(reference[index].Rotation, poses[index].Rotation)), 5);
            }
        }
    }

    // The pose every half second, a number of whole updates at the three rates, and the pose at the end of the play.
    private static List<(Vector3 Position, Quaternion Rotation, Vector3 Scale)> PlayLongTrack(int rate, out (Vector3, Quaternion, Vector3) end)
    {
        using var rig = new Rig();
        rig.AddJson("long", TransformTrackAssetTests.LongTrack(3000));
        rig.Play(Track("long", relativeTo: "Stage"));
        var poses = new List<(Vector3, Quaternion, Vector3)>();
        for (var update = 1; update <= 29 * rate; update++)
        {
            rig.Update(1f / rate);
            if (update % (rate / 2) == 0)
            {
                poses.Add((rig.Hero.LocalPosition, rig.Hero.LocalOrientation, rig.Hero.LocalScale));
            }
        }

        rig.UntilTheEnd(1f / rate);
        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
        end = (rig.Hero.LocalPosition, rig.Hero.LocalOrientation, rig.Hero.LocalScale);
        return poses;
    }

    [Fact]
    public void ALongTrackInProgress_AllocatesNothing()
    {
        using var rig = new Rig();
        rig.AddJson("long", TransformTrackAssetTests.LongTrack(5000));
        rig.Play(Track("long", relativeTo: "Stage"));
        for (var update = 0; update < 60; update++)
        {
            rig.Update(1f / 60f);
        }

        var before = AllocationWindow.Start();
        for (var update = 0; update < 1000; update++)
        {
            rig.Update(1f / 60f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(CutsceneRuntimeState.Playing, rig.State);
    }

    // ---- Clock advanced by the game ----

    [Fact]
    public void OnAGameDrivenClock_StepKShowsThePoseOfStepK_AndTheActionEndsLikeAGesture()
    {
        using var rig = new Rig();
        rig.AddTrack("line", Line);
        var director = rig.World.RuntimeSystems.CreateCutsceneDirector(10);
        var root = new SequenceCutsceneActionData();
        root.Actions.Add(Track("line"));
        director.Play(new CutsceneAsset { Name = "Steps", RootAction = root });

        for (var step = 0; step < 10; step++)
        {
            director.Step();
            Assert.Equal((float)step, rig.Hero.LocalPosition.X, 4);
        }

        director.Step();
        Assert.Equal(10f, rig.Hero.LocalPosition.X);
        Assert.False(director.IsPlaying);
    }

    [Fact]
    public void AStepKey_IsDrawnAsACut()
    {
        using var rig = new Rig();
        rig.AddTrack("jump", "\"position\":{\"keys\":[[0,0,0,0],[0.2,2,0,0,\"step\"],[0.3,50,0,0],[1,57,0,0]]}");
        var director = rig.World.RuntimeSystems.CreateCutsceneDirector(10);
        var clock = new RenderInterpolationClock(0.1d);
        director.RenderInterpolationClock = clock;
        var root = new SequenceCutsceneActionData();
        root.Actions.Add(Track("jump"));
        director.Play(new CutsceneAsset { Name = "Jump", RootAction = root });

        var drawn = new List<float>();
        for (var step = 0; step < 6; step++)
        {
            director.Step();
            clock.Commit();
            clock.Advance(0.05d);
            clock.OpenRenderScope();
            drawn.Add(rig.Hero.Position.X);
            clock.CloseRenderScope();
            clock.Advance(0.05d);
        }

        // Steps 0 to 5 are at 0, 1, 2, 50, 51, 52: half way between the last two steps, except across the jump.
        float[] expected = [0f, 0.5f, 1.5f, 50f, 50.5f, 51.5f];
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.True(MathF.Abs(expected[index] - drawn[index]) < 1e-3f, $"step {index}: drawn {drawn[index]}, expected {expected[index]}");
        }
    }

    // ---- Editor ----

    [Fact]
    public void TheEditor_DescribesTheAction_AndFindsTheRoleOfTheReference()
    {
        var action = Track("line", entity: "$hero", relativeTo: "$stage");
        Assert.Equal("PlayTransformTrack  $hero: line  relative to $stage", CutsceneActionSummary.Describe(action));

        var asset = new CutsceneAsset { RootAction = action };
        asset.Roles.Add("hero");
        asset.Roles.Add("stage");
        Assert.Same(action, Assert.Single(CutsceneRoleEditing.FindUsers(asset, "stage")));
        Assert.Equal((action, "relative_to"), Assert.Single(CutsceneRoleEditing.FindReferences(asset, "stage")));
    }

    [Fact]
    public void TheTimeline_ShowsABarAsLongAsTheTrack()
    {
        using var rig = new Rig();
        var path = Path.Combine(Path.GetTempPath(), "casa-timeline-" + Guid.NewGuid().ToString("N") + ".transformtrack");
        try
        {
            File.WriteAllText(path, "{\"version\":1,\"position\":{\"keys\":[[0,0,0,0],[2.5,1,0,0]]}}");
            AssetCatalog.AddInternal(new AssetInfo { Name = "file", FileName = path, AssetType = "transformtrack" });
            var action = Track("file");
            var root = new SequenceCutsceneActionData();
            root.Actions.Add(action);

            var layout = CutsceneTimelineProjection.Build(root, null, (entity, clip) => CutsceneClipDurations.Find(rig.World, entity, clip));

            var item = Assert.Single(layout.Items, candidate => ReferenceEquals(candidate.Action, action));
            Assert.Equal(CutsceneTimelineItemShape.Bar, item.Shape);
            Assert.Equal(2.5d, item.DurationSeconds);
            Assert.Equal("file", item.Label);
            Assert.Null(CutsceneClipDurations.Find(rig.World, "Hero", CutsceneClipDurations.ToTransformTrackKey("nothing")));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static PlayTransformTrackCutsceneActionData Track(string name, string entity = "Hero", string relativeTo = null, PlayClipWait wait = PlayClipWait.End)
        => new() { EntityName = entity, TrackName = name, RelativeToName = relativeTo, Wait = wait };

    private static ParallelCutsceneActionData Parallel(params CutsceneActionData[] actions)
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.AddRange(actions);
        return parallel;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, string context = "")
        => Assert.True((expected - actual).Length() < 2e-3f, string.Create(CultureInfo.InvariantCulture, $"{context}: expected {expected}, got {actual}"));

    private static JObject Save(CutsceneActionData action)
    {
        var node = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { RootAction = action }, node);
        return (JObject)node["root_action"]!;
    }

    private static CutsceneActionData Load(JObject action)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, new JObject { ["version"] = 1, ["root_action"] = action });
        return asset.RootAction;
    }

    private sealed class Rig : IDisposable, IAssetLoader
    {
        private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0]));
        private readonly Dictionary<string, string> _json = new();
        private long _update;

        public Rig()
        {
            _rig.Harness.Manager.RegisterAssetLoader(typeof(TransformTrackAsset), this);
            Stage = AddEntity("Stage");
            Hero = AddEntity("Hero");
        }

        public World World => _rig.World;

        public SceneComponent Hero { get; }

        public SceneComponent Stage { get; }

        public CutsceneRuntimeState State => World.CutsceneDirector.GetDebugSnapshot().State;

        public SceneComponent AddEntity(string name)
        {
            var entity = new Entity { Name = name, RootComponent = new TransformComponent() };
            World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
            return entity.RootComponent!;
        }

        public Guid AddTrack(string name, string channels) => AddJson(name, "{\"version\":1," + channels + "}");

        public Guid AddJson(string name, string json)
        {
            var info = new AssetInfo { Name = name, FileName = name + ".transformtrack", AssetType = "transformtrack" };
            AssetCatalog.AddInternal(info);
            _json[info.FileName] = json;
            return info.Id;
        }

        public int HandleCount(Guid id) => _rig.HandleCount(id);

        public void Play(params CutsceneActionData[] actions)
        {
            var root = new SequenceCutsceneActionData();
            root.Actions.AddRange(actions);
            World.CutsceneDirector.Play(new CutsceneAsset { Name = "Tracks", RootAction = root });
        }

        /// <summary>The part of an update of the world that runs the cutscenes: the coroutines, then the play clock.</summary>
        public void Update(float elapsed) => World.RuntimeSystems.Update(FrameTime.FromElapsedTime(elapsed, ++_update));

        public void Updates(int count)
        {
            for (var index = 0; index < count; index++)
            {
                Update(Tick);
            }
        }

        public void UntilTheEnd(float elapsed = Tick)
        {
            for (var index = 0; index < 1000 && World.CutsceneDirector.IsPlaying; index++)
            {
                Update(elapsed);
            }
        }

        public void AssertFailed(params string[] parts)
        {
            var snapshot = World.CutsceneDirector.GetDebugSnapshot();
            Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
            Assert.All(parts, part => Assert.Contains(part, snapshot.ActiveActionStopReason, StringComparison.Ordinal));
        }

        public bool IsFileSupported(string fileName) => true;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
            => TransformTrackAsset.Parse(_json[Path.GetFileName(fileName)], fileName);

        public void Dispose() => _rig.Dispose();
    }
}
