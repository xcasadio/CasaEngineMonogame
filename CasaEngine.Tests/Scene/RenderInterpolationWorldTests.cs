using CasaEngine.Core.Math;
using CasaEngine.Core.Time;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scripting;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// ADR-0349 in a world: the world advances its clocks before anything of its update can commit, opens and closes their
/// render scopes in balance, closes the scope of a clock released while it is drawn, and an entity that leaves the world
/// leaves its clock.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class RenderInterpolationWorldTests
{
    private const double Step = 0.25d;

    [Fact]
    public void ADestroyedEntity_LeavesItsClock_AtItsRemoval()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var clock = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        var root = new TransformComponent();
        var entity = new Entity { Name = "Mover", RootComponent = root };
        EditorWorldEditingService.AddEntity(world, entity);
        world.Update(1f / 60f);
        root.AttachRenderInterpolation(clock);
        Assert.Equal(1, clock.AttachedCount);

        entity.Destroy();
        world.Update(1f / 60f);

        Assert.Equal(0, clock.AttachedCount);
        Assert.Null(root.RenderInterpolationClock);
    }

    [Fact]
    public void TheClocks_AdvanceBeforeTheGameplayMode_SoAStepItCommitsIsDatedAtItsTime()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var clock = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        var mode = new CommittingMode(clock);
        world.SetGameplayMode(mode);

        world.Update(0.25f);
        world.Update(0.25f);

        Assert.Equal(new[] { 0.25d, 0.5d }, mode.CommitTimes.ToArray());
        Assert.Equal(0.25d, clock.IntervalSeconds, 6);
        Assert.Equal(0f, clock.Alpha);
    }

    [Theory]
    [InlineData(false, 0d)]
    [InlineData(true, 0d)]
    [InlineData(true, 0.125d)]
    public void StandaloneTrack_CommitsBeforeAndAfterTheEntityUpdateAtTheSameEffectiveDate(bool commitAfterUpdate, double lateSeconds)
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 1, 2, 3, 4], "linear",
            depthRange: true, rateNumerator: 8));
        var (camera, track, clock) = StartDatedTrack(rig);
        var (controlCamera, controlTrack, _) = StartDatedTrack(rig, align: false);
        clock.Commit();
        rig.World.Update(0.125f);
        clock.Commit();

        rig.World.SetGameplayMode(new CommittingMode(clock));
        if (commitAfterUpdate)
        {
            SetWorldUpdateScript(rig, () => clock.Commit(lateSeconds));
        }

        rig.World.Update(0.25f);

        Assert.Equal(commitAfterUpdate ? 4 : 3, clock.CommitCount);
        Assert.Equal(20f, DrawnX(camera, clock));
        clock.Advance(0.25d);
        Assert.Equal(commitAfterUpdate ? 40f : 20f, DrawnX(camera, clock));
        Assert.Equal(40f, camera.LocalPosition.X);
        Assert.Equal(3d, track.StandaloneTrackPosition);
        AssertSameLogic(controlCamera, controlTrack, camera, track);
    }

    [Fact]
    public void StandaloneTrack_AConditionalUpdateCanLeaveTheClockAheadOfTheTrack()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 1, 2, 3], "linear",
            depthRange: true, rateNumerator: 8));
        var (camera, track, clock) = StartDatedTrack(rig);
        var (controlCamera, controlTrack, _) = StartDatedTrack(rig, align: false);
        track.Owner.TickPolicy = controlTrack.Owner.TickPolicy = TickPolicy.Conditional;
        RequestUpdate();
        rig.World.Update(0.125f);
        clock.Commit();
        rig.World.Update(0.25f);
        clock.Commit();

        Assert.Equal(0.375d, clock.TimeSeconds);
        Assert.Equal(20f, DrawnX(camera, clock));
        Assert.Equal(0.125d, track.StandaloneTimeSeconds);
        AssertSameLogic(controlCamera, controlTrack, camera, track);

        RequestUpdate();
        rig.World.Update(0.125f);
        clock.Commit();
        Assert.Equal(20f, DrawnX(camera, clock));
        clock.Advance(0.125d);
        Assert.Equal(30f, DrawnX(camera, clock));
        Assert.Equal(0.25d, track.StandaloneTimeSeconds);
        Assert.Equal(3, clock.CommitCount);
        AssertSameLogic(controlCamera, controlTrack, camera, track);

        void RequestUpdate()
        {
            track.Owner.RequestConditionalUpdate();
            controlTrack.Owner.RequestConditionalUpdate();
        }
    }

    [Theory]
    [InlineData(0.25, 70f, false)]
    [InlineData(0.25, 70f, true)]
    [InlineData(0.50, 50f, false)]
    public void StandaloneTrack_UsesTheInclusiveLagWindowWithoutRewindingAfterASnap(
        double date, float expected, bool repeatDate)
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 1, 2, 3, 4, 5, 6, 7], "linear",
            depthRange: true, rateNumerator: 8));
        var (camera, track, clock) = StartDatedTrack(rig, manual: true);
        var (controlCamera, controlTrack, _) = StartDatedTrack(rig, align: false);
        clock.Commit();
        if (repeatDate)
        {
            clock.Advance(date);
            clock.Commit();
        }

        rig.World.Update(0.625f);
        rig.World.Update(0.125f);
        if (!repeatDate)
        {
            clock.Advance(date);
        }

        clock.Commit();
        if (date == 0.25d)
        {
            Assert.Equal(expected, DrawnX(camera, clock));
            clock.Advance(0.375d);
            Assert.Equal(expected, DrawnX(camera, clock));
            clock.Commit();
            Assert.Equal(70f, DrawnX(camera, clock));
            clock.Advance(0.375d);
            Assert.Equal(70f, DrawnX(camera, clock));
        }
        else
        {
            rig.World.Update(0f);
            clock.Commit(); // Same effective date and reached time, despite a new update sequence.
            clock.Advance(date);
            Assert.Equal(expected, DrawnX(camera, clock));
        }

        Assert.Equal(0.75d, track.StandaloneTimeSeconds);
        AssertSameLogic(controlCamera, controlTrack, camera, track);
    }

    [Fact]
    public void StandaloneTrack_KeepsHistoricalCommitsInTheEndingUpdateAndPublishesTheEndInTheNext()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 1, 2, 3, 4, 5], "linear",
            depthRange: true, rateNumerator: 8));
        var (camera, track, clock) = StartDatedTrack(rig, manual: true);
        var (controlCamera, controlTrack, _) = StartDatedTrack(rig, align: false);
        rig.World.Update(0.5f);
        clock.Advance(0.375d);
        clock.Commit();
        rig.World.Update(0.25f);
        clock.Advance(0.125d);
        clock.Commit();
        clock.Advance(0.125d);
        clock.Commit();

        Assert.True(track.IsEnded);
        Assert.Equal(50f, DrawnX(camera, clock));
        AssertSameLogic(controlCamera, controlTrack, camera, track);

        rig.World.Update(0f);
        clock.Advance(0.0625d); // 11/16: before the logical end at 6/8.
        clock.Commit();
        Assert.Equal(55f, DrawnX(camera, clock));
        clock.Advance(0.0625d);
        Assert.Equal(60f, DrawnX(camera, clock));
        Assert.Equal(0.75d, track.StandaloneTimeSeconds);
        AssertSameLogic(controlCamera, controlTrack, camera, track);

        camera.LocalPosition = new Vector3(80f, 0f, 0f);
        clock.Commit();
        clock.Advance(0.0625d);
        Assert.Equal(80f, DrawnX(camera, clock));
    }

    private static (PerspectiveCameraComponent Camera, CameraTrackComponent Track, RenderInterpolationClock Clock)
        StartDatedTrack(CameraTrackTestRig rig, bool manual = false, bool align = true)
    {
        var entity = rig.AddCamera(null, align ? "Dated" : "Control");
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = rig.World.RuntimeSystems.CreateRenderInterpolationClock(0.125d);
        clock.AdvancesWithWorld = !manual;
        entity.PolicySourceMode = EntityPolicySourceMode.Explicit;
        entity.TickPolicy = TickPolicy.EveryFrame;
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;
        track.Play();
        if (align)
        {
            track.AlignPresentationClock(clock, 0d, 0d);
        }

        return (camera, track, clock);
    }

    private static float DrawnX(PerspectiveCameraComponent camera, RenderInterpolationClock clock)
    {
        clock.OpenRenderScope();
        try
        {
            return camera.Position.X;
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    private static void AssertSameLogic(PerspectiveCameraComponent controlCamera, CameraTrackComponent controlTrack,
        PerspectiveCameraComponent camera, CameraTrackComponent track)
    {
        Assert.Equal((controlTrack.StandaloneTimeSeconds, controlTrack.StandaloneTrackPosition, controlTrack.IsPlaying,
                controlTrack.IsEnded, controlTrack.HasPose, controlTrack.PlayGeneration),
            (track.StandaloneTimeSeconds, track.StandaloneTrackPosition, track.IsPlaying, track.IsEnded,
                track.HasPose, track.PlayGeneration));
        Assert.Equal((controlCamera.LocalPosition, controlCamera.LocalOrientation, controlCamera.FieldOfView,
                controlCamera.NearPlane, controlCamera.FarPlane),
            (camera.LocalPosition, camera.LocalOrientation, camera.FieldOfView, camera.NearPlane, camera.FarPlane));
    }

    internal static void SetWorldUpdateScript(CameraTrackTestRig rig, Action update)
    {
        rig.Harness.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorSimulation;
        typeof(CasaEngine.Framework.Scene.World.World)
            .GetProperty(nameof(rig.World.GameplayProxy))!.SetValue(rig.World, new WorldUpdateScript(update));
    }

    [Fact]
    public void AdvanceRenderInterpolationClocks_UnderATimeScaleOfZero_FreezesAlpha()
    {
        var world = new CasaEngine.Framework.Scene.World.World();
        var clock = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        clock.Commit();
        world.RuntimeSystems.AdvanceRenderInterpolationClocks(FrameTime.FromElapsedTime((float)Step));
        clock.Commit();
        world.RuntimeSystems.AdvanceRenderInterpolationClocks(FrameTime.FromElapsedTime((float)(Step / 2d)));
        float alpha = clock.Alpha;

        world.RuntimeSystems.AdvanceRenderInterpolationClocks(new FrameTime(0f, 1f / 60f, 0.375f, 0.4f, 0f, 3));

        Assert.Equal(0.5f, alpha, 4);
        Assert.Equal(alpha, clock.Alpha);
    }

    [Fact]
    public void OpenAndCloseRenderScopes_OpenEveryClockOfTheWorldAndCloseThemInBalance()
    {
        var world = new CasaEngine.Framework.Scene.World.World();
        var first = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        var second = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        var root = new TransformComponent();
        root.AttachRenderInterpolation(first);

        world.RuntimeSystems.OpenRenderScopes();
        Assert.True(first.IsRenderScopeOpen);
        Assert.True(second.IsRenderScopeOpen);
        Assert.True(TransformWriteGuard.IsScopeOpen);
        world.RuntimeSystems.CloseRenderScopes();

        Assert.False(first.IsRenderScopeOpen);
        Assert.False(second.IsRenderScopeOpen);
        Assert.False(TransformWriteGuard.IsScopeOpen);
        root.LocalPosition = new Vector3(1f, 2f, 3f);
        Assert.Equal(new Vector3(1f, 2f, 3f), root.Position);
    }

    [Fact]
    public void AClockReleasedWhileItIsDrawn_HasItsScopeClosed_AndTheLogicCanWriteAgain()
    {
        var world = new CasaEngine.Framework.Scene.World.World();
        var clock = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        var root = new TransformComponent();
        root.AttachRenderInterpolation(clock);

        world.RuntimeSystems.OpenRenderScopes();
        world.RuntimeSystems.ReleaseRenderInterpolationClock(clock);
        world.RuntimeSystems.CloseRenderScopes();

        Assert.False(clock.IsRenderScopeOpen);
        Assert.False(TransformWriteGuard.IsScopeOpen);
        root.LocalPosition = new Vector3(4f, 0f, 0f);
        clock.Commit();
        Assert.Equal(new Vector3(4f, 0f, 0f), root.Position);
    }

    [Fact]
    public void ReplacingTheTransformOfAnAttachedComponent_KeepsItAttached()
    {
        var clock = new RenderInterpolationClock(Step);
        var root = new ReplaceableTransformComponent();
        root.AttachRenderInterpolation(clock);
        AssertReplacingKeepsTheAttachment(clock, root);
    }

    /// <summary>Replaces the transform of an attached root and checks that it is still drawn interpolated.</summary>
    internal static void AssertReplacingKeepsTheAttachment(RenderInterpolationClock clock, ReplaceableTransformComponent root)
    {

        root.Replace(new LocalTransform());
        clock.Commit();
        clock.Advance(Step);
        root.LocalPosition = new Vector3(4f, 0f, 0f);
        clock.Commit();
        clock.Advance(Step / 2d);

        Assert.Same(clock, root.RenderInterpolationClock);
        Assert.Equal(1, clock.AttachedCount);
        clock.OpenRenderScope();
        try
        {
            Assert.Equal(2f, root.Position.X, 4);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    internal sealed class ReplaceableTransformComponent : TransformComponent
    {
        public void Replace(LocalTransform transform)
        {
            LocalTransform = transform;
        }
    }

    private sealed class CommittingMode : GameplayMode
    {
        private readonly RenderInterpolationClock _clock;

        public CommittingMode(RenderInterpolationClock clock)
        {
            _clock = clock;
        }

        public List<double> CommitTimes { get; } = [];

        public override void Update(FrameTime frameTime)
        {
            _clock.Commit();
            CommitTimes.Add(_clock.TimeSeconds);
        }
    }

    private sealed class WorldUpdateScript(Action update) : GameplayProxy
    {
        public override void Update(float elapsedTime) => update();
        public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world) { }
        public override void Draw() { }
        public override void OnHit(Collision collision) { }
        public override void OnHitEnded(Collision collision) { }
        public override void OnBeginPlay(CasaEngine.Framework.Scene.World.World world) { }
        public override void OnEndPlay(CasaEngine.Framework.Scene.World.World world) { }
        public override IGameplayProxy Clone() => new WorldUpdateScript(update);
    }
}
