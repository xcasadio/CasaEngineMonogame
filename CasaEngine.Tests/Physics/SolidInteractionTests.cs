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
