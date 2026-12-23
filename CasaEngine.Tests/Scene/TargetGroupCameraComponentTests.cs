using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The camera that frames a group of entities, in a world. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset
/// catalogue and the log are global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TargetGroupCameraComponentTests : IDisposable
{
    private const float Frame = 1f / 60f;

    private readonly WarningLogger _logger = new();
    private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0, 1, 2]));

    public TargetGroupCameraComponentTests()
    {
        Logs.AddLogger(_logger);
    }

    public void Dispose()
    {
        _rig.Dispose();
        Logs.Close();
    }

    private World World => _rig.World;

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private sealed class PlaceComponent : SceneComponent
    {
        public override PlaceComponent Clone() => new() { LocalPosition = LocalPosition };

        public override BoundingBox GetBoundingBox() => new(Vector3.Zero, Vector3.Zero);
    }

    /// <summary>Moves its entity at a constant speed in its own update.</summary>
    private sealed class MoverComponent : EntityComponent
    {
        public Vector3 Velocity { get; set; }

        public override MoverComponent Clone() => new() { Velocity = Velocity };

        public override void Update(float elapsedTime)
        {
            base.Update(elapsedTime);
            Owner.RootComponent.LocalPosition += Velocity * elapsedTime;
        }
    }

    private sealed record Rig(Entity Entity, PerspectiveCameraComponent Camera, OrbitCameraComponent Orbit, TargetGroupCameraComponent Group)
    {
        public Vector3 Position => Camera.WorldMatrixNoScale.Translation;

        /// <summary>Where a world point is drawn, in fractions of the picture from its centre, y down.</summary>
        public Vector2 OnScreen(Vector3 point)
        {
            Vector4 clip = Vector4.Transform(new Vector4(point, 1f), Camera.ViewMatrix * Camera.ProjectionMatrix);
            return new Vector2(clip.X / clip.W * 0.5f, -clip.Y / clip.W * 0.5f);
        }
    }

    //  The world plays, but a camera that enters reads the size of the screen: only the editor policy has one here.
    private void Add(Entity entity)
    {
        _rig.Harness.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
        _rig.Harness.Game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
    }

    /// <summary>A camera of a playing world: no damping and no blend unless the test asks for them.</summary>
    private Rig AddCamera(Action<TargetGroupCameraComponent> setup = null, bool withOrbit = true, bool withTrack = false)
    {
        var entity = new Entity { Name = "Camera", RootComponent = new PerspectiveCameraComponent() };
        if (withOrbit)
        {
            entity.AddComponent(new OrbitCameraComponent { Yaw = 0f });
        }

        if (withTrack)
        {
            entity.AddComponent(new CameraTrackComponent { Track = CameraTrackTestRig.TrackName });
        }

        var group = new TargetGroupCameraComponent { TargetHalfLifeSeconds = 0f, DistanceHalfLifeSeconds = 0f, MemberBlendSeconds = 0f };
        setup?.Invoke(group);
        entity.AddComponent(group);
        Add(entity);
        return new Rig(entity, (PerspectiveCameraComponent)entity.RootComponent, entity.GetComponent<OrbitCameraComponent>(), group);
    }

    private Entity AddActor(string name, Vector3 position, Vector3 velocity = default)
    {
        var entity = new Entity { Name = name, RootComponent = new PlaceComponent { LocalPosition = position } };
        entity.AddComponent(new MoverComponent { Velocity = velocity });
        Add(entity);
        return entity;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = 1e-3f)
        => Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");

    // ---- targets

    [Fact]
    public void NamedTargets_AreFramed_WithoutCode()
    {
        AddActor("A", new Vector3(-10f, 0f, 0f));
        AddActor("B", new Vector3(10f, 0f, 0f));
        Rig rig = AddCamera(group => group.SetNamedTargets([new("A", 0f), new("B", 0f)]));

        World.Update(Frame);

        AssertNear(Vector3.Zero, rig.Orbit.Target);
        Assert.Equal(-0.4f, rig.OnScreen(new Vector3(-10f, 0f, 0f)).X, 1e-3f);
        Assert.Equal(0.4f, rig.OnScreen(new Vector3(10f, 0f, 0f)).X, 1e-3f);
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void ANameWithoutEntity_IsReportedOnce_AndFoundWhenItsEntityEnters()
    {
        AddActor("A", new Vector3(-10f, 0f, 0f));
        Rig rig = AddCamera(group => group.SetNamedTargets([new("A", 1f), new("Late", 1f)]));

        World.Update(Frame);
        World.Update(Frame);

        AssertNear(new Vector3(-10f, 0f, 0f), rig.Orbit.Target);
        string warning = Assert.Single(_logger.Warnings, message => message.Contains(nameof(TargetGroupCameraComponent)));
        Assert.Contains("'Late'", warning);
        Assert.Contains("'Camera'", warning);

        Entity late = AddActor("Late", new Vector3(10f, 0f, 0f));
        World.Update(Frame);

        AssertNear(Vector3.Zero, rig.Orbit.Target);
        Assert.Same(late, rig.Group.Targets[1].Entity);
    }

    [Fact]
    public void TargetsGivenByCode_AreAddedOnce_ChangedAndRemoved()
    {
        Entity first = AddActor("A", new Vector3(-10f, 0f, 0f));
        Entity second = AddActor("B", new Vector3(10f, 0f, 0f));
        Entity third = AddActor("C", new Vector3(30f, 0f, 0f));
        Rig rig = AddCamera();

        rig.Group.AddTarget(first, 1f);
        rig.Group.AddTarget(second, 1f);
        rig.Group.AddTarget(second, 2f);
        Assert.Equal(2, rig.Group.Targets.Count);
        Assert.Equal(2f, rig.Group.Targets[1].Radius);

        Assert.True(rig.Group.SetTargetRadius(second, 1f));
        Assert.False(rig.Group.SetTargetRadius(third, 1f));
        World.Update(Frame);
        AssertNear(Vector3.Zero, rig.Orbit.Target);

        rig.Group.AddTarget(third, 1f);
        World.Update(Frame);
        AssertNear(new Vector3(10f, 0f, 0f), rig.Orbit.Target);

        Assert.True(rig.Group.RemoveTarget(first));
        Assert.False(rig.Group.RemoveTarget(first));
        World.Update(Frame);
        AssertNear(new Vector3(20f, 0f, 0f), rig.Orbit.Target);
    }

    [Fact]
    public void ANamedTarget_IsChangedAndRemoved_BeforeTheFirstPose()
    {
        Entity first = AddActor("A", Vector3.Zero);
        Entity second = AddActor("B", new Vector3(10f, 0f, 0f));
        Rig rig = AddCamera(group => group.SetNamedTargets([new("A", 1f), new("B", 1f)]));

        Assert.True(rig.Group.SetTargetRadius(first, 3f));
        Assert.True(rig.Group.RemoveTarget(second));
        Assert.False(rig.Group.RemoveTarget(second));
        rig.Group.SetNamedTargets([new("A", 3f), new("B", 1f)]);
        rig.Group.AddTarget(second);
        Assert.True(rig.Group.RemoveTarget(second));
        World.Update(Frame);

        CameraGroupTarget target = Assert.Single(rig.Group.Targets);
        Assert.Same(first, target.Entity);
        Assert.Equal(3f, target.Radius);
    }

    [Fact]
    public void AMissingName_IsNotReportedAgain_WhenTheListIsEdited()
    {
        Rig rig = AddCamera(group => group.SetNamedTargets([new("Nobody", 1f)]));
        World.Update(Frame);
        rig.Group.SetNamedTargets([new("Nobody", 2f)]);
        World.Update(Frame);

        Assert.Single(_logger.Warnings, warning => warning.Contains("Nobody", StringComparison.Ordinal));
    }

    [Fact]
    public void AnEntityBothNamedAndGivenByCode_CountsOnce()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera(group => group.SetNamedTargets([new("A", 1f)]));
        rig.Group.AddTarget(actor, 3f);

        World.Update(Frame);

        CameraGroupTarget target = Assert.Single(rig.Group.Targets);
        Assert.Equal("A", target.EntityName);
        Assert.Equal(3f, target.Radius);
        Assert.Same(actor, target.Entity);
    }

    [Fact]
    public void ADestroyedOrDisabledTarget_IsIgnored_AndAHiddenOneIsFramed()
    {
        Entity first = AddActor("A", new Vector3(-10f, 0f, 0f));
        Entity second = AddActor("B", new Vector3(10f, 0f, 0f));
        Entity third = AddActor("C", new Vector3(50f, 0f, 0f));
        Rig rig = AddCamera();
        rig.Group.AddTarget(first);
        rig.Group.AddTarget(second);
        rig.Group.AddTarget(third);

        third.Destroy();
        second.IsVisible = false;
        World.Update(Frame);
        AssertNear(Vector3.Zero, rig.Orbit.Target);
        Assert.Equal(2, rig.Group.Targets.Count);

        second.IsEnabled = false;
        World.Update(Frame);
        AssertNear(new Vector3(-10f, 0f, 0f), rig.Orbit.Target);

        second.IsEnabled = true;
        World.Update(Frame);
        AssertNear(Vector3.Zero, rig.Orbit.Target);
    }

    [Fact]
    public void ANamedTargetDestroyed_IsFoundAgain_WhenAnEntityOfTheSameNameEnters()
    {
        Entity actor = AddActor("A", new Vector3(5f, 0f, 0f));
        Rig rig = AddCamera(group => group.SetNamedTargets([new("A", 1f)]));
        World.Update(Frame);

        actor.Destroy();
        World.Update(Frame);
        AssertNear(new Vector3(5f, 0f, 0f), rig.Orbit.Target);

        Entity next = AddActor("A", new Vector3(8f, 0f, 0f));
        World.Update(Frame);

        Assert.Same(next, rig.Group.Targets[0].Entity);
        AssertNear(new Vector3(8f, 0f, 0f), rig.Orbit.Target);
        Assert.Empty(_logger.Warnings);
    }

    // ---- framing in the world

    [Fact]
    public void TheCamera_ReadsThePlaceOfItsTargetsInTheSameUpdate_WhateverTheOrder()
    {
        Rig before = AddCamera();
        Entity actor = AddActor("A", Vector3.Zero, new Vector3(60f, 0f, 0f));
        before.Group.AddTarget(actor);

        World.Update(Frame);
        World.Update(Frame);

        AssertNear(new Vector3(2f, 0f, 0f), before.Orbit.Target);
        AssertNear(actor.RootComponent.LocalPosition, before.Orbit.Target, 1e-5f);
    }

    [Fact]
    public void AnEmptyGroup_KeepsThePose_AndASingleTargetWithoutRadiusStandsAtTheMinimum()
    {
        Entity actor = AddActor("A", new Vector3(3f, 0f, 0f));
        Rig rig = AddCamera(group => group.SetDistanceRange(7f, 50f));
        Matrix pose = rig.Camera.WorldMatrixNoScale;

        World.Update(Frame);
        Assert.Equal(pose, rig.Camera.WorldMatrixNoScale);

        rig.Group.AddTarget(actor, 0f);
        World.Update(Frame);
        Assert.Equal(7f, rig.Orbit.Distance);
        AssertNear(new Vector3(3f, 0f, 0f), rig.Orbit.Target);

        pose = rig.Camera.WorldMatrixNoScale;
        rig.Group.ClearTargets();
        World.Update(Frame);
        Assert.Empty(rig.Group.Targets);
        Assert.Equal(pose, rig.Camera.WorldMatrixNoScale);
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void TheTargetOffset_MovesThePointAimedAt()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera(group => group.TargetOffset = Vector3.Up);
        rig.Group.AddTarget(actor);

        World.Update(Frame);

        AssertNear(Vector3.Up, rig.Orbit.Target);
    }

    [Fact]
    public void AnAngleChangedInPlay_KeepsTheGroupInTheWindow()
    {
        Entity left = AddActor("A", new Vector3(-10f, 0f, 0f));
        Entity right = AddActor("B", new Vector3(10f, 0f, 4f));
        Rig rig = AddCamera();
        rig.Group.AddTarget(left);
        rig.Group.AddTarget(right);

        for (int step = 0; step < 16; step++)
        {
            rig.Orbit.Yaw = step * MathHelper.PiOver4 * 0.5f;
            rig.Orbit.Pitch = -0.1f * (step % 5);
            World.Update(Frame);
            foreach (Entity actor in new[] { left, right })
            {
                Vector2 place = rig.OnScreen(actor.RootComponent.LocalPosition);
                Assert.InRange(MathF.Abs(place.X), 0f, 0.4005f);
                Assert.InRange(MathF.Abs(place.Y), 0f, 0.4005f);
            }
        }
    }

    [Fact]
    public void AWiderView_KeepsTheGroupInTheWindow_WithoutANewSetting()
    {
        Entity left = AddActor("A", new Vector3(-10f, 0f, 0f));
        Entity right = AddActor("B", new Vector3(10f, 0f, 0f));
        Rig rig = AddCamera();
        rig.Group.AddTarget(left, 0f);
        rig.Group.AddTarget(right, 0f);

        rig.Camera.OnScreenResized(1280, 720);
        World.Update(Frame);

        Assert.Equal(0.4f, rig.OnScreen(right.RootComponent.LocalPosition).X, 1e-3f);
        Assert.Equal(-0.4f, rig.OnScreen(left.RootComponent.LocalPosition).X, 1e-3f);
    }

    [Fact]
    public void TheFirstPose_IsTheFraming_ThenTheCameraIsDamped_AndStandsStillDuringAPause()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera(group => group.TargetHalfLifeSeconds = 0.05f);
        rig.Group.AddTarget(actor);

        World.Update(0f);
        AssertNear(Vector3.Zero, rig.Orbit.Target);

        actor.RootComponent.LocalPosition = new Vector3(100f, 0f, 0f);
        Vector3 before = rig.Position;
        World.Update(0f);
        Assert.Equal(before, rig.Position);

        World.Update(Frame);
        Assert.InRange(rig.Orbit.Target.X, 1f, 99f);

        for (int frame = 0; frame < 120; frame++)
        {
            World.Update(Frame);
        }

        Assert.Equal(100f, rig.Orbit.Target.X, 1e-2f);
    }

    [Fact]
    public void AShiftOfTheWorld_MovesTheDampedPoseWithIt()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera(group => group.TargetHalfLifeSeconds = 1f);
        rig.Group.AddTarget(actor);
        World.Update(Frame);

        World.ShiftEntities([actor, rig.Entity], new Vector3(1000f, 0f, 0f));
        World.Update(Frame);

        AssertNear(new Vector3(1000f, 0f, 0f), rig.Orbit.Target, 1e-2f);
    }

    [Fact]
    public void AShiftOfAnEmptyGroup_MovesTheOrbitWithIt()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera();
        rig.Group.AddTarget(actor);
        World.Update(Frame);
        rig.Group.ClearTargets();

        World.ShiftEntities([rig.Entity], new Vector3(1000f, 0f, 0f));
        Vector3 shifted = rig.Position;
        rig.Orbit.Yaw += 0f;

        AssertNear(shifted, rig.Position, 1e-2f);
    }

    // ---- setup and priorities

    [Fact]
    public void WithoutOrbit_TheCameraKeepsItsPose_AndOneWarningIsWritten()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera(withOrbit: false);
        rig.Group.AddTarget(actor);
        Matrix pose = rig.Camera.WorldMatrixNoScale;

        World.Update(Frame);
        World.Update(Frame);

        Assert.Equal(pose, rig.Camera.WorldMatrixNoScale);
        Assert.Contains(nameof(OrbitCameraComponent), Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void WithoutPerspectiveCamera_OneWarningIsWritten()
    {
        var entity = new Entity { Name = "Camera", RootComponent = new PlaceComponent() };
        entity.AddComponent(new OrbitCameraComponent());
        var group = new TargetGroupCameraComponent();
        group.AddTarget(AddActor("A", Vector3.Zero));
        entity.AddComponent(group);
        Add(entity);

        World.Update(Frame);
        World.Update(Frame);

        Assert.Contains(nameof(PerspectiveCameraComponent), Assert.Single(_logger.Warnings));
    }

    [Fact]
    public void ACameraTrackOfTheSameEntity_Wins()
    {
        Entity actor = AddActor("A", new Vector3(0f, 500f, 0f));
        Rig rig = AddCamera(withTrack: true);
        rig.Group.AddTarget(actor);

        rig.Entity.GetComponent<CameraTrackComponent>().Play();
        World.Update(Frame);

        Assert.Equal(new Vector3(10f, 0f, 0f), rig.Position);
    }

    [Fact]
    public void ACutsceneShotOnTheSameCamera_Wins_ThenTheGroupIsFramedAgain()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera();
        rig.Group.AddTarget(actor);
        World.Update(Frame);
        Vector3 framed = rig.Position;

        var eye = new CameraShotPointData { Position = new Vector3(1f, 2f, 300f) };
        var focus = new CameraShotPointData { Position = Vector3.Zero };
        eye.Transition.Curve = CameraShotCurve.Cut;
        focus.Transition.Curve = CameraShotCurve.Cut;
        var shot = new CameraShotCutsceneActionData { EntityName = "Camera", Eye = eye, Focus = focus, Wait = true };
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(shot);
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 0.2f });
        World.RuntimeSystems.CutsceneDirector.Play(new CutsceneAsset { Name = "Shot", RootAction = sequence });

        World.Update(Frame);
        World.Update(Frame);
        AssertNear(new Vector3(1f, 2f, 300f), rig.Position);

        for (int frame = 0; frame < 60; frame++)
        {
            World.Update(Frame);
        }

        AssertNear(framed, rig.Position);
    }

    [Fact]
    public void AShotOfADirectorTheGameAdvances_Wins_WhateverTheOrderOfItsStep()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera();
        rig.Group.AddTarget(actor);
        World.Update(Frame);
        Vector3 framed = rig.Position;

        var eye = new CameraShotPointData { Position = new Vector3(1f, 2f, 300f) };
        var focus = new CameraShotPointData { Position = Vector3.Zero };
        eye.Transition.Curve = CameraShotCurve.Cut;
        focus.Transition.Curve = CameraShotCurve.Cut;
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new CameraShotCutsceneActionData { EntityName = "Camera", Eye = eye, Focus = focus, Wait = true });
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 10f });
        CutsceneDirector director = World.RuntimeSystems.CreateCutsceneDirector(15);
        director.Play(new CutsceneAsset { Name = "Shot", RootAction = sequence });
        director.Step();
        director.Step();

        for (int frame = 0; frame < 8; frame++)
        {
            World.Update(Frame);
            AssertNear(new Vector3(1f, 2f, 300f), rig.Position);
        }

        director.Stop();
        World.Update(Frame);
        AssertNear(framed, rig.Position);
    }

    // ---- blends

    [Fact]
    public void TheOrbitTurnedDuringABlend_MakesNoJump()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera(group => group.SetDistanceRange(10f, 10f));
        rig.Group.AddTarget(actor, 0f);
        rig.Orbit.Yaw = MathHelper.ToRadians(-110f);
        rig.Orbit.Pitch = 0f;

        // The source looks along a yaw of 45 degrees from 10 units: only the angle is blended.
        Quaternion orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, -MathHelper.PiOver4);
        PerspectiveCameraComponent source = AddSource(Vector3.Transform(new Vector3(0f, 0f, 10f), orientation), orientation, rig.Camera.FieldOfView);
        rig.Group.BlendFrom(source, 1.5f);
        World.Update(Frame);
        Vector3 previous = rig.Position;
        for (int frame = 0; frame < 95; frame++)
        {
            // The gap between the two yaws goes past half a turn on the way.
            rig.Orbit.Yaw -= 1.2f * Frame;
            World.Update(Frame);
            Assert.InRange(Vector3.Distance(previous, rig.Position), 0f, 1f);
            previous = rig.Position;
        }

        AssertNear(-rig.Orbit.Direction * 10f, rig.Position, 1e-2f);
    }

    [Fact]
    public void AnAngleWrittenDuringABlend_DoesNotShowTheFinalAngle()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera();
        rig.Group.AddTarget(actor);
        rig.Group.BlendFrom(AddSource(new Vector3(30f, 0f, 0f), Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2), 1.2f), 1f);
        for (int frame = 0; frame < 20; frame++)
        {
            World.Update(Frame);
        }

        Matrix shown = rig.Camera.WorldMatrixNoScale;
        rig.Orbit.Yaw += 0f;
        Assert.Equal(shown, rig.Camera.WorldMatrixNoScale);
        rig.Orbit.Pitch = -0.3f;
        World.Update(0f);
        Assert.Equal(shown, rig.Camera.WorldMatrixNoScale);

        // Out of the blend, the orbit poses the camera again at each write.
        for (int frame = 0; frame < 60; frame++)
        {
            World.Update(Frame);
        }

        Vector3 settled = rig.Position;
        rig.Orbit.Yaw += 1f;
        Assert.True(Vector3.Distance(settled, rig.Position) > 0.1f);
    }

    [Fact]
    public void ADisabledCamera_LeavesTheOrbitFree()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera();
        rig.Group.AddTarget(actor);
        rig.Group.BlendFrom(AddSource(new Vector3(30f, 0f, 0f), Quaternion.Identity, 1.2f), 1f);
        World.Update(Frame);
        World.Update(Frame);

        rig.Entity.IsEnabled = false;
        rig.Orbit.SetCamera(new Vector3(0f, 0f, 50f), Vector3.Zero);

        AssertNear(new Vector3(0f, 0f, 50f), rig.Position);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void AGroupEmptiedDuringABlend_KeepsThePose_LeavesTheOrbitFree_AndIsJoinedWithoutAJump(float memberBlendSeconds)
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera(group => group.MemberBlendSeconds = memberBlendSeconds);
        rig.Group.AddTarget(actor);
        rig.Orbit.Pitch = -0.4f;
        rig.Group.BlendFrom(AddSource(new Vector3(30f, 0f, 0f), Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2), 1.2f), 1f);
        for (int frame = 0; frame < 30; frame++)
        {
            World.Update(Frame);
        }

        Vector3 kept = rig.Position;
        rig.Group.ClearTargets();
        World.Update(Frame);
        World.Update(Frame);
        AssertNear(kept, rig.Position, 1e-2f);

        // A small turn makes a small move: the angles are those shown, not the final ones.
        rig.Orbit.Yaw += 0.01f;
        Assert.InRange(Vector3.Distance(kept, rig.Position), 1e-2f, 0.5f);
        rig.Orbit.SetCamera(new Vector3(0f, 0f, 40f), Vector3.Zero);
        AssertNear(new Vector3(0f, 0f, 40f), rig.Position);
        World.Update(Frame);
        AssertNear(new Vector3(0f, 0f, 40f), rig.Position);

        rig.Group.AddTarget(actor);
        World.Update(Frame);
        Assert.InRange(Vector3.Distance(new Vector3(0f, 0f, 40f), rig.Position), 0f, 1f);
        for (int frame = 0; frame < 60; frame++)
        {
            World.Update(Frame);
        }

        Assert.Equal(PerspectiveCameraComponent.DefaultFieldOfView, rig.Camera.FieldOfView, 1e-5f);
        Assert.InRange(rig.Orbit.Distance, 1f, 10f);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void AGroupEmptyForOneUpdateDuringABlend_StillEndsOnTheAnglesOfTheGame(float memberBlendSeconds)
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera(group => group.MemberBlendSeconds = memberBlendSeconds);
        rig.Group.AddTarget(actor);
        rig.Orbit.Yaw = 0.3f;
        rig.Orbit.Pitch = -0.4f;
        PerspectiveCameraComponent source = AddSource(new Vector3(30f, 0f, 0f), Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2), 1.2f);
        rig.Group.BlendFrom(source, 1f);
        for (int frame = 0; frame < 30; frame++)
        {
            World.Update(Frame);
        }

        rig.Group.ClearTargets();
        rig.Group.BlendFrom(source, 0.1f);
        World.Update(Frame);
        rig.Group.AddTarget(actor);

        // The blend dropped with the empty group does not shorten the one that goes on.
        Vector3 previous = rig.Position;
        for (int frame = 0; frame < 60; frame++)
        {
            World.Update(Frame);
            Assert.InRange(Vector3.Distance(previous, rig.Position), 0f, 2f);
            previous = rig.Position;
        }

        Assert.Equal(0.3f, rig.Orbit.Yaw);
        Assert.Equal(-0.4f, rig.Orbit.Pitch);
        AssertNear(rig.Orbit.Target - rig.Orbit.Direction * rig.Orbit.Distance, rig.Position);
    }

    [Fact]
    public void ABlendAskedOfAnEmptyGroup_IsDropped_AndTheNextTargetIsJoinedFromTheKeptPose()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera(group => group.MemberBlendSeconds = 1f);
        rig.Group.AddTarget(actor);
        World.Update(Frame);
        Vector3 kept = rig.Position;
        rig.Group.ClearTargets();
        rig.Group.BlendFrom(AddSource(new Vector3(300f, 0f, 0f), Quaternion.Identity, 1.2f), 1f);
        World.Update(Frame);
        AssertNear(kept, rig.Position);

        rig.Group.AddTarget(AddActor("B", new Vector3(5f, 0f, 0f)));
        World.Update(Frame);
        Assert.InRange(Vector3.Distance(kept, rig.Position), 0f, 0.5f);
    }

    [Fact]
    public void ACloneMadeDuringABlend_HasTheFieldOfViewOfTheCamera()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera();
        rig.Group.SetNamedTargets([new("A", 1f)]);
        float fieldOfView = rig.Camera.FieldOfView;
        rig.Group.BlendFrom(AddSource(new Vector3(30f, 10f, 5f), Quaternion.Identity, 1.2f), 1f);
        for (int frame = 0; frame < 10; frame++)
        {
            World.Update(Frame);
        }

        rig.Group.ClearTargets();
        var clone = new Entity(rig.Entity) { Name = "Clone" };
        Add(clone);
        World.Update(Frame);

        Assert.NotEqual(fieldOfView, rig.Camera.FieldOfView);
        Assert.Equal(fieldOfView, ((PerspectiveCameraComponent)clone.RootComponent).FieldOfView);
    }

    private PerspectiveCameraComponent AddSource(Vector3 position, Quaternion orientation, float fieldOfView)
    {
        var camera = new PerspectiveCameraComponent { LocalPosition = position, LocalOrientation = orientation, FieldOfView = fieldOfView };
        Add(new Entity { Name = "Source", RootComponent = camera });
        return camera;
    }

    private static void AssertSameView(PerspectiveCameraComponent expected, PerspectiveCameraComponent actual, float tolerance = 1e-3f)
    {
        AssertNear(expected.WorldMatrixNoScale.Translation, actual.WorldMatrixNoScale.Translation, tolerance);
        AssertNear(expected.WorldMatrixNoScale.Forward, actual.WorldMatrixNoScale.Forward, tolerance);
        AssertNear(expected.WorldMatrixNoScale.Up, actual.WorldMatrixNoScale.Up, tolerance);
        Assert.Equal(expected.FieldOfView, actual.FieldOfView, tolerance);
    }

    [Theory]
    [InlineData(0f, 5f, 80f, 0f, -0.1f)]
    [InlineData(30f, 5f, -20f, 2.5f, 0.2f)]
    [InlineData(0f, 5f, -30f, 0f, 0f)]
    [InlineData(0f, 40f, 0f, 1f, -MathHelper.PiOver2)]
    public void ABlend_StartsOnTheSource_AndEndsOnTheFraming(float x, float y, float z, float yaw, float pitch)
    {
        Entity actor = AddActor("A", new Vector3(0f, 0f, 0f), new Vector3(3f, 0f, 0f));
        Rig rig = AddCamera();
        rig.Group.AddTarget(actor);
        float fieldOfView = rig.Camera.FieldOfView;
        Quaternion orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, -yaw) * Quaternion.CreateFromAxisAngle(Vector3.Right, pitch);
        PerspectiveCameraComponent source = AddSource(new Vector3(x, y, z), orientation, 1.2f);

        rig.Group.BlendFrom(source, 1f);
        World.Update(Frame);
        AssertSameView(source, rig.Camera);
        Assert.Equal(0f, rig.Orbit.Yaw);

        Vector3 previous = rig.Position;
        for (int frame = 0; frame < 59; frame++)
        {
            World.Update(Frame);
            Assert.InRange(Vector3.Distance(previous, rig.Position), 0f, 6f);
            previous = rig.Position;
        }

        Assert.NotEqual(fieldOfView, rig.Camera.FieldOfView);
        World.Update(Frame);
        World.Update(Frame);

        Assert.Equal(fieldOfView, rig.Camera.FieldOfView);
        AssertNear(actor.RootComponent.LocalPosition, rig.Orbit.Target);
        AssertNear(rig.Orbit.Target - rig.Orbit.Direction * rig.Orbit.Distance, rig.Position);
        AssertNear(rig.Orbit.Direction, rig.Camera.WorldMatrixNoScale.Forward);
    }

    [Fact]
    public void ABlendOfNoTime_AndASnap_LandOnTheFraming()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera(group => group.TargetHalfLifeSeconds = 10f);
        rig.Group.AddTarget(actor);
        World.Update(Frame);

        actor.RootComponent.LocalPosition = new Vector3(50f, 0f, 0f);
        rig.Group.BlendFrom(AddSource(Vector3.One, Quaternion.Identity, 1.2f), 0f);
        World.Update(Frame);
        AssertNear(new Vector3(50f, 0f, 0f), rig.Orbit.Target);

        actor.RootComponent.LocalPosition = new Vector3(90f, 0f, 0f);
        rig.Group.SnapToTargets();
        World.Update(0f);
        AssertNear(new Vector3(90f, 0f, 0f), rig.Orbit.Target);

        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Group.BlendFrom(rig.Camera, -1f));
    }

    [Fact]
    public void ABlendInterrupted_StartsFromThePoseShown_AndKeepsTheFieldOfViewOfTheCamera()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera();
        rig.Group.AddTarget(actor);
        float fieldOfView = rig.Camera.FieldOfView;
        rig.Group.BlendFrom(AddSource(new Vector3(30f, 10f, 5f), Quaternion.CreateFromAxisAngle(Vector3.Up, 1f), 1.2f), 1f);
        for (int frame = 0; frame < 30; frame++)
        {
            World.Update(Frame);
        }

        Matrix shown = rig.Camera.WorldMatrixNoScale;
        float shownFieldOfView = rig.Camera.FieldOfView;
        rig.Group.BlendFrom(rig.Camera, 0.5f);
        World.Update(Frame);

        AssertNear(shown.Translation, rig.Position);
        AssertNear(shown.Forward, rig.Camera.WorldMatrixNoScale.Forward);
        Assert.Equal(shownFieldOfView, rig.Camera.FieldOfView, 1e-5f);

        for (int frame = 0; frame < 31; frame++)
        {
            World.Update(Frame);
        }

        Assert.Equal(fieldOfView, rig.Camera.FieldOfView);
        AssertNear(Vector3.Zero, rig.Orbit.Target);
    }

    [Fact]
    public void APauseInABlend_StopsIt_AndItGoesOnFromThere()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig paused = AddCamera();
        Rig running = AddCamera();
        paused.Group.AddTarget(actor);
        running.Group.AddTarget(actor);
        PerspectiveCameraComponent source = AddSource(new Vector3(30f, 10f, 5f), Quaternion.Identity, 1.2f);
        paused.Group.BlendFrom(source, 1f);
        running.Group.BlendFrom(source, 1f);
        for (int frame = 0; frame < 30; frame++)
        {
            World.Update(Frame);
        }

        Matrix shown = paused.Camera.WorldMatrixNoScale;
        for (int frame = 0; frame < 10; frame++)
        {
            World.Update(0f);
        }

        Assert.Equal(shown, paused.Camera.WorldMatrixNoScale);
        World.Update(Frame);
        Assert.InRange(Vector3.Distance(shown.Translation, paused.Position), 1e-3f, 3f);
        AssertNear(running.Position, paused.Position);
    }

    [Fact]
    public void ADisabledCamera_GetsItsFieldOfViewBack()
    {
        Entity actor = AddActor("A", Vector3.Zero);
        Rig rig = AddCamera();
        rig.Group.AddTarget(actor);
        float fieldOfView = rig.Camera.FieldOfView;
        rig.Group.BlendFrom(AddSource(new Vector3(30f, 10f, 5f), Quaternion.Identity, 1.2f), 1f);
        for (int frame = 0; frame < 10; frame++)
        {
            World.Update(Frame);
        }

        Assert.NotEqual(fieldOfView, rig.Camera.FieldOfView);
        rig.Entity.IsEnabled = false;
        Assert.Equal(fieldOfView, rig.Camera.FieldOfView);

        rig.Entity.IsEnabled = true;
        World.Update(Frame);
        AssertNear(Vector3.Zero, rig.Orbit.Target);
        Assert.Equal(fieldOfView, rig.Camera.FieldOfView);
    }

    [Fact]
    public void EachChangeOfTheGroup_StartsABlend_WithoutAJump()
    {
        Entity first = AddActor("A", new Vector3(-10f, 0f, 0f));
        Entity second = AddActor("B", new Vector3(10f, 0f, 0f));
        Rig rig = AddCamera(group =>
        {
            group.SetNamedTargets([new("A", 1f), new("B", 1f)]);
            group.MemberBlendSeconds = 0.5f;
        });
        World.Update(Frame);
        AssertNear(Vector3.Zero, rig.Orbit.Target);

        void Settle(Vector3 expected)
        {
            float before = rig.Orbit.Target.X;
            World.Update(Frame);
            Assert.InRange(MathF.Abs(rig.Orbit.Target.X - before), 1e-4f, 0.5f);
            for (int frame = 0; frame < 30; frame++)
            {
                World.Update(Frame);
            }

            AssertNear(expected, rig.Orbit.Target);
        }

        second.IsEnabled = false;
        Settle(new Vector3(-10f, 0f, 0f));
        second.IsEnabled = true;
        Settle(Vector3.Zero);
        second.Destroy();
        Settle(new Vector3(-10f, 0f, 0f));
        Entity next = AddActor("B", new Vector3(10f, 0f, 0f));
        Settle(Vector3.Zero);

        // The last ones leave: the camera waits, then joins the one that comes back.
        first.IsEnabled = false;
        next.IsEnabled = false;
        World.Update(Frame);
        World.Update(Frame);
        AssertNear(Vector3.Zero, rig.Orbit.Target);
        next.IsEnabled = true;
        Settle(new Vector3(10f, 0f, 0f));
    }

    [Fact]
    public void WithoutMemberBlend_TheDampingAloneActs()
    {
        Entity first = AddActor("A", new Vector3(-10f, 0f, 0f));
        Entity second = AddActor("B", new Vector3(10f, 0f, 0f));
        Rig rig = AddCamera(group =>
        {
            group.MemberBlendSeconds = 0f;
            group.TargetHalfLifeSeconds = 0.1f;
        });
        rig.Group.AddTarget(first);
        rig.Group.AddTarget(second);
        World.Update(Frame);

        rig.Group.RemoveTarget(second);
        World.Update(0.1f);

        Assert.Equal(-5f, rig.Orbit.Target.X, 1e-3f);
    }

    [Fact]
    public void ACameraTrack_ThatEndsInABlend_GivesTheFramingBackByACut()
    {
        Entity actor = AddActor("A", new Vector3(0f, 500f, 0f));
        Rig rig = AddCamera(withTrack: true);
        rig.Group.AddTarget(actor);
        World.Update(Frame);
        rig.Group.BlendFrom(AddSource(Vector3.One, Quaternion.Identity, 1.2f), 1f);
        World.Update(Frame);

        CameraTrackComponent track = rig.Entity.GetComponent<CameraTrackComponent>();
        track.Play();
        World.Update(Frame);
        Assert.Equal(new Vector3(10f, 0f, 0f), rig.Position);
        Assert.Equal(0.5f, rig.Camera.FieldOfView);

        track.Stop();
        World.Update(Frame);
        AssertNear(new Vector3(0f, 500f, 0f), rig.Orbit.Target);
    }

    [Fact]
    public void TheWholeMotion_IsTheSame_At30_60And144FramesPerSecond()
    {
        var poses = new List<(Matrix View, float FieldOfView)[]>();
        foreach (int framesPerSecond in new[] { 30, 60, 144 })
        {
            Entity first = AddActor("A", Vector3.Zero, new Vector3(4f, 0f, 0f));
            Entity second = AddActor("B", new Vector3(10f, 0f, 0f), new Vector3(8f, 0f, 0f));
            Entity third = AddActor("C", new Vector3(0f, 0f, 30f));
            Rig rig = AddCamera(group =>
            {
                group.TargetHalfLifeSeconds = 0.1f;
                group.DistanceHalfLifeSeconds = 0.2f;
            });
            rig.Group.AddTarget(first);
            rig.Group.AddTarget(second);
            rig.Group.BlendFrom(AddSource(new Vector3(30f, 10f, 5f), Quaternion.CreateFromAxisAngle(Vector3.Up, 2f), 1.2f), 0.75f);
            World.Update(0f);

            var shown = new List<(Matrix, float)>();
            for (int sixth = 1; sixth <= 12; sixth++)
            {
                if (sixth == 7)
                {
                    rig.Group.AddTarget(third);
                }

                for (int frame = 0; frame < framesPerSecond / 6; frame++)
                {
                    World.Update(1f / framesPerSecond);
                }

                shown.Add((rig.Camera.WorldMatrixNoScale, rig.Camera.FieldOfView));
            }

            poses.Add(shown.ToArray());
            foreach (Entity entity in new[] { first, second, third, rig.Entity })
            {
                entity.Destroy();
            }
        }

        for (int rate = 1; rate < poses.Count; rate++)
        {
            for (int index = 0; index < poses[0].Length; index++)
            {
                AssertNear(poses[0][index].View.Translation, poses[rate][index].View.Translation, 2e-2f);
                AssertNear(poses[0][index].View.Forward, poses[rate][index].View.Forward, 1e-3f);
                Assert.Equal(poses[0][index].FieldOfView, poses[rate][index].FieldOfView, 1e-3f);
            }
        }
    }

    // ---- data

    /// <summary>Loads a component node, with the id every saved component has.</summary>
    private static TargetGroupCameraComponent Load(string json)
    {
        JObject node = JObject.Parse(json);
        node["id"] = Guid.NewGuid().ToString();
        return Assert.IsType<TargetGroupCameraComponent>(ElementFactory.LoadComponent<EntityComponent>(node));
    }

    private static string Json(string fields)
        => $"{{ \"name\": \"Group\", \"type\": \"TargetGroupCameraComponent\"{(fields.Length > 0 ? ", " : "")}{fields} }}";

    [Fact]
    public void WithoutFields_TheDefaultsApply()
    {
        TargetGroupCameraComponent group = Load(Json(""));

        Assert.Empty(group.Targets);
        Assert.Equal(Vector3.Zero, group.TargetOffset);
        Assert.Equal(new Vector2(0.8f, 0.8f), group.FramingSize);
        Assert.Equal(Vector2.Zero, group.ScreenPosition);
        Assert.Equal(1f, group.MinDistance);
        Assert.Equal(1000f, group.MaxDistance);
        Assert.Equal(0.1f, group.TargetHalfLifeSeconds);
        Assert.Equal(0.2f, group.DistanceHalfLifeSeconds);
        Assert.Equal(0.5f, group.MemberBlendSeconds);
    }

    [Fact]
    public void TheExtractOfTheGuide_Loads()
    {
        string guide = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "docs", "engine", "camera-behaviour-components.md"));
        int start = guide.IndexOf("## TargetGroupCameraComponent", StringComparison.Ordinal);
        start = guide.IndexOf("```json", start, StringComparison.Ordinal) + "```json".Length;
        TargetGroupCameraComponent group = Load(guide[start..guide.IndexOf("```", start, StringComparison.Ordinal)]);

        Assert.Equal([new("player_1", 1f), new("player_2", 1f)], group.GetNamedTargets());
        Assert.Equal(Vector3.Up, group.TargetOffset);
        Assert.Equal(5f, group.MinDistance);
        Assert.Equal(50f, group.MaxDistance);
    }

    [Theory]
    [InlineData("\"targets\": 3", "targets")]
    [InlineData("\"targets\": [ 3 ]", "targets[0]")]
    [InlineData("\"targets\": [ { \"radius\": 1 } ]", "entity")]
    [InlineData("\"targets\": [ { \"entity\": \" \" } ]", "entity")]
    [InlineData("\"targets\": [ { \"entity\": \"a\" }, { \"entity\": \"a\" } ]", "targets[1]")]
    [InlineData("\"targets\": [ { \"entity\": \"a\", \"radius\": -1 } ]", "radius")]
    [InlineData("\"target_offset\": { \"x\": \"a\" }", "x")]
    [InlineData("\"target_offset\": 1", "target_offset")]
    [InlineData("\"framing_size\": { \"x\": 0, \"y\": 1 }", "framing_size")]
    [InlineData("\"framing_size\": { \"x\": 1, \"y\": 1.1 }", "framing_size")]
    [InlineData("\"screen_position\": { \"x\": 0.6, \"y\": 0 }", "screen_position")]
    [InlineData("\"min_distance\": 0", "min_distance")]
    [InlineData("\"min_distance\": 5, \"max_distance\": 4", "max_distance")]
    [InlineData("\"max_distance\": \"far\"", "max_distance")]
    [InlineData("\"target_half_life_seconds\": -0.1", "target_half_life_seconds")]
    [InlineData("\"distance_half_life_seconds\": -0.1", "distance_half_life_seconds")]
    [InlineData("\"member_blend_seconds\": -0.1", "member_blend_seconds")]
    public void AnInvalidField_IsRefused_WithTheComponentAndTheField(string fields, string field)
    {
        Exception error = Assert.ThrowsAny<Exception>(() => Load(Json(fields)));
        InvalidDataException invalid = Assert.IsType<InvalidDataException>(error is System.Reflection.TargetInvocationException ? error.InnerException : error);

        Assert.Contains("'Group'", invalid.Message);
        Assert.Contains(field, invalid.Message);
    }

    [Fact]
    public void AValueOutOfItsDomain_GivenByCode_Throws_AndChangesNothing()
    {
        var group = new TargetGroupCameraComponent();

        Assert.Throws<ArgumentOutOfRangeException>(() => group.FramingSize = new Vector2(0f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => group.ScreenPosition = new Vector2(0f, 0.6f));
        Assert.Throws<ArgumentOutOfRangeException>(() => group.TargetOffset = new Vector3(float.NaN, 0f, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => group.MinDistance = 0f);
        Assert.Throws<ArgumentOutOfRangeException>(() => group.MaxDistance = 0.5f);
        Assert.Throws<ArgumentOutOfRangeException>(() => group.TargetHalfLifeSeconds = -1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => group.DistanceHalfLifeSeconds = float.PositiveInfinity);
        Assert.Throws<ArgumentOutOfRangeException>(() => group.AddTarget(new Entity(), -1f));
        Assert.Throws<ArgumentException>(() => group.SetNamedTargets([new("a", 1f), new("a", 1f)]));

        Assert.Equal(new Vector2(0.8f, 0.8f), group.FramingSize);
        Assert.Equal(1f, group.MinDistance);
        Assert.Empty(group.Targets);
    }

    [Fact]
    public void ACopy_KeepsTheSettingsAndTheNames_NotTheEntities()
    {
        AddActor("A", Vector3.Zero);
        Entity given = AddActor("B", Vector3.Zero);
        Rig rig = AddCamera(group =>
        {
            group.SetNamedTargets([new("A", 2f)]);
            group.TargetOffset = Vector3.Up;
            group.SetDistanceRange(3f, 4f);
        });
        rig.Group.AddTarget(given);
        World.Update(Frame);
        Assert.NotNull(rig.Group.Targets[0].Entity);

        TargetGroupCameraComponent copy = rig.Group.Clone();

        CameraGroupTarget target = Assert.Single(copy.Targets);
        Assert.Equal("A", target.EntityName);
        Assert.Equal(2f, target.Radius);
        Assert.Null(target.Entity);
        Assert.Equal(Vector3.Up, copy.TargetOffset);
        Assert.Equal(3f, copy.MinDistance);
        Assert.Equal(4f, copy.MaxDistance);
    }

    [Fact]
    public void PosingFourTargets_AllocatesNothing()
    {
        Rig rig = AddCamera(group =>
        {
            group.SetNamedTargets([new("A", 1f), new("Nobody", 1f)]);
            group.TargetHalfLifeSeconds = 0.1f;
        });
        AddActor("A", Vector3.Zero);
        for (int index = 0; index < 3; index++)
        {
            rig.Group.AddTarget(AddActor("Given" + index, new Vector3(index, 1f, 0f)));
        }

        for (int frame = 0; frame < 5; frame++)
        {
            World.Update(Frame);
            rig.Group.PoseCamera(Frame);
        }

        rig.Group.MemberBlendSeconds = 0.5f;
        rig.Group.BlendFrom(rig.Camera, 0.5f);
        rig.Group.RemoveTarget(rig.Group.Targets[^1].Entity);
        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 100; frame++)
        {
            rig.Group.PoseCamera(Frame);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The root of the repository was not found.");
    }
}
