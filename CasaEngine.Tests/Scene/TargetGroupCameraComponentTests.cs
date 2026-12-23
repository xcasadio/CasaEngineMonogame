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

    private void Add(Entity entity) => World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);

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

        var group = new TargetGroupCameraComponent { TargetHalfLifeSeconds = 0f, DistanceHalfLifeSeconds = 0f };
        setup?.Invoke(group);
        entity.AddComponent(group);
        Add(entity);
        _rig.Harness.Game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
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
        _rig.Harness.Game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;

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
