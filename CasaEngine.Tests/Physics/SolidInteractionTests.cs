using System.Reflection;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// <see cref="CasaEngine.Framework.Scene.Solids.SolidRegistry.TryFindInteractionTarget"/> (P9): the interactive solid closest in
/// angle to the heading of an entity, inside a cone, a reach and a vertical window. The mesh is a Z-up rectangle (a = X, b = Y)
/// and a heading h points to (cos h, -sin h). The character has a radius of 1. Targets are placed from the root of the character
/// by an angle and a distance; the expected values are worked out by hand.
/// </summary>
public sealed class SolidInteractionTests
{
    private const float Degrees = MathF.PI / 180f;

    private static WalkMeshCollisionField ZUpRectangle()
    {
        return new WalkMeshCollisionField(WalkMeshAsset.Parse(
            "{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[40,0,0],[40,40,0],[0,40,0]]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10},{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]}",
            "meshes/z-up.walkmesh"));
    }

    private static WalkMeshCollisionField YUpRectangle()
    {
        //  Up axis Y: a = Z, b = X. Counter-clockwise in (a, b): (0,0), (40,0), (40,40), (0,40) -> (x, z) = (0,0), (0,40), (40,40), (40,0).
        return new WalkMeshCollisionField(WalkMeshAsset.Parse(
            "{\"up_axis\":\"y\",\"vertices\":[[0,0,0],[0,0,40],[40,0,40],[40,0,0]]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10},{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]}",
            "meshes/y-up.walkmesh"));
    }

    private static Entity CreateEntity(World world, string name)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!.SetValue(entity, world);
        return entity;
    }

    /// <summary>A character of radius 1 that walked one step along <paramref name="intent"/> and so faces <see cref="CharacterControllerComponent.CurrentHeading"/>.</summary>
    private static Rig CreateRig(WalkMeshCollisionField field, Vector3 start, Vector2 intent, float? solidRadius = null)
    {
        var world = new World { CollisionField = field };
        var entity = CreateEntity(world, "Speaker");
        var controller = new CharacterControllerComponent();
        controller.Settings.Radius = 1f;
        controller.Settings.Height = 2f;
        controller.Settings.MaxHorizontalSpeed = 2f;
        controller.Settings.Acceleration = float.PositiveInfinity;
        entity.AddComponent(controller);
        if (solidRadius.HasValue)
        {
            entity.AddComponent(new SolidCylinderComponent { Radius = solidRadius.Value });
        }

        entity.RootComponent!.Position = start;
        controller.SetMoveIntent(intent);
        controller.Update(0.5f);
        controller.Stop();
        return new Rig(entity, controller, world);
    }

    private static Rig CreateRig(float? solidRadius = null)
    {
        return CreateRig(ZUpRectangle(), new Vector3(10f, 10f, 0f), new Vector2(1f, 0f), solidRadius);
    }

    /// <summary>Places an interactive solid at <paramref name="distance"/> from the character, <paramref name="angle"/> radians clockwise from its heading.</summary>
    private static SolidCylinderComponent AddTarget(
        Rig rig, string name, float angle, float distance, float up = 0f, bool interactive = true, bool isSolid = true)
    {
        var heading = rig.Controller.CurrentHeading + angle;
        var root = rig.Root;
        var position = new Vector3(root.X + distance * MathF.Cos(heading), root.Y - distance * MathF.Sin(heading), root.Z + up);
        var entity = CreateEntity(rig.World, name);
        var solid = new SolidCylinderComponent { Radius = 0.5f, HalfHeight = 1f, IsSolid = isSolid, IsInteractive = interactive };
        entity.AddComponent(solid);
        entity.RootComponent!.Position = position;
        rig.World.Solids.Add(solid);
        return solid;
    }

    [Fact]
    public void Query_ReturnsTheClosestInAngleInTheCone_NotTheNearest()
    {
        var rig = CreateRig();
        AddTarget(rig, "Wide", 20f * Degrees, 1.5f);
        var narrow = AddTarget(rig, "Narrow", 10f * Degrees, 2.5f);
        AddTarget(rig, "Outside the cone", -35f * Degrees, 1f);

        var found = rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out var target);

        Assert.True(found);
        Assert.Same(narrow.Owner, target);
    }

    [Fact]
    public void Query_AnglesAreTakenOnBothSidesOfTheHeading()
    {
        var rig = CreateRig();
        AddTarget(rig, "Left", 12f * Degrees, 2f);
        var right = AddTarget(rig, "Right", -4f * Degrees, 2f);

        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out var target));
        Assert.Same(right.Owner, target);
    }

    [Theory]
    [InlineData(2.9f, true)]
    [InlineData(3.9f, true)]
    [InlineData(4.0f, false)]
    [InlineData(4.1f, false)]
    public void Query_ReachIsTheRangePlusTheRadiusOfTheCharacter_BoundExcluded(float distance, bool found)
    {
        //  Range 3 plus the radius of the character (1): under 4.
        var rig = CreateRig();
        AddTarget(rig, "Target", 0f, distance);

        Assert.Equal(found, rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out var target));
        Assert.Equal(found, target != null);
    }

    [Theory]
    [InlineData(2.1f, true)]
    [InlineData(2.9f, true)]
    [InlineData(3.1f, false)]
    public void Query_UsesTheRadiusOfTheSolidOfTheCharacter_WhenItHasOne(float distance, bool found)
    {
        //  Solid radius 2, range 1: reach 3 (the radius of the controller, 1, would give 2).
        var rig = CreateRig(solidRadius: 2f);
        AddTarget(rig, "Target", 0f, distance);

        Assert.Equal(found, rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 1f, 30f * Degrees, 1f, out _));
    }

    [Theory]
    [InlineData(29f, true)]
    [InlineData(-29f, true)]
    [InlineData(31f, false)]
    [InlineData(-31f, false)]
    [InlineData(90f, false)]
    [InlineData(180f, false)]
    public void Query_OutsideTheConeIsNotFound(float angleDegrees, bool found)
    {
        var rig = CreateRig();
        AddTarget(rig, "Target", angleDegrees * Degrees, 2f);

        Assert.Equal(found, rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out _));
    }

    [Fact]
    public void Query_AFullTurnCone_FindsATargetBehind()
    {
        var rig = CreateRig();
        var behind = AddTarget(rig, "Behind", 180f * Degrees, 2f);

        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, MathF.PI, 1f, out var target));
        Assert.Same(behind.Owner, target);
    }

    [Theory]
    [InlineData(0.9f, true)]
    [InlineData(1f, true)]
    [InlineData(1.1f, false)]
    [InlineData(-0.9f, true)]
    [InlineData(-1f, true)]
    [InlineData(-1.1f, false)]
    public void Query_VerticalGapIsTheUpDistanceBetweenTheRoots_BoundIncluded(float up, bool found)
    {
        var rig = CreateRig();
        AddTarget(rig, "Target", 0f, 2f, up);

        Assert.Equal(found, rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out _));
    }

    [Fact]
    public void Query_IgnoresSolidsThatAreNotInteractive_AndTheCharacterItself()
    {
        var rig = CreateRig();
        AddTarget(rig, "Plain wall", 0f, 1.5f, interactive: false);
        var own = new SolidCylinderComponent { IsInteractive = true };
        rig.Pawn.AddComponent(own);
        rig.World.Solids.Add(own);
        var far = AddTarget(rig, "Far", 5f * Degrees, 3f);

        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out var target));
        Assert.Same(far.Owner, target);
    }

    [Fact]
    public void Query_AnInteractiveSolidThatIsNotSolid_CanBeFound()
    {
        var rig = CreateRig();
        var ghost = AddTarget(rig, "Ghost", 0f, 2f, isSolid: false);

        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out var target));
        Assert.Same(ghost.Owner, target);
    }

    [Fact]
    public void Query_TwoTargetsAtTheSameAngle_ReturnsTheFirstInTheRegistry()
    {
        var rig = CreateRig();
        var first = AddTarget(rig, "First", 10f * Degrees, 3f);
        AddTarget(rig, "Second", 10f * Degrees, 1.5f);

        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out var target));
        Assert.Same(first.Owner, target);
    }

    [Fact]
    public void Query_ATargetOnTheCharacter_CountsAsStraightAhead()
    {
        var rig = CreateRig();
        AddTarget(rig, "Ahead", 1f * Degrees, 2f);
        var onTop = AddTarget(rig, "On top", 0f, 0f);

        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out var target));
        Assert.Same(onTop.Owner, target);
    }

    [Fact]
    public void Query_FollowsTheHeadingOfTheCharacter()
    {
        //  The same character, after it turned to face the opposite way: the target that was behind is now ahead.
        var rig = CreateRig();
        var behind = AddTarget(rig, "Behind", 180f * Degrees, 2f);
        Assert.False(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out _));

        rig.Controller.SetMoveIntent(new Vector2(-1f, 0f));
        rig.Controller.Update(0.01f);
        rig.Controller.Stop();

        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out var target));
        Assert.Same(behind.Owner, target);
    }

    [Fact]
    public void Query_OnAYUpWalkMesh_UsesTheHorizontalAxesOfTheMesh()
    {
        //  Up axis Y: a = Z, b = X; the heading h points to Z cos h - X sin h and the vertical window is on Y.
        var rig = CreateRig(YUpRectangle(), new Vector3(10f, 0f, 10f), new Vector2(1f, 0f));
        var heading = rig.Controller.CurrentHeading;
        var root = rig.Root;

        Entity Place(string name, float angle, float distance, float up)
        {
            var entity = CreateEntity(rig.World, name);
            var solid = new SolidCylinderComponent { IsInteractive = true };
            entity.AddComponent(solid);
            entity.RootComponent!.Position = new Vector3(
                root.X - distance * MathF.Sin(heading + angle), root.Y + up, root.Z + distance * MathF.Cos(heading + angle));
            rig.World.Solids.Add(solid);
            return entity;
        }

        Place("Out of the cone", 60f * Degrees, 2f, 0f);
        Place("Too high", 0f, 2f, 3f);
        var ahead = Place("Ahead", 10f * Degrees, 2f, 0.5f);

        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out var target));
        Assert.Same(ahead, target);
    }

    [Fact]
    public void Query_WithoutAWalkMeshOrAController_FindsNothing()
    {
        var rig = CreateRig();
        AddTarget(rig, "Target", 0f, 2f);
        var bare = CreateEntity(rig.World, "Bare");
        bare.RootComponent!.Position = rig.Root;

        Assert.False(rig.World.Solids.TryFindInteractionTarget(bare, 3f, 30f * Degrees, 1f, out var none));
        Assert.Null(none);

        rig.World.CollisionField = null;
        Assert.False(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out none));
        Assert.Null(none);
    }

    [Fact]
    public void Query_RefusesInvalidArguments()
    {
        var rig = CreateRig();
        var solids = rig.World.Solids;

        Assert.Throws<ArgumentNullException>(() => solids.TryFindInteractionTarget(null!, 1f, 1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(rig.Pawn, -1f, 1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(rig.Pawn, float.NaN, 1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(rig.Pawn, 1f, -0.1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(rig.Pawn, 1f, 3.2f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(rig.Pawn, 1f, 1f, -1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(rig.Pawn, 1f, 1f, float.PositiveInfinity, out _));
    }

    [Fact]
    public void Query_DoesNotAllocate()
    {
        var rig = CreateRig();
        for (var i = 0; i < 20; i++)
        {
            AddTarget(rig, "Target" + i, (i - 10) * 3f * Degrees, 1f + i * 0.1f);
        }

        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out _));
        var before = GC.GetAllocatedBytesForCurrentThread();
        var found = 0;
        for (var i = 0; i < 1000; i++)
        {
            if (rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out _))
            {
                found++;
            }
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(1000, found);
    }

    [Fact]
    public void Facing_FindsTheTargetAheadOfTheGivenDirection_InAWorldWithNoField()
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        var east = AddSolidAt(world, "East", new Vector3(3f, 0f, 0f));
        var north = AddSolidAt(world, "North", new Vector3(0f, 3f, 0f));

        Assert.True(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 5f, 30f * Degrees, 1f, out var ahead));
        Assert.Same(east, ahead);
        Assert.True(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitY, Vector3.UnitZ, 5f, 30f * Degrees, 1f, out var other));
        Assert.Same(north, other);
        Assert.False(world.Solids.TryFindInteractionTarget(speaker, -Vector3.UnitX, Vector3.UnitZ, 5f, 30f * Degrees, 1f, out var none));
        Assert.Null(none);
    }

    [Fact]
    public void Facing_WorksInAWorldWithAFieldOfTriangles()
    {
        var world = new World { CollisionField = new TriangleMeshCollisionField(TriangleMesh()) };
        var speaker = CreateEntity(world, "Speaker");
        var east = AddSolidAt(world, "East", new Vector3(3f, 0f, 0f));
        var north = AddSolidAt(world, "North", new Vector3(0f, 3f, 0f));

        Assert.True(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 5f, 30f * Degrees, 1f, out var a));
        Assert.Same(east, a);
        Assert.True(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitY, Vector3.UnitZ, 5f, 30f * Degrees, 1f, out var b));
        Assert.Same(north, b);
    }

    [Fact]
    public void Facing_UpAxisY_UsesTheXZPlane_AndTheVerticalGapAlongY()
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        var east = AddSolidAt(world, "East", new Vector3(3f, 0f, 0f));
        var south = AddSolidAt(world, "South", new Vector3(0f, 0f, 3f));
        var high = AddSolidAt(world, "High", new Vector3(-3f, 5f, 0f));

        Assert.True(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitZ, Vector3.UnitY, 5f, 30f * Degrees, 1f, out var a));
        Assert.Same(south, a);
        Assert.True(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitY, 5f, 30f * Degrees, 1f, out var b));
        Assert.Same(east, b);
        //  High is 5 above: out of a gap of 1, in a gap of 5 (bound included), whatever its place in the XZ plane.
        Assert.False(world.Solids.TryFindInteractionTarget(speaker, -Vector3.UnitX, Vector3.UnitY, 5f, 30f * Degrees, 1f, out _));
        Assert.True(world.Solids.TryFindInteractionTarget(speaker, -Vector3.UnitX, Vector3.UnitY, 5f, 30f * Degrees, 5f, out var c));
        Assert.Same(high, c);
    }

    [Fact]
    public void Facing_UpAxisZ_TheVerticalGapBoundIsIncluded()
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        speaker.RootComponent!.Position = new Vector3(0f, 0f, 2f);
        var target = AddSolidAt(world, "Target", new Vector3(3f, 0f, 4f));

        Assert.True(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 5f, 30f * Degrees, 2f, out var found));
        Assert.Same(target, found);
        Assert.False(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 5f, 30f * Degrees, 1.99f, out _));
    }

    [Fact]
    public void Facing_ANonHorizontalFacingIsProjected_AndTheUpAxisIsNormalized()
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        var east = AddSolidAt(world, "East", new Vector3(3f, 0f, 0f));

        Assert.True(world.Solids.TryFindInteractionTarget(speaker, new Vector3(2f, 0f, 9f), new Vector3(0f, 0f, 10f), 5f, 10f * Degrees, 1f, out var a));
        Assert.Same(east, a);
        Assert.True(world.Solids.TryFindInteractionTarget(speaker, new Vector3(0.001f, 0f, -1f) + Vector3.UnitX, Vector3.UnitZ, 5f, 10f * Degrees, 1f, out var b));
        Assert.Same(east, b);
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(0f, 0f, 1f)]
    [InlineData(0f, 0f, -4f)]
    public void Facing_WithNoHorizontalDirection_FindsNothing(float x, float y, float z)
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        AddSolidAt(world, "Near", new Vector3(1f, 0f, 0f));

        Assert.False(world.Solids.TryFindInteractionTarget(speaker, new Vector3(x, y, z), Vector3.UnitZ, 5f, MathF.PI, 1f, out var target));
        Assert.Null(target);
    }

    [Fact]
    public void Facing_TheConeIsAroundTheFacing_ClosestInAngleWins_TiesGoToTheRegistryOrder()
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        AddSolidAtAngle(world, "Wide", 20f * Degrees, 2f);
        var narrow = AddSolidAtAngle(world, "Narrow", -8f * Degrees, 3f);
        AddSolidAtAngle(world, "Outside", 35f * Degrees, 1f);

        Assert.True(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 5f, 30f * Degrees, 1f, out var found));
        Assert.Same(narrow, found);

        //  Two at the same angle (on either side of the facing): the first added.
        var tied = new World();
        var tiedSpeaker = CreateEntity(tied, "Speaker");
        var first = AddSolidAtAngle(tied, "First", 10f * Degrees, 2f);
        AddSolidAtAngle(tied, "Second", -10f * Degrees, 2f);
        Assert.True(tied.Solids.TryFindInteractionTarget(tiedSpeaker, Vector3.UnitX, Vector3.UnitZ, 5f, 30f * Degrees, 1f, out var tie));
        Assert.Same(first, tie);
    }

    [Fact]
    public void Facing_ACandidateOnTheEntityCountsAsStraightAhead_AndTheEntityItselfIsExcluded()
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        speaker.AddComponent(new SolidCylinderComponent { Radius = 0.5f, HalfHeight = 1f, IsInteractive = true });
        world.Solids.Add(speaker.GetComponent<SolidCylinderComponent>()!);
        var stacked = AddSolidAt(world, "Stacked", Vector3.Zero);

        Assert.True(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 1f, 1f * Degrees, 1f, out var found));
        Assert.Same(stacked, found);
    }

    [Fact]
    public void Facing_NonInteractiveSolidsAreIgnored()
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        AddSolidAt(world, "Plain", new Vector3(2f, 0f, 0f), interactive: false);

        Assert.False(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 5f, 30f * Degrees, 1f, out _));
    }

    [Theory]
    [InlineData(2.9f, true)]
    [InlineData(3.0f, false)]
    [InlineData(3.1f, false)]
    public void Facing_ReachIsTheRangePlusTheRadius_BoundExcluded_WithNoComponentTheRadiusIsZero(float distance, bool found)
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        AddSolidAt(world, "Target", new Vector3(distance, 0f, 0f));

        Assert.Equal(found, world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 3f, 30f * Degrees, 1f, out _));
    }

    [Theory]
    [InlineData(2.9f, true)]
    [InlineData(3.1f, false)]
    public void Facing_TheRadiusIsTheOneOfTheSolidOfTheEntity_ElseTheOneOfItsController(float distance, bool found)
    {
        //  Solid radius 2, range 1: reach 3.
        var withSolid = new World();
        var solidSpeaker = CreateEntity(withSolid, "Speaker");
        solidSpeaker.AddComponent(new SolidCylinderComponent { Radius = 2f });
        AddSolidAt(withSolid, "Target", new Vector3(distance, 0f, 0f));
        Assert.Equal(found, withSolid.Solids.TryFindInteractionTarget(solidSpeaker, Vector3.UnitX, Vector3.UnitZ, 1f, 30f * Degrees, 1f, out _));

        //  Controller radius 2 and no solid: the same reach. (Radius 2 needs a height of 4.)
        var withController = new World();
        var controllerSpeaker = CreateEntity(withController, "Speaker");
        var controller = new CharacterControllerComponent();
        controller.Settings.Radius = 2f;
        controller.Settings.Height = 4f;
        controllerSpeaker.AddComponent(controller);
        AddSolidAt(withController, "Target", new Vector3(distance, 0f, 0f));
        Assert.Equal(found, withController.Solids.TryFindInteractionTarget(controllerSpeaker, Vector3.UnitX, Vector3.UnitZ, 1f, 30f * Degrees, 1f, out _));
    }

    [Fact]
    public void Facing_AnEntityWithoutARootFindsNothing_AndInvalidArgumentsAreRefused()
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        AddSolidAt(world, "Target", new Vector3(1f, 0f, 0f));
        var solids = world.Solids;

        Assert.False(solids.TryFindInteractionTarget(new Entity { Name = "Rootless" }, Vector3.UnitX, Vector3.UnitZ, 5f, 1f, 1f, out _));
        Assert.Throws<ArgumentNullException>(() => solids.TryFindInteractionTarget(null!, Vector3.UnitX, Vector3.UnitZ, 5f, 1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.Zero, 5f, 1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(speaker, Vector3.UnitX, new Vector3(0f, float.NaN, 1f), 5f, 1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(speaker, Vector3.UnitX, new Vector3(0f, 0f, float.PositiveInfinity), 5f, 1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(speaker, new Vector3(float.NaN, 0f, 0f), Vector3.UnitZ, 5f, 1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, -1f, 1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, float.NaN, 1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 5f, 3.2f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 5f, -0.1f, 1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 5f, 1f, -1f, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 5f, 1f, float.PositiveInfinity, out _));
    }

    [Fact]
    public void Facing_OnAWalkMeshGivesTheResultOfTheHeadingOverload_ForTheSameDirection()
    {
        var rig = CreateRig();
        AddTarget(rig, "Wide", 20f * Degrees, 1.5f);
        AddTarget(rig, "Narrow", 10f * Degrees, 2.5f);
        AddTarget(rig, "Outside the cone", -35f * Degrees, 1f);
        var heading = rig.Controller.CurrentHeading;
        //  On this Z-up mesh a heading h points to (cos h, -sin h).
        var facing = new Vector3(MathF.Cos(heading), -MathF.Sin(heading), 0f);

        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, 3f, 30f * Degrees, 1f, out var byHeading));
        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, facing, Vector3.UnitZ, 3f, 30f * Degrees, 1f, out var byFacing));
        Assert.Same(byHeading, byFacing);

        //  A direction of its own: toward the "Outside the cone" solid, the other overload finds nothing there.
        var other = new Vector3(MathF.Cos(heading - 35f * Degrees), -MathF.Sin(heading - 35f * Degrees), 0f);
        Assert.True(rig.World.Solids.TryFindInteractionTarget(rig.Pawn, other, Vector3.UnitZ, 3f, 5f * Degrees, 1f, out var elsewhere));
        Assert.Equal("Outside the cone", elsewhere.Name);
    }

    [Fact]
    public void Facing_DoesNotAllocate()
    {
        var world = new World();
        var speaker = CreateEntity(world, "Speaker");
        for (var i = 0; i < 20; i++)
        {
            AddSolidAtAngle(world, "Target" + i, (i - 10) * 3f * Degrees, 1f + i * 0.1f);
        }

        Assert.True(world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 3f, 30f * Degrees, 1f, out _));
        var before = GC.GetAllocatedBytesForCurrentThread();
        var found = 0;
        for (var i = 0; i < 1000; i++)
        {
            if (world.Solids.TryFindInteractionTarget(speaker, Vector3.UnitX, Vector3.UnitZ, 3f, 30f * Degrees, 1f, out _))
            {
                found++;
            }
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(1000, found);
    }

    private static Entity AddSolidAt(World world, string name, Vector3 position, bool interactive = true)
    {
        var entity = CreateEntity(world, name);
        var solid = new SolidCylinderComponent { Radius = 0.5f, HalfHeight = 1f, IsInteractive = interactive };
        entity.AddComponent(solid);
        entity.RootComponent!.Position = position;
        world.Solids.Add(solid);
        return entity;
    }

    /// <summary>A solid at <paramref name="distance"/> from the origin, <paramref name="angle"/> radians from +X toward +Y (counter-clockwise seen from +Z).</summary>
    private static Entity AddSolidAtAngle(World world, string name, float angle, float distance)
        => AddSolidAt(world, name, new Vector3(distance * MathF.Cos(angle), distance * MathF.Sin(angle), 0f));

    private static CollisionTriangleMesh TriangleMesh()
    {
        var vertices = new List<Vector3> { new(-10f, -10f, 0f), new(10f, -10f, 0f), new(10f, 10f, 0f), new(-10f, 10f, 0f) };
        var triangles = new[] { new CollisionMeshTriangle(0, 1, 2), new CollisionMeshTriangle(0, 2, 3) };
        return new CollisionTriangleMesh(vertices, CollisionTriangleMeshNeighbours.Compute(vertices, triangles, Vector3.UnitZ), Vector3.UnitZ);
    }

    [Fact]
    public void IsInteractive_IsFalseByDefault_AndSurvivesJsonAndClone()
    {
        Assert.False(new SolidCylinderComponent().IsInteractive);

        var entity = new Entity { Name = "Talkable" };
        entity.AddComponent(new SolidCylinderComponent { IsInteractive = true });
        var node = new JObject();
        CasaEngine.EditorServices.EditorEntityJsonSerializer.SaveEntity(entity, node);
        Assert.Contains("is_interactive", node.ToString());

        var loaded = new Entity();
        loaded.Load(node);

        var component = Assert.IsType<SolidCylinderComponent>(loaded.GetComponent<SolidCylinderComponent>());
        Assert.True(component.IsInteractive);
        Assert.True(component.Clone().IsInteractive);
    }

    [Fact]
    public void DrawDebug_DrawsAnInteractiveSolidInItsOwnColor()
    {
        var rig = CreateRig();
        AddTarget(rig, "Plain", 0f, 2f, interactive: false);
        AddTarget(rig, "Talkable", 0f, 3f);
        var drawer = new RecordingDrawer();

        rig.World.Solids.DrawDebug(drawer, 2);

        var perSolid = 2 * 24 + 4;
        Assert.Equal(2 * perSolid, drawer.Lines.Count);
        Assert.NotEqual(drawer.Lines[0].Color, drawer.Lines[perSolid].Color);
        Assert.All(drawer.Lines.Skip(perSolid), line => Assert.Equal(drawer.Lines[perSolid].Color, line.Color));
    }

    private sealed class Rig
    {
        public Rig(Entity pawn, CharacterControllerComponent controller, World world)
        {
            Pawn = pawn;
            Controller = controller;
            World = world;
        }

        public Entity Pawn { get; }

        public CharacterControllerComponent Controller { get; }

        public World World { get; }

        public Vector3 Root => Pawn.RootComponent!.Position;
    }

    private sealed class RecordingDrawer : IPhysicsDebugDrawer
    {
        public List<(Vector3 From, Vector3 To, Color Color)> Lines { get; } = [];

        public PhysicsDebugDrawModes DebugMode { get; set; }

        public void Draw3dText(ref Vector3 location, string textString)
        {
        }

        public void DrawContactPoint(ref Vector3 pointOnB, ref Vector3 normalOnB, float distance, int lifeTime, Color color)
        {
        }

        public void DrawLine(ref Vector3 from, ref Vector3 to, Color color) => Lines.Add((from, to, color));

        public void ReportErrorWarning(string warningString)
        {
        }
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
