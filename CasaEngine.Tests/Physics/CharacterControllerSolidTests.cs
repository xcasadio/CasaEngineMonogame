using System.Globalization;
using System.Reflection;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Solids;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Solid cylinders and the walk mesh mode of <see cref="CharacterControllerComponent"/> (P9): the registry of the world is
/// consulted, after the obstacle probe of the game, at the position of each probe of a deflection pass. The walk meshes are Z-up
/// rectangles (a = X, b = Y); a character has a radius of 1, a step of 1 (speed 2 for 0.5 s) and a probe angle of 90 degrees
/// and a deflect step of 11.25 degrees (pi / 16): from (5, 5) to the east the probes are at c + (0, -1) ("plus"), c + (0, 1)
/// ("minus") and c + (1, 0) (front), with c = (6, 5). With the default average rule and a mover of radius 1, a solid of radius r
/// is touched by a probe closer than (1 + r) / 2 to its centre. The expected values are worked out by hand.
/// </summary>
public sealed class CharacterControllerSolidTests
{
    private const float Tolerance = 1e-4f;
    private const float Step = 0.5f;
    private const float Deflect = MathF.PI / 16f;

    private static WalkMeshCollisionField Rectangle(float minX, float minY, float maxX, float maxY)
    {
        string F(float v) => v.ToString(CultureInfo.InvariantCulture);
        var json =
            "{\"up_axis\":\"z\",\"vertices\":[" +
            $"[{F(minX)},{F(minY)},0],[{F(maxX)},{F(minY)},0],[{F(maxX)},{F(maxY)},0],[{F(minX)},{F(maxY)},0]]," +
            "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]}";
        return new WalkMeshCollisionField(WalkMeshAsset.Parse(json, "meshes/rectangle.walkmesh"));
    }

    private static Rig CreateRig(
        Vector3 position, Action<CharacterControllerSettings> configure = null, IMovementObstacleProbe probe = null,
        WalkMeshCollisionField field = null)
    {
        var world = new World { CollisionField = field ?? Rectangle(0f, 0f, 20f, 10f), MovementObstacleProbe = probe };
        var entity = new Entity { Name = "Mover", RootComponent = new TestSceneComponent() };
        typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!.SetValue(entity, world);

        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.Radius = 1f;
        settings.Height = 2f;
        settings.MaxHorizontalSpeed = 2f;
        settings.Acceleration = float.PositiveInfinity;
        settings.ProbeAngle = MathF.PI / 2f;
        settings.DeflectStep = Deflect;
        configure?.Invoke(settings);
        entity.AddComponent(controller);
        entity.RootComponent!.Position = position;
        return new Rig(entity, controller, world);
    }

    private static SolidCylinderComponent AddSolid(
        Rig rig, string name, Vector3 position, float radius = 1f, float halfHeight = 1f, bool isSolid = true)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        var solid = new SolidCylinderComponent { Radius = radius, HalfHeight = halfHeight, IsSolid = isSolid };
        entity.AddComponent(solid);
        entity.RootComponent!.Position = position;
        rig.World.Solids.Add(solid);
        return solid;
    }

    private static Vector2 Intent(float heading) => new(MathF.Cos(heading), MathF.Sin(heading));

    private static void AssertPosition(Rig rig, float x, float y, float z)
    {
        Assert.Equal(x, rig.Root.X, Tolerance);
        Assert.Equal(y, rig.Root.Y, Tolerance);
        Assert.Equal(z, rig.Root.Z, Tolerance);
    }

    // Contact

    [Fact]
    public void Solid_UnderTheFrontProbe_IsTouched_AndReported()
    {
        //  Solid of radius 1 at (7.5, 5): the front probe (7, 5) is 0.5 from it, under the reach (1 + 1) / 2 = 1; the side
        //  probes (6, 4) and (6, 6) are sqrt(1.5^2 + 1) away. Single pass: the front obstacle turns the heading by -pi/16 and the
        //  step is refused.
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        var solid = AddSolid(rig, "Solid", new Vector3(7.5f, 5f, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(-Deflect, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f, 5f, 0f);
        Assert.Single(rig.Controller.LastContact.WalkMeshObstacles);
        Assert.Same(solid.Owner, rig.Controller.LastContact.WalkMeshObstacles[0]);
    }

    [Fact]
    public void Solid_OutOfReach_IsNotTouched()
    {
        //  0.2 further: 1.2 from the front probe, over the reach of 1.
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        AddSolid(rig, "Solid", new Vector3(8.2f, 5f, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(0f, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 6f, 5f, 0f);
        Assert.Empty(rig.Controller.LastContact.WalkMeshObstacles);
    }

    [Theory]
    [InlineData(2f, 2.5f, true)]
    [InlineData(2f, 2f, true)]
    [InlineData(2f, 1.5f, false)]
    [InlineData(-2f, 2.5f, true)]
    [InlineData(0f, 0f, true)]
    public void Solid_VerticalWindow_IsTheHalfHeightAroundTheRoot(float solidHeight, float halfHeight, bool touched)
    {
        //  The probe is at the height of the plane (0); the solid is centred solidHeight above it.
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        AddSolid(rig, "Solid", new Vector3(7.5f, 5f, solidHeight), halfHeight: halfHeight);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(touched ? 1 : 0, rig.Controller.LastContact.WalkMeshObstacles.Count);
        AssertPosition(rig, touched ? 5f : 6f, 5f, 0f);
    }

    [Fact]
    public void Solid_WithIsSolidFalse_BlocksNobody()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        AddSolid(rig, "Solid", new Vector3(7.5f, 5f, 0f), isSolid: false);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        AssertPosition(rig, 6f, 5f, 0f);
        Assert.Empty(rig.Controller.LastContact.WalkMeshObstacles);
        Assert.Equal(1, rig.World.Solids.Count);
    }

    [Fact]
    public void RadiusRule_Sum_WidensTheReach()
    {
        //  Solid of radius 1 at (8.2, 5): 1.2 from the front probe. Average reach 1: free. Sum reach 2: touched.
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        AddSolid(rig, "Solid", new Vector3(8.2f, 5f, 0f));
        rig.World.Solids.RadiusRule = SolidRadiusRule.Sum;
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(-Deflect, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f, 5f, 0f);
        Assert.Single(rig.Controller.LastContact.WalkMeshObstacles);
    }

    [Fact]
    public void MoverRadius_IsTheRadiusOfItsOwnSolid_ElseTheControllerRadius()
    {
        //  Solid of radius 0.4 at (7.5, 5), 0.5 from the front probe. With the controller radius (1) the reach is
        //  (1 + 0.4) / 2 = 0.7: touched. With an own solid of radius 0.2 it is (0.2 + 0.4) / 2 = 0.3: free.
        var withoutOwnSolid = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        AddSolid(withoutOwnSolid, "Solid", new Vector3(7.5f, 5f, 0f), radius: 0.4f);
        withoutOwnSolid.Controller.SetMoveIntent(Intent(0f));
        withoutOwnSolid.Controller.Update(Step);
        Assert.Single(withoutOwnSolid.Controller.LastContact.WalkMeshObstacles);

        var withOwnSolid = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        AddSolid(withOwnSolid, "Solid", new Vector3(7.5f, 5f, 0f), radius: 0.4f);
        withOwnSolid.Pawn.AddComponent(new SolidCylinderComponent { Radius = 0.2f });
        withOwnSolid.Controller.SetMoveIntent(Intent(0f));
        withOwnSolid.Controller.Update(Step);

        Assert.Empty(withOwnSolid.Controller.LastContact.WalkMeshObstacles);
        AssertPosition(withOwnSolid, 6f, 5f, 0f);
    }

    [Fact]
    public void TheSolidOfTheMover_NeverBlocksItself()
    {
        //  The own solid is huge and registered: the probes are all inside it, and the step goes through.
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        var own = new SolidCylinderComponent { Radius = 5f, HalfHeight = 5f };
        rig.Pawn.AddComponent(own);
        rig.World.Solids.Add(own);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        AssertPosition(rig, 6f, 5f, 0f);
        Assert.Empty(rig.Controller.LastContact.WalkMeshObstacles);
    }

    [Theory]
    [InlineData(3.6f, -1)]
    [InlineData(6.4f, 1)]
    public void Solid_IsMeasuredFromEachProbeOnItsOwn(float solidY, int expectedTurn)
    {
        //  Solid of radius 1 at (6, 3.6): the plus probe (6, 4) is 0.4 away, the front probe (7, 5) 1.7 and the minus probe 2.4:
        //  only the plus probe touches, the heading turns by -pi/16 (away from the plus side). At (6, 6.4) it is the minus
        //  probe: +pi/16.
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        AddSolid(rig, "Solid", new Vector3(6f, solidY, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(expectedTurn * Deflect, rig.Controller.CurrentHeading, Tolerance);
        Assert.Single(rig.Controller.LastContact.WalkMeshObstacles);
    }

    [Fact]
    public void Solids_TouchedInOneStep_AreListedInTheOrderOfTheFirstContact_NotOfTheRegistry()
    {
        //  A (registered first) touches the front probe, B the minus probe. A pass tests the plus, the minus then the front
        //  probe: B comes first.
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        var a = AddSolid(rig, "A", new Vector3(7.5f, 5f, 0f));
        var b = AddSolid(rig, "B", new Vector3(6f, 6.4f, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        var touched = rig.Controller.LastContact.WalkMeshObstacles;
        Assert.Equal(2, touched.Count);
        Assert.Same(b.Owner, touched[0]);
        Assert.Same(a.Owner, touched[1]);
    }

    [Fact]
    public void Solids_TouchedByTheSameProbe_KeepTheOrderOfTheRegistry()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        var first = AddSolid(rig, "First", new Vector3(7.5f, 5f, 0f));
        var second = AddSolid(rig, "Second", new Vector3(7.5f, 5.3f, 0f));
        var third = AddSolid(rig, "Third", new Vector3(7.3f, 4.8f, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        var touched = rig.Controller.LastContact.WalkMeshObstacles;
        Assert.Equal(3, touched.Count);
        Assert.Same(first.Owner, touched[0]);
        Assert.Same(second.Owner, touched[1]);
        Assert.Same(third.Owner, touched[2]);
    }

    [Fact]
    public void Solid_TouchedByManyPasses_IsListedOnce()
    {
        //  Sixteen passes: the heading turns until the step is free; the solid stays on the front probe for several passes.
        var rig = CreateRig(new Vector3(5f, 5f, 0f));
        AddSolid(rig, "Solid", new Vector3(7.5f, 5f, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Single(rig.Controller.LastContact.WalkMeshObstacles);
        Assert.True(rig.Controller.CurrentHeading < -Deflect);
        Assert.NotEqual(5f, rig.Root.X, Tolerance);
    }

    [Fact]
    public void FrontSolid_BehindAFrontWall_IsNotCounted()
    {
        //  East wall at x = 6.5: the front probe (7, 5) is outside the mesh, on a wall. A solid at (7.5, 5) under it is not
        //  counted: a front obstacle counts only when the front is not a wall.
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1, field: Rectangle(0f, 0f, 6.5f, 10f));
        AddSolid(rig, "Solid", new Vector3(7.5f, 5f, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Empty(rig.Controller.LastContact.WalkMeshObstacles);
        Assert.Equal(-Deflect, rig.Controller.CurrentHeading, Tolerance);
    }

    [Fact]
    public void ObstacleContactStops_AppliesToSolids()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.ObstacleContactStops = true);
        AddSolid(rig, "Solid", new Vector3(6f, 6.4f, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(0f, rig.Controller.CurrentHeading, Tolerance);
        AssertPosition(rig, 5f, 5f, 0f);
    }

    [Fact]
    public void WalkMeshObstacles_IsEmptyWithoutAStep_AndAfterAFreeStep()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        AddSolid(rig, "Solid", new Vector3(7.5f, 5f, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));
        rig.Controller.Update(Step);
        Assert.Single(rig.Controller.LastContact.WalkMeshObstacles);

        rig.Controller.SetMoveIntent(Vector2.Zero);
        rig.Controller.Update(Step);
        Assert.Empty(rig.Controller.LastContact.WalkMeshObstacles);

        rig.Controller.SetMoveIntent(Intent(MathF.PI));
        rig.Controller.Update(Step);
        Assert.Empty(rig.Controller.LastContact.WalkMeshObstacles);
        AssertPosition(rig, 4f, 5f, 0f);
    }

    // Pushed

    [Fact]
    public void Pushed_IsRaisedOncePerStepOnEachTouchedSolid_InOrder_OnlyWithRaisesPushOnContact()
    {
        var log = new List<string>();
        var raising = CreateRig(new Vector3(5f, 5f, 0f), s => s.RaisesPushOnContact = true);
        Hook(raising, AddSolid(raising, "A", new Vector3(7.5f, 5f, 0f)), log);
        Hook(raising, AddSolid(raising, "B", new Vector3(6f, 6.4f, 0f)), log);
        raising.Controller.SetMoveIntent(Intent(0f));

        //  Sixteen passes touch both solids several times, and each gets one event, B (minus probe, first pass) before A.
        raising.Controller.Update(Step);
        Assert.Equal(["B<-Mover", "A<-Mover"], log);

        //  Back at the start, the next step gives the same events again: one per solid per step.
        log.Clear();
        raising.Controller.Teleport(new Vector3(5f, 5f, 0f));
        raising.Controller.SetMoveIntent(Intent(0f));
        raising.Controller.Update(Step);
        Assert.Equal(["B<-Mover", "A<-Mover"], log);

        var silent = CreateRig(new Vector3(5f, 5f, 0f));
        Hook(silent, AddSolid(silent, "A", new Vector3(7.5f, 5f, 0f)), log);
        silent.Controller.SetMoveIntent(Intent(0f));
        log.Clear();
        silent.Controller.Update(Step);
        Assert.Empty(log);
        Assert.Single(silent.Controller.LastContact.WalkMeshObstacles);
    }

    [Fact]
    public void Pushed_IsNotRaisedWhenNothingIsTouched()
    {
        var log = new List<string>();
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.RaisesPushOnContact = true);
        Hook(rig, AddSolid(rig, "Far", new Vector3(15f, 5f, 0f)), log);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Empty(log);
    }

    private static void Hook(Rig rig, SolidCylinderComponent solid, List<string> log)
    {
        solid.Pushed += (pushed, pusher) =>
        {
            Assert.Same(solid, pushed);
            log.Add($"{pushed.Owner!.Name}<-{pusher.Name}");
        };
    }

    // The probe of the game and the registry

    [Fact]
    public void GameProbe_IsAskedFirst_ThenTheRegistry_AndBothFillTheReport()
    {
        //  The game probe finds its obstacle on the front probe, the registry a solid on the same probe: the obstacle of the
        //  game is listed first, and receives Pushed too when it has a solid component.
        var gameObstacle = new Entity { Name = "Game", RootComponent = new TestSceneComponent() };
        var gameSolid = new SolidCylinderComponent { Radius = 0.01f };
        gameObstacle.AddComponent(gameSolid);
        gameObstacle.RootComponent!.Position = new Vector3(100f, 100f, 0f);
        var probe = new FixedProbe(new Vector3(7f, 5f, 0f), gameObstacle);
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s =>
        {
            s.MaxPasses = 1;
            s.RaisesPushOnContact = true;
        }, probe);
        var solid = AddSolid(rig, "Solid", new Vector3(7.5f, 5f, 0f));
        var log = new List<string>();
        Hook(rig, gameSolid, log);
        Hook(rig, solid, log);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        var touched = rig.Controller.LastContact.WalkMeshObstacles;
        Assert.Equal(2, touched.Count);
        Assert.Same(gameObstacle, touched[0]);
        Assert.Same(solid.Owner, touched[1]);
        Assert.Equal(["Game<-Mover", "Solid<-Mover"], log);
        Assert.Equal(3, probe.Calls);
    }

    [Fact]
    public void GameProbe_Alone_IsStillAnObstacle_AndTheRegistryEmptyChangesNothing()
    {
        var obstacle = new Entity { Name = "Game" };
        var probe = new FixedProbe(new Vector3(7f, 5f, 0f), obstacle);
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1, probe);
        rig.Controller.SetMoveIntent(Intent(0f));

        rig.Controller.Update(Step);

        Assert.Equal(-Deflect, rig.Controller.CurrentHeading, Tolerance);
        Assert.Single(rig.Controller.LastContact.WalkMeshObstacles);
        Assert.Same(obstacle, rig.Controller.LastContact.WalkMeshObstacles[0]);
    }

    // The height grid field ignores the registry

    [Fact]
    public void HeightGridField_IgnoresTheRegistry()
    {
        var withoutSolid = MoveOnAHeightGrid(addSolid: false);
        var withSolid = MoveOnAHeightGrid(addSolid: true);

        Assert.Equal(withoutSolid.X, withSolid.X);
        Assert.Equal(withoutSolid.Y, withSolid.Y);
        Assert.Equal(withoutSolid.Z, withSolid.Z);
        Assert.True(withSolid.Y < 100f, "the character moved");
    }

    private static Vector3 MoveOnAHeightGrid(bool addSolid)
    {
        const int cells = 16;
        var heights = new float[cells * cells];
        var field = new HeightGridCollisionField(Vector3.Zero, 16f, cells, cells, heights, up: Vector3.UnitZ);
        var world = new World { CollisionField = field };
        typeof(World)
            .GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(world, new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new TopDownElevationSimulationSpacePolicy()));
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!.SetValue(entity, world);
        var collision = new CollisionComponent();
        collision.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(20f, 14f, 32f) }) { LocalPosition = new Vector3(0f, 0f, 16f) });
        entity.AddComponent(collision);
        collision.Parent = entity.RootComponent;
        entity.RootComponent!.Children.Add(collision);
        var controller = new CharacterControllerComponent();
        controller.Settings.Radius = 8f;
        controller.Settings.Height = 32f;
        controller.Settings.SkinWidth = 0.5f;
        controller.Settings.Gravity = 1250f;
        controller.Settings.MaxFallSpeed = 800f;
        controller.Settings.StepHeight = 3f;
        controller.Settings.GroundSnapDistance = 4f;
        controller.Settings.WalkabilityMask = 0u;
        entity.AddComponent(controller);
        entity.RootComponent.Position = new Vector3(100f, 100f, 0f);

        if (addSolid)
        {
            var solidEntity = new Entity { RootComponent = new TestSceneComponent() };
            var solid = new SolidCylinderComponent { Radius = 50f, HalfHeight = 50f };
            solidEntity.AddComponent(solid);
            solidEntity.RootComponent!.Position = new Vector3(100f, 90f, 0f);
            world.Solids.Add(solid);
        }

        controller.Move(new Vector3(0f, -20f, 0f));
        return entity.RootComponent.Position;
    }

    // Data and cost

    [Fact]
    public void RaisesPushOnContact_RoundTripsThroughCloneLoadAndTheEditorSerializer()
    {
        var settings = new CharacterControllerSettings { RaisesPushOnContact = true };
        Assert.True(settings.Clone().RaisesPushOnContact);
        Assert.False(new CharacterControllerSettings().RaisesPushOnContact);

        var loaded = new CharacterControllerSettings();
        loaded.Load(JObject.Parse("{\"raises_push_on_contact\":true}"));
        Assert.True(loaded.RaisesPushOnContact);

        var entity = new Entity();
        var controller = new CharacterControllerComponent();
        controller.Settings.RaisesPushOnContact = true;
        entity.AddComponent(controller);
        var node = new JObject();
        CasaEngine.EditorServices.EditorEntityJsonSerializer.SaveEntity(entity, node);
        Assert.Contains("raises_push_on_contact", node.ToString());
    }

    [Fact]
    public void ACopyOfTheController_DoesNotShareTheTouchedList()
    {
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s => s.MaxPasses = 1);
        AddSolid(rig, "Solid", new Vector3(7.5f, 5f, 0f));
        rig.Controller.SetMoveIntent(Intent(0f));
        rig.Controller.Update(Step);
        Assert.Single(rig.Controller.LastContact.WalkMeshObstacles);

        var copy = (CharacterControllerComponent)rig.Controller.Clone();

        Assert.Empty(copy.LastContact.WalkMeshObstacles);
        Assert.Single(rig.Controller.LastContact.WalkMeshObstacles);
    }

    [Fact]
    public void WalkMeshStep_WithSolidsAndPush_DoesNotAllocate()
    {
        //  The step is refused at the first contact, so that every step touches both solids from the same place.
        var rig = CreateRig(new Vector3(5f, 5f, 0f), s =>
        {
            s.RaisesPushOnContact = true;
            s.ObstacleContactStops = true;
        }, new FixedProbe(new Vector3(6f, 4f, 0f), new Entity()));
        var pushes = 0;
        var a = AddSolid(rig, "A", new Vector3(7.5f, 5f, 0f));
        var b = AddSolid(rig, "B", new Vector3(6f, 6.4f, 0f));
        a.Pushed += (_, _) => pushes++;
        b.Pushed += (_, _) => pushes++;
        rig.Controller.SetMoveIntent(Intent(0f));
        for (var i = 0; i < 10; i++)
        {
            rig.Controller.Update(Step);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            rig.Controller.Update(Step);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(pushes >= 2000);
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

    /// <summary>Probe of the game whose only obstacle is a small disc (radius 0.01) around a fixed point; it counts its calls.</summary>
    private sealed class FixedProbe : IMovementObstacleProbe
    {
        private readonly Vector3 _point;
        private readonly Entity _obstacle;

        public FixedProbe(Vector3 point, Entity obstacle)
        {
            _point = point;
            _obstacle = obstacle;
        }

        public int Calls { get; private set; }

        public bool TryFindObstacle(Entity mover, in Vector3 candidateRootPosition, out Entity obstacle)
        {
            Calls++;
            var dx = candidateRootPosition.X - _point.X;
            var dy = candidateRootPosition.Y - _point.Y;
            if (dx * dx + dy * dy < 0.01f * 0.01f)
            {
                obstacle = _obstacle;
                return true;
            }

            obstacle = null;
            return false;
        }
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
