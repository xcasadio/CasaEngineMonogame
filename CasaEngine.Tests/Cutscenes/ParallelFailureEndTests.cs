using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Effects;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The end of a play whose <c>Parallel</c> has a branch that fails while an earlier branch still runs. The <c>Parallel</c> waits
/// for its branches in order, so the play ends, and raises Ended, only when the action of the earlier branch ends. The clock of
/// a failed play no longer moves and a failed play takes no signal: an action that waits for either must end by itself.
/// Runs at 10 updates a second, on the world's director and on a director the game advances; the later branch fails 0.2 s after
/// the start. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ParallelFailureEndTests
{
    private const int Rate = 10;
    private const float StepSeconds = 1f / Rate;

    /// <summary>Much longer than any test runs: an action of this length ends only because its play failed.</summary>
    private const float Long = 60f;

    [Theory]
    [InlineData("FaceEntity", false)]
    [InlineData("FaceEntity", true)]
    [InlineData("MoveRelative", false)]
    [InlineData("MoveRelative", true)]
    [InlineData("MoveBy", false)]
    [InlineData("MoveBy", true)]
    [InlineData("RestoreTransform", false)]
    [InlineData("RestoreTransform", true)]
    [InlineData("FadeEntity", false)]
    [InlineData("FadeEntity", true)]
    [InlineData("FollowPath", false)]
    [InlineData("FollowPath", true)]
    [InlineData("AnimateTransform", false)]
    [InlineData("AnimateTransform", true)]
    [InlineData("TintGroup", false)]
    [InlineData("TintGroup", true)]
    [InlineData("WaitSignal", false)]
    [InlineData("WaitSignal", true)]
    [InlineData("PlayCameraTrack", true)]
    public void AnActionThatFollowsThePlay_EndsWithTheFailure_AndLeavesWhatItMovedWhereItWas(string action, bool isGameDriven)
    {
        using var scene = new Scene(isGameDriven);
        scene.PlayBesideAFailure(LongAction(action));
        scene.UpdateUntilTheFailure();
        var reached = scene.Pose();

        scene.Update(3);

        Assert.Equal(CutsceneRuntimeState.Failed, Assert.Single(scene.Ended));
        Assert.Empty(scene.Director.GetDebugSnapshot().ActiveCoroutines);
        Assert.False(scene.Director.IsWaitingForSignal("go"));
        Assert.False(CameraTrackTestRig.Track(scene.CameraEntity).IsPlaying);
        Assert.Equal(reached, scene.Pose());

        // Nothing of the failed play moves anything later, and Ended stays raised once.
        scene.Update(10);
        Assert.Single(scene.Ended);
        Assert.Equal(reached, scene.Pose());
    }

    [Theory]
    [InlineData("Wait", false)]
    [InlineData("Wait", true)]
    [InlineData("WaitSignalWithDelay", false)]
    [InlineData("WaitSignalWithDelay", true)]
    [InlineData("DampedCameraShot", false)]
    [InlineData("DampedCameraShot", true)]
    [InlineData("CameraShake", false)]
    [InlineData("CameraShake", true)]
    [InlineData("PlayClip", false)]
    [InlineData("PlayClip", true)]
    [InlineData("PlayCameraTrack", false)]
    public void AnActionWithATimeOfItsOwn_EndsByItself_ThenThePlayEnds(string action, bool isGameDriven)
    {
        using var scene = new Scene(isGameDriven);
        scene.PlayBesideAFailure(OneSecondAction(action));
        scene.UpdateUntilTheFailure();

        scene.Update(30);

        Assert.Equal(CutsceneRuntimeState.Failed, Assert.Single(scene.Ended));
        Assert.Empty(scene.Director.GetDebugSnapshot().ActiveCoroutines);
    }

    [Fact]
    public void AMoveTo_EndsByItself_ThenThePlayEnds()
    {
        // A world of its own: the one of the rig runs under the policy of the editor, which moves no character.
        var world = new World();
        var hero = new Entity { Name = "Hero", RootComponent = new TestSceneComponent() };
        hero.AddComponent(new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings { MaxHorizontalSpeed = 2f, Acceleration = 100f, Deceleration = 100f, Gravity = 0f },
        });
        world.AddEntity(hero);
        world.Update(FrameTime.FromElapsedTime(0f));
        var ended = new List<CutsceneRuntimeState>();
        world.CutsceneDirector.Ended += (_, args) => ended.Add(args.State);
        world.CutsceneDirector.Play(BesideAFailure(new MoveToCutsceneActionData { EntityName = "Hero", Destination = new Vector3(1f, 0f, 0f), StoppingDistance = 0.1f }, 2f * StepSeconds));

        for (var step = 1; step <= 4; step++)
        {
            world.Update(FrameTime.FromElapsedTime(StepSeconds, step));
        }

        Assert.Equal(CutsceneRuntimeState.Failed, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Contains("Nobody", world.CutsceneDirector.GetDebugSnapshot().ActiveActionStopReason);
        Assert.Empty(ended);

        for (var step = 5; step <= 30; step++)
        {
            world.Update(FrameTime.FromElapsedTime(StepSeconds, step));
        }

        Assert.Equal(CutsceneRuntimeState.Failed, Assert.Single(ended));
        Assert.True(Vector3.Distance(hero.RootComponent!.Position, new Vector3(1f, 0f, 0f)) <= 0.1f);
    }

    [Fact]
    public void AnEffect_IsStillAdvancedByAFailedPlay_ThenThePlayEnds()
    {
        var tracked = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectMeshElement element = tracked.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
        Guid effectId = tracked.Fixture.Add(tracked.Effect(steps: 10, element), "short");
        var ended = new List<CutsceneRuntimeState>();
        tracked.Director.Ended += (_, args) => ended.Add(args.State);
        tracked.Director.Play(BesideAFailure(new PlayEffectCutsceneActionData { EffectAssetId = effectId, Wait = true }, 2f / tracked.Director.StepsPerSecond));

        for (var step = 0; step < 5; step++)
        {
            tracked.Frame();
        }

        Assert.Equal(CutsceneRuntimeState.Failed, tracked.Director.GetDebugSnapshot().State);
        Assert.Contains("Nobody", tracked.Director.GetDebugSnapshot().ActiveActionStopReason);
        Assert.Empty(ended);

        for (var step = 0; step < 15; step++)
        {
            tracked.Frame();
        }

        Assert.Equal(CutsceneRuntimeState.Failed, Assert.Single(ended));
    }

    [Fact]
    public void AFollowPath_GivesACharacterControllerItsModeBack_WhenAnotherBranchFails()
    {
        using var scene = new Scene(isGameDriven: false);
        var controller = new CharacterControllerComponent { Settings = new CharacterControllerSettings { Gravity = 0f } };
        var walker = new Entity { Name = "Walker", RootComponent = new TestSceneComponent() };
        walker.AddComponent(controller);
        scene.World.AddEntity(walker);
        scene.World.Update(FrameTime.FromElapsedTime(0f));
        controller.SetControlMode(CharacterControlMode.Script);
        scene.PlayBesideAFailure(LongPath("Walker"));
        scene.UpdateUntilTheFailure();
        Assert.Equal(CharacterControlMode.Disabled, controller.ControlMode);

        scene.Update(3);

        Assert.Single(scene.Ended);
        Assert.Equal(CharacterControlMode.Script, controller.ControlMode);
    }

    private static CutsceneActionData LongAction(string action) => action switch
    {
        "FaceEntity" => new FaceEntityCutsceneActionData { EntityName = "Actor", TowardName = "Other", Seconds = Long },
        "MoveRelative" => new MoveRelativeCutsceneActionData { EntityName = "Actor", TowardName = "Other", StopDistance = 1f, Seconds = Long },
        "MoveBy" => new MoveByCutsceneActionData { EntityName = "Actor", Offset = new Vector3(100f, 0f, 0f), TurnDegrees = 90f, Seconds = Long },
        "RestoreTransform" => new RestoreTransformCutsceneActionData { EntityName = "$actor", Seconds = Long },
        "FadeEntity" => new FadeEntityCutsceneActionData { EntityName = "Actor", Opacity = 0f, Seconds = Long },
        "FollowPath" => LongPath("Actor"),
        "AnimateTransform" => LongAnimation(),
        "TintGroup" => new TintGroupCutsceneActionData { Group = "scenery", Color = Vector3.Zero, Amount = 1f, Seconds = Long },
        "WaitSignal" => new WaitSignalCutsceneActionData { Name = "go" },
        "PlayCameraTrack" => new PlayCameraTrackCutsceneActionData { EntityName = "Camera" },
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };

    private static CutsceneActionData OneSecondAction(string action)
    {
        switch (action)
        {
            case "Wait":
                return new WaitCutsceneActionData { Seconds = 1f };
            case "WaitSignalWithDelay":
                return new WaitSignalCutsceneActionData { Name = "go", TimeoutSeconds = 1f };
            case "CameraShake":
                return new CameraShakeCutsceneActionData { EntityName = "Camera", Seconds = 1f, PositionAmplitude = Vector3.UnitX, Frequency = 5f, Wait = true };
            case "PlayClip":
                return new PlayClipCutsceneActionData { EntityName = "Dancer", Clip = "Swing" };
            case "PlayCameraTrack":
                return new PlayCameraTrackCutsceneActionData { EntityName = "Camera" };
            case "DampedCameraShot":
                var eye = new CameraShotPointData { Position = new Vector3(8f, 0f, 0f) };
                eye.Transition.Curve = CameraShotCurve.Damp;
                eye.Transition.HalfLifeSeconds = StepSeconds;
                return new CameraShotCutsceneActionData
                {
                    EntityName = "Camera",
                    Eye = eye,
                    Focus = new CameraShotPointData { Position = new Vector3(0f, 0f, -10f) },
                    Wait = true,
                };
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }
    }

    private static FollowPathCutsceneActionData LongPath(string entity)
    {
        var path = new FollowPathCutsceneActionData { EntityName = entity };
        path.Points.Add(new FollowPathPoint { Time = 0f, Position = Vector3.Zero });
        path.Points.Add(new FollowPathPoint { Time = Long, Position = new Vector3(100f, 0f, 0f) });
        return path;
    }

    private static AnimateTransformCutsceneActionData LongAnimation()
    {
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddKey(0d, Vector4.Zero);
        track.AddKey(Long, new Vector4(0f, 100f, 0f, 0f));
        var action = new AnimateTransformCutsceneActionData { EntityName = "Actor" };
        action.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, track));
        return action;
    }

    /// <summary>The action in the first branch, and a second branch that fails <paramref name="failureSeconds"/> after the start.</summary>
    private static CutsceneAsset BesideAFailure(CutsceneActionData action, float failureSeconds)
    {
        var failing = new SequenceCutsceneActionData();
        failing.Actions.Add(new WaitCutsceneActionData { Seconds = failureSeconds });
        failing.Actions.Add(new MoveByCutsceneActionData { EntityName = "Nobody", Offset = Vector3.UnitX });
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(action);
        parallel.Actions.Add(failing);
        return new CutsceneAsset { Name = "BesideAFailure", RootAction = parallel };
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }

    private sealed class Scene : IDisposable
    {
        private readonly CameraTrackTestRig _rig;
        private readonly bool _isGameDriven;
        private readonly Entity _actor;
        private readonly SkinnedMeshComponent _mesh;
        private readonly SkinnedMeshComponent _dancer;
        private long _frame;

        public Scene(bool isGameDriven)
        {
            _isGameDriven = isGameDriven;

            // The track of the camera lasts one second.
            _rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(Enumerable.Range(0, Rate).ToArray()));
            CameraEntity = _rig.AddCamera(clock: null);
            _mesh = PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(World, "Actor", new Vector3(1f, 0f, 0f));
            _actor = _mesh.Owner!;
            PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(World, "Other", new Vector3(5f, 0f, 3f));
            PlayClipCutsceneActionTests.AddActor(World, "Dancer", out _dancer);
            Director = isGameDriven ? World.RuntimeSystems.CreateCutsceneDirector(Rate) : World.CutsceneDirector;
            Director.Ended += (_, args) => Ended.Add(args.State);
        }

        public World World => _rig.World;

        public Entity CameraEntity { get; }

        public CutsceneDirector Director { get; }

        public List<CutsceneRuntimeState> Ended { get; } = new();

        public void Dispose() => _rig.Dispose();

        public void PlayBesideAFailure(CutsceneActionData action)
        {
            CutsceneAsset asset = BesideAFailure(action, 2f * StepSeconds);
            asset.Roles.Add("actor");
            Director.Play(asset, new Dictionary<string, Entity> { ["actor"] = _actor });
            Assert.Equal(CutsceneRuntimeState.Playing, Director.GetDebugSnapshot().State);

            // Away from the pose the play started with, so that a RestoreTransform has a way to go.
            _mesh.LocalPosition = new Vector3(2f, 0f, 0f);
        }

        public void UpdateUntilTheFailure()
        {
            for (var step = 0; step < 6 && Director.GetDebugSnapshot().State == CutsceneRuntimeState.Playing; step++)
            {
                Update(1);
            }

            Assert.Equal(CutsceneRuntimeState.Failed, Director.GetDebugSnapshot().State);
            Assert.Contains("Nobody", Director.GetDebugSnapshot().ActiveActionStopReason);
            Assert.Empty(Ended);
        }

        public void Update(int count)
        {
            for (var step = 0; step < count; step++)
            {
                if (_isGameDriven)
                {
                    Director.Step();
                }
                else
                {
                    // Added without entering the world, as the tests of PlayClip do: its clip is advanced here.
                    _dancer.Update(StepSeconds);
                    World.Update(FrameTime.FromElapsedTime(StepSeconds, ++_frame));
                }
            }
        }

        public (Vector3 Position, Quaternion Orientation, float Opacity, Vector3 Camera) Pose()
            => (_mesh.LocalPosition, _mesh.LocalOrientation, _mesh.Opacity, CameraEntity.RootComponent!.LocalPosition);
    }
}
