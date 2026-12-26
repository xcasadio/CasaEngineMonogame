using System.Reflection;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// E3.c acceptance: the character controller's mover under a policy whose up axis is not Y
/// (<see cref="TopDownElevationSimulationSpacePolicy"/>), and its ground/walkability resolution
/// against a <see cref="World.CollisionField"/> instead of the sweep-only path.
/// </summary>
public class CharacterControllerFieldAwareMoverTests
{
    private const float Tick = 1f / 50f;

    [Fact]
    public void Up_MatchesEachSimulationSpacePolicy()
    {
        Assert.Equal(Vector3.UnitZ, new TopDownElevationSimulationSpacePolicy().Up);
        Assert.Equal(Vector3.Up, new Identity3dSimulationSpacePolicy().Up);
        Assert.Equal(Vector3.Up, new Planar2dSimulationSpacePolicy().Up);
    }

    [Fact]
    public void Update_UnderZUp_WithoutField_AppliesGravityAlongUp_AndProgressesHorizontally()
    {
        var entity = CreateEntityWithRoot();
        SetWorld(entity, CreateWorld(new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new TopDownElevationSimulationSpacePolicy())));
        entity.RootComponent!.Position = new Vector3(24f, 24f, 500f);
        var component = new TestCharacterControllerComponent();
        component.Settings.Gravity = 1250f;
        component.Settings.MaxHorizontalSpeed = 10f;
        component.Settings.Acceleration = 100f;
        entity.AddComponent(component);
        component.SetVelocityForTest(new Vector3(0f, 0f, -10f));
        component.SetMoveIntent(new Vector2(1f, 0f));

        component.Update(Tick);

        Assert.Equal(-10f - 1250f * Tick, component.Velocity.Z, precision: 3);
        Assert.True(component.Velocity.X > 0f);
        Assert.Equal(0f, component.Velocity.Y, precision: 5);
    }

    [Fact]
    public void MoveThenUpdate_OnFlatGround_Walks_AndGrounds()
    {
        var (entity, component) = CreatePawn(CreateFlatField());
        entity.RootComponent!.Position = new Vector3(24f, 24f, 0f);

        component.Move(new Vector3(8f, 0f, 0f));
        component.Update(Tick);

        AssertPosition(new Vector3(32f, 24f, 0f), entity.RootComponent!.Position);
        Assert.True(component.IsGrounded);
    }

    [Fact]
    public void MoveThenUpdate_BlockedByACliffTallerThanStepHeight()
    {
        var (entity, component) = CreatePawn(CreateColumnHeightField(32f));
        entity.RootComponent!.Position = new Vector3(48f, 24f, 0f);

        component.Move(new Vector3(20f, 0f, 0f));
        component.Update(Tick);

        // ADR-0045: the step advances to the contact (far corner = root + 8 stops on the frontier x = 64).
        AssertPosition(new Vector3(56f, 24f, 0f), entity.RootComponent!.Position);
    }

    [Fact]
    public void MoveThenUpdate_StepsOntoALedgeWithinStepHeight()
    {
        var (entity, component) = CreatePawn(CreateColumnHeightField(2f));
        entity.RootComponent!.Position = new Vector3(48f, 24f, 0f);

        component.Move(new Vector3(20f, 0f, 0f));
        component.Update(Tick);

        AssertPosition(new Vector3(68f, 24f, 2f), entity.RootComponent!.Position);
        Assert.True(component.IsGrounded);
    }

    // M2 acceptance (docs/plan-moteur-character-motion.md in the parent repository):
    // CharacterControllerComponent.LastContact, field path.

    [Fact]
    public void Move_ContactReport_FreeMoveOnTheFieldPath_NoAxisCurtailed_RequestedEqualsActual()
    {
        // (a): a free move on the field path curtails no axis, and requested == actual per axis.
        var (entity, component) = CreatePawn(CreateFlatField());
        entity.RootComponent!.Position = new Vector3(24f, 24f, 0f);

        component.Move(new Vector3(8f, 0f, 0f));

        CharacterControllerContactReport contact = component.LastContact;
        Assert.False(contact.H1Curtailed);
        Assert.False(contact.H2Curtailed);
        Assert.False(contact.SweepHit);
        Assert.Equal(8f, contact.RequestedH1Amount, precision: 3);
        Assert.Equal(8f, contact.ActualH1Amount, precision: 3);
        Assert.Equal(0f, contact.RequestedH2Amount, precision: 3);
        Assert.Equal(0f, contact.ActualH2Amount, precision: 3);
    }

    [Fact]
    public void Move_ContactReport_FieldBlockedAxis_MarksOnlyThatAxis()
    {
        // (b): a move against a cliff taller than step height curtails the h1 axis and no other,
        // with requested/actual values matching that curtailment (the step advances to the contact).
        var (entity, component) = CreatePawn(CreateColumnHeightField(32f));
        entity.RootComponent!.Position = new Vector3(48f, 24f, 0f);

        component.Move(new Vector3(20f, 0f, 0f));

        CharacterControllerContactReport contact = component.LastContact;
        Assert.True(contact.H1Curtailed);
        Assert.False(contact.H2Curtailed);
        Assert.Equal(20f, contact.RequestedH1Amount, precision: 3);
        Assert.Equal(8f, contact.ActualH1Amount, precision: 3); // advanced to the contact (ADR-0045), still curtailed.
        Assert.Equal(0f, contact.RequestedH2Amount, precision: 3);
        Assert.Equal(0f, contact.ActualH2Amount, precision: 3);
    }

    // The footprint takes the fixture offset where the body has it: under a root mirrored on X, the box of a fixture
    // authored 20 ahead stands 20 behind the root (ADR-0461).
    [Fact]
    public void MoveThenUpdate_UnderAMirroredRoot_TheFootprintIsOnTheSideOfTheBody()
    {
        var (entity, component) = CreatePawn(CreateColumnHeightField(32f));
        entity.GetComponent<CollisionComponent>()!.Fixtures[0].LocalPosition = new Vector3(20f, 0f, 16f);
        entity.RootComponent!.LocalScale = new Vector3(-1f, 1f, 1f);
        entity.RootComponent!.Position = new Vector3(32f, 24f, 0f);

        component.Move(new Vector3(60f, 0f, 0f));
        component.Update(Tick);

        // Centre = root - 20, far face = centre + 8, stopped on the frontier x = 64.
        AssertPosition(new Vector3(76f, 24f, 0f), entity.RootComponent!.Position);
    }

    /// <summary>
    /// (c1): field-path ground with the footprint straddling two cells of DIFFERENT surface tags -
    /// the published tag must be the tag of the MAX-height corner (the same corner that determines
    /// the resolved ground height), not an arbitrary one. The pawn's box footprint (half-extent 8,
    /// exactly one cell wide) is offset by 1 unit off the cell centre on h1 only, so its far-h1
    /// corners land cleanly inside the raised neighbour cell while its near-h1 corners and both h2
    /// corners stay inside its own cell (h2 stays exactly cell-centred, which the far-edge epsilon
    /// - see <see cref="CharacterControllerComponent"/>'s footprint corner handling - keeps
    /// resolved to its own row either way).
    /// </summary>
    [Fact]
    public void Update_ContactReport_FieldGround_WithDifferentTagsUnderFootprint_PublishesTheMaxHeightCornersTag()
    {
        const int width = 4;
        const int depth = 4;
        var heights = new float[width * depth];
        var surfaceTags = new string[width * depth];
        heights[1 * width + 1] = 0f;
        surfaceTags[1 * width + 1] = "dirt";
        heights[1 * width + 2] = 5f; // h1-neighbour of cell (1, 1), raised and differently tagged.
        surfaceTags[1 * width + 2] = "lava";
        var field = new HeightGridCollisionField(Vector3.Zero, 16f, width, depth, heights, surfaceTags: surfaceTags, up: Vector3.UnitZ);

        var (entity, component) = CreatePawn(field);
        component.Settings.StepHeight = 10f;
        component.Settings.GroundSnapDistance = 10f;
        component.Settings.Gravity = 0f;
        // Cell (1, 1) spans [16, 32) on both h1 (X) and h2 (Y); its centre is (24, 24). Offsetting
        // by +1 on h1 only: near-h1 corner at 17 (own cell), far-h1 corners at ~33 (raised
        // neighbour cell (2, 1)); both h2 corners stay at the row-centred 16/~32, i.e. row 1.
        entity.RootComponent!.Position = new Vector3(25f, 24f, 5f);

        component.Update(Tick);

        Assert.True(component.IsGrounded);
        CharacterControllerContactReport contact = component.LastContact;
        Assert.True(contact.IsGrounded);
        Assert.Equal(Vector3.UnitZ, contact.GroundNormal);
        Assert.Null(contact.GroundCollider);
        Assert.Equal("lava", contact.GroundSurfaceTag);
    }

    [Fact]
    public void MoveThenUpdate_BlockedByNonWalkableCells()
    {
        var (entity, component) = CreatePawn(CreateNonWalkableColumnField());
        entity.RootComponent!.Position = new Vector3(48f, 24f, 0f);

        component.Move(new Vector3(20f, 0f, 0f));
        component.Update(Tick);

        // ADR-0045: the step advances to the contact (far corner = root + 8 stops on the frontier x = 64).
        AssertPosition(new Vector3(56f, 24f, 0f), entity.RootComponent!.Position);
    }

    [Fact]
    public void Update_FallsClampsAtTerminalVelocity_AndLands()
    {
        var (entity, component) = CreatePawn(CreateFlatField());
        entity.RootComponent!.Position = new Vector3(24f, 24f, 400f);

        var minVelocityZ = 0f;
        for (var i = 0; i < 100; i++)
        {
            component.Update(Tick);
            minVelocityZ = Math.Min(minVelocityZ, component.Velocity.Z);
        }

        Assert.Equal(-800f, minVelocityZ, precision: 0);
        AssertPosition(new Vector3(24f, 24f, 0f), entity.RootComponent!.Position);
        Assert.True(component.IsGrounded);
        Assert.Equal(0f, component.Velocity.Z, precision: 3);
    }

    /// <summary>
    /// E3.c-bis acceptance (C4 variant): a box fixture 15 px deep, centred in a 16-px cell via a 0.5
    /// local-position offset (matching the original's <c>[Pos + Mod, Pos + Mod + size - 1/65536)</c>
    /// collision box, as Alundra's G2 fixture does on each horizontal axis), lands its far corner
    /// exactly on the boundary with the neighbour cell. The neighbour cell is raised to 5, inside the
    /// C4 probe window (probe origin 24, well above 5) so it is a candidate ground either way: without
    /// the far-corner epsilon that corner samples the neighbour cell and the pawn grounds at its height
    /// (5); with the epsilon it stays in its own cell and grounds at 0. A neighbour far above the probe
    /// window (as in an earlier version of this test) would be rejected by the window check with or
    /// without the epsilon and would not discriminate the two behaviours.
    /// </summary>
    [Fact]
    public void FootprintFarCorner_OnCellBoundary_GroundsInItsOwnCell_NotTheRaisedNeighbour()
    {
        const int width = 4;
        const int depth = 4;
        var heights = new float[width * depth];
        heights[1 * width + 2] = 5f; // cell (x=2, y=1): the h1-far neighbour of cell (1, 1).
        var field = new HeightGridCollisionField(Vector3.Zero, 16f, width, depth, heights, up: Vector3.UnitZ);

        var entity = CreateEntityWithRoot();
        var world = CreateWorld(new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new TopDownElevationSimulationSpacePolicy()));
        world.CollisionField = field;
        SetWorld(entity, world);

        var collisionComponent = new CollisionComponent();
        collisionComponent.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(15f, 15f, 32f) })
        {
            LocalPosition = new Vector3(0.5f, 0.5f, 16f),
        });
        entity.AddComponent(collisionComponent);
        AttachToRoot(entity, collisionComponent);

        var component = new TestCharacterControllerComponent();
        ConfigureFieldAwareSettings(component.Settings);
        entity.AddComponent(component);

        // Cell (1, 1) spans [16, 32) on both axes; its centre is (24, 24). The fixture's far corner on
        // X lands at 24 + 0.5 + 7.5 = 32.0, exactly the boundary with the raised cell (2, 1).
        entity.RootComponent!.Position = new Vector3(24f, 24f, 8f);
        component.SetVelocityForTest(new Vector3(0f, 0f, -800f));

        component.Update(Tick);

        AssertPosition(new Vector3(24f, 24f, 0f), entity.RootComponent!.Position);
        Assert.True(component.IsGrounded);
    }

    /// <summary>
    /// E3.c-bis acceptance (C5 variant): same boundary-straddling fixture as above, already grounded at
    /// the centre of its own cell, with the h1-far neighbour raised to 100 (above step height, so it
    /// blocks if sampled). A pure h2 move (parallel to the h1 boundary, h1 displacement 0) still probes
    /// all 4 footprint corners at the candidate position, including the h1-far one - which sits on the
    /// h1 boundary regardless of the h2 move. Without the far-corner epsilon that corner samples the
    /// raised neighbour and blocks the h2 move entirely (position unchanged); with the epsilon it stays
    /// in the pawn's own (flat) cell and the move is allowed.
    /// </summary>
    [Fact]
    public void FootprintFarCorner_OnCellBoundary_DoesNotBlockAMoveOnTheOtherAxis()
    {
        const int width = 4;
        const int depth = 4;
        var heights = new float[width * depth];
        heights[1 * width + 2] = 100f; // cell (x=2, y=1): the h1-far neighbour of cell (1, 1).
        var field = new HeightGridCollisionField(Vector3.Zero, 16f, width, depth, heights, up: Vector3.UnitZ);

        var entity = CreateEntityWithRoot();
        var world = CreateWorld(new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new TopDownElevationSimulationSpacePolicy()));
        world.CollisionField = field;
        SetWorld(entity, world);

        var collisionComponent = new CollisionComponent();
        collisionComponent.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(15f, 15f, 32f) })
        {
            LocalPosition = new Vector3(0.5f, 0.5f, 16f),
        });
        entity.AddComponent(collisionComponent);
        AttachToRoot(entity, collisionComponent);

        var component = new TestCharacterControllerComponent();
        ConfigureFieldAwareSettings(component.Settings);
        entity.AddComponent(component);

        // Already grounded at the centre of cell (1, 1); its h1-far corner sits on the boundary with
        // the raised cell (2, 1) regardless of any h2 (Y) displacement.
        entity.RootComponent!.Position = new Vector3(24f, 24f, 0f);

        component.Move(new Vector3(0f, 1f, 0f));

        AssertPosition(new Vector3(24f, 25f, 0f), entity.RootComponent!.Position);
    }

    /// <summary>
    /// E3.c-bis / float-ULP regression: same shape as
    /// <see cref="FootprintFarCorner_OnCellBoundary_GroundsInItsOwnCell_NotTheRaisedNeighbour"/> but at
    /// real Alundra map magnitude (root row 57, coordinates around 920-928 px) instead of near-zero test
    /// coordinates. At this magnitude float32's ULP (~6.1e-5 at 928f) is larger than <c>1/65536f</c>
    /// (~1.53e-5): a fixed <c>1/65536f</c> subtraction silently rounds back to the exact boundary and the
    /// far corner becomes inclusive again, sampling the raised neighbour row. <see cref="MathF.BitDecrement"/>
    /// does not have this failure mode at any magnitude. Uses Alundra's real G2 fixture shape (21x15x32,
    /// local_position (0.5, 0.5, 16)).
    /// </summary>
    [Fact]
    public void FootprintFarCorner_AtRealMapMagnitude_GroundsInItsOwnRow_NotTheRaisedNeighbourRow()
    {
        const int width = 40;
        const int depth = 64;
        var heights = new float[width * depth];
        heights[58 * width + 27] = 15f; // cell (col 27, row 58): the h2-far neighbour of cell (27, 57).
        var field = new HeightGridCollisionField(Vector3.Zero, 16f, width, depth, heights, up: Vector3.UnitZ);

        var entity = CreateEntityWithRoot();
        var world = CreateWorld(new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new TopDownElevationSimulationSpacePolicy()));
        world.CollisionField = field;
        SetWorld(entity, world);

        var collisionComponent = new CollisionComponent();
        collisionComponent.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(21f, 15f, 32f) })
        {
            LocalPosition = new Vector3(0.5f, 0.5f, 16f),
        });
        entity.AddComponent(collisionComponent);
        AttachToRoot(entity, collisionComponent);

        var component = new TestCharacterControllerComponent();
        ConfigureFieldAwareSettings(component.Settings);
        entity.AddComponent(component);

        // Cell (27, 57) spans y in [912, 928); its centre is (444, 920). The fixture's far corner on Y
        // lands at 920 + 0.5 + 7.5 = 928.0, exactly the boundary with the raised cell (27, 58).
        entity.RootComponent!.Position = new Vector3(444f, 920f, 8f);
        component.SetVelocityForTest(new Vector3(0f, 0f, -800f));

        component.Update(Tick);

        AssertPosition(new Vector3(444f, 920f, 0f), entity.RootComponent!.Position);
        Assert.True(component.IsGrounded);
    }

    [Fact]
    public void Update_CrossesGroundWithinOneStep_AndLands()
    {
        var (entity, component) = CreatePawn(CreateFlatField());
        entity.RootComponent!.Position = new Vector3(24f, 24f, 8f);
        component.SetVelocityForTest(new Vector3(0f, 0f, -800f));

        component.Update(Tick);

        AssertPosition(new Vector3(24f, 24f, 0f), entity.RootComponent!.Position);
        Assert.True(component.IsGrounded);
        Assert.Equal(0f, component.Velocity.Z, precision: 3);
    }

    // ADR-0045: on the cell field, a blocked step advances to the contact instead of being rejected whole.
    // Expected values are written by hand from the geometry (cells of 16, the hero's 21x15x32 box at local
    // (0.5, 0.5, 16): near corner = root - 10 / root - 7, far corner = root + 11 / root + 8, exclusive by one ULP).

    /// <summary>
    /// The cabin of the Alundra map 390 (parent plan E19.a2): row 12 (y in [192, 208)) is blocked, the hero stands at
    /// y = 216.34 and pushes 1.6 px north. Its near corner sits at y - 7, so the contact is y = 215.0 exactly (near corner
    /// on the frontier 208); the old rejection left it at 216.34.
    /// </summary>
    [Fact]
    public void Move_TheCabinStep_AdvancesToTheContactExactly()
    {
        var field = CreateBlockedLineField(width: 8, depth: 16, blockedColumn: -1, blockedRow: 12);
        var (entity, component) = CreateHeroPawn(field);
        entity.RootComponent!.Position = new Vector3(60f, 216.34f, 0f);

        component.Move(new Vector3(0f, -1.6f, 0f));

        Assert.Equal(215f, entity.RootComponent!.Position.Y);
        Assert.Equal(60f, entity.RootComponent.Position.X);
        CharacterControllerContactReport contact = component.LastContact;
        Assert.True(contact.H2Curtailed);
        Assert.False(contact.H1Curtailed);
        Assert.Equal(-1.6f, contact.RequestedH2Amount, precision: 3);
        Assert.Equal(-1.34f, contact.ActualH2Amount, precision: 3);
        AssertExactContact(field, 60f, 215f, moveAlongY: true, sign: -1);
    }

    /// <summary>The 80 px walk of the cabin: from y = 295.16 north by steps of 1.625, it stops at y = 215.0 after 80.16 px.</summary>
    [Fact]
    public void Move_AWalkOfEightyPixels_StopsAtTheContactHavingCoveredAtLeastEighty()
    {
        var field = CreateBlockedLineField(width: 8, depth: 20, blockedColumn: -1, blockedRow: 12);
        var (entity, component) = CreateHeroPawn(field);
        const float startY = 295.16f;
        entity.RootComponent!.Position = new Vector3(60f, startY, 0f);

        for (var i = 0; i < 60; i++)
        {
            component.Move(new Vector3(0f, -1.625f, 0f));
            Assert.True(entity.RootComponent!.Position.Y >= 215f, $"step {i} went into the wall: y = {entity.RootComponent.Position.Y}");
        }

        Assert.Equal(215f, entity.RootComponent!.Position.Y);
        Assert.True(startY - entity.RootComponent.Position.Y >= 80f);
    }

    [Fact]
    public void Move_PushingAtTheContact_ReturnsAZeroDisplacementAndStaysCurtailed()
    {
        var field = CreateBlockedLineField(width: 8, depth: 16, blockedColumn: -1, blockedRow: 12);
        var (entity, component) = CreateHeroPawn(field);
        entity.RootComponent!.Position = new Vector3(60f, 216.34f, 0f);
        component.Move(new Vector3(0f, -1.6f, 0f));
        Assert.Equal(215f, entity.RootComponent!.Position.Y);

        for (var i = 0; i < 3; i++)
        {
            component.Move(new Vector3(0f, -1.6f, 0f));

            Assert.Equal(215f, entity.RootComponent.Position.Y);
            CharacterControllerContactReport contact = component.LastContact;
            Assert.True(contact.H2Curtailed);
            Assert.Equal(0f, contact.ActualH2Amount);
        }
    }

    [Fact]
    public void Move_TowardsTheEastAndTheSouth_AdvancesToTheContact()
    {
        // Pawn 16x16 (box at local (0, 0, 16)): far corner = root + 8. Column 4 (x >= 64) and row 5 (y >= 80) blocked.
        var field = CreateBlockedLineField(width: 8, depth: 8, blockedColumn: 4, blockedRow: 5);
        var (entity, component) = CreatePawn(field);
        entity.RootComponent!.Position = new Vector3(48f, 24f, 0f);

        component.Move(new Vector3(20f, 0f, 0f));
        AssertPosition(new Vector3(56f, 24f, 0f), entity.RootComponent!.Position);
        Assert.True(component.LastContact.H1Curtailed);
        Assert.Equal(8f, component.LastContact.ActualH1Amount, precision: 3);

        entity.RootComponent!.Position = new Vector3(24f, 48f, 0f);
        component.Move(new Vector3(0f, 40f, 0f));
        AssertPosition(new Vector3(24f, 72f, 0f), entity.RootComponent!.Position);
        Assert.True(component.LastContact.H2Curtailed);
    }

    [Fact]
    public void Move_TowardsTheWest_AdvancesToTheContact()
    {
        // Hero box: near corner = root - 10. Column 2 (x in [32, 48)) blocked: the contact is 48 + 10 = 58.
        var field = CreateBlockedLineField(width: 8, depth: 8, blockedColumn: 2, blockedRow: -1);
        var (entity, component) = CreateHeroPawn(field);
        entity.RootComponent!.Position = new Vector3(70f, 24f, 0f);

        component.Move(new Vector3(-20f, 0f, 0f));

        Assert.Equal(58f, entity.RootComponent!.Position.X);
        Assert.True(component.LastContact.H1Curtailed);
        AssertExactContact(field, 58f, 24f, moveAlongY: false, sign: -1);
    }

    /// <summary>A diagonal step: axis h1 is cut at its contact, then axis h2 walks free from the advanced position.</summary>
    [Fact]
    public void Move_Diagonal_CutsTheBlockedAxisAtTheContact_ThenMovesTheFreeAxisFromThere()
    {
        var field = CreateBlockedLineField(width: 8, depth: 8, blockedColumn: 4, blockedRow: -1);
        var (entity, component) = CreatePawn(field);
        entity.RootComponent!.Position = new Vector3(48f, 24f, 0f);

        component.Move(new Vector3(20f, 10f, 0f));

        AssertPosition(new Vector3(56f, 34f, 0f), entity.RootComponent!.Position);
        CharacterControllerContactReport contact = component.LastContact;
        Assert.True(contact.H1Curtailed);
        Assert.False(contact.H2Curtailed);
        Assert.Equal(8f, contact.ActualH1Amount, precision: 3);
        Assert.Equal(10f, contact.ActualH2Amount, precision: 3);
    }

    /// <summary>The far edge of the grid is a wall: the footprint stops with its far corner just inside the last row.</summary>
    [Fact]
    public void Move_TowardsTheEdgeOfTheGrid_StopsExactlyOnTheEdge()
    {
        var field = CreateBlockedLineField(width: 8, depth: 8, blockedColumn: -1, blockedRow: -1);
        var (entity, component) = CreateHeroPawn(field);
        entity.RootComponent!.Position = new Vector3(60f, 100f, 0f);

        component.Move(new Vector3(0f, 40f, 0f));

        // Far corner = root + 8 stays below 128, the edge, so the root stops at 120 - except that the far corner is exclusive
        // by one float ULP (BitDecrement of centre + 7.5): the sum of the first float above 120 rounds to 128.0 and its
        // decrement is still inside the grid, so that float is the last free one.
        var expectedY = MathF.BitIncrement(120f);
        Assert.Equal(expectedY, entity.RootComponent!.Position.Y);
        AssertExactContact(field, 60f, expectedY, moveAlongY: true, sign: 1);
    }

    /// <summary>
    /// The float32 spacing doubles at every power of two: with the search variable on the centre, the contact can end one
    /// or two ULP inside the wall for a start root in [255.5, 256) or [1023.5, 1024). The search is on the root and the
    /// position reached, retested, is free while the previous float is blocked.
    /// </summary>
    [Theory]
    [InlineData(255.5f, 247f)]
    [InlineData(255.75f, 247f)]
    [InlineData(255.9995f, 247f)]
    [InlineData(1023.5f, 1015f)]
    [InlineData(1023.75f, 1015f)]
    [InlineData(1023.9995f, 1015f)]
    public void Move_NorthFromAPowerOfTwoWindow_StopsOnTheFloatJustFreeOfTheWall(float startY, float expectedY)
    {
        // Wall row: 14 (y in [224, 240)) for the first window, 62 ([992, 1008)) for the second. Contact = frontier + 7.
        // The grid holds the far corner of the start footprint (root + 8: row 16, resp. 64).
        var wallRow = startY < 512f ? 14 : 62;
        var depth = startY < 512f ? 18 : 66;
        var field = CreateBlockedLineField(width: 8, depth: depth, blockedColumn: -1, blockedRow: wallRow);
        var (entity, component) = CreateHeroPawn(field);
        entity.RootComponent!.Position = new Vector3(60f, startY, 0f);

        component.Move(new Vector3(0f, -10f, 0f));

        Assert.Equal(expectedY, entity.RootComponent!.Position.Y);
        AssertExactContact(field, 60f, expectedY, moveAlongY: true, sign: -1);
    }

    [Theory]
    [InlineData(255.5f, 250f)]
    [InlineData(255.75f, 250f)]
    [InlineData(255.9995f, 250f)]
    [InlineData(1023.5f, 1018f)]
    [InlineData(1023.75f, 1018f)]
    [InlineData(1023.9995f, 1018f)]
    public void Move_WestFromAPowerOfTwoWindow_StopsOnTheFloatJustFreeOfTheWall(float startX, float expectedX)
    {
        // Wall column: 14 (x in [224, 240)), resp. 62. Contact = frontier + 10. The grid holds the far corner of the start
        // footprint (root + 11: column 16, resp. 64).
        var wallColumn = startX < 512f ? 14 : 62;
        var width = startX < 512f ? 18 : 66;
        var field = CreateBlockedLineField(width: width, depth: 4, blockedColumn: wallColumn, blockedRow: -1);
        var (entity, component) = CreateHeroPawn(field);
        entity.RootComponent!.Position = new Vector3(startX, 24f, 0f);

        component.Move(new Vector3(-10f, 0f, 0f));

        Assert.Equal(expectedX, entity.RootComponent!.Position.X);
        AssertExactContact(field, expectedX, 24f, moveAlongY: false, sign: -1);
    }

    /// <summary>The velocity path of <c>Update</c> also advances to the contact; the velocity is then recomputed from
    /// the displacement actually done (4 px in 0.02 s = 200 px/s).</summary>
    [Fact]
    public void Update_TheVelocityStepIsCutAtTheContact_AndTheVelocityKeepsThePartialValue()
    {
        var field = CreateBlockedLineField(width: 8, depth: 8, blockedColumn: 4, blockedRow: -1);
        var (entity, component) = CreatePawn(field);
        component.Settings.MaxHorizontalSpeed = 500f;
        component.Settings.Acceleration = 100000f;
        component.Settings.Gravity = 0f;
        entity.RootComponent!.Position = new Vector3(52f, 24f, 0f);
        component.SetMoveIntent(new Vector2(1f, 0f));

        component.Update(Tick);

        AssertPosition(new Vector3(56f, 24f, 0f), entity.RootComponent!.Position);
        Assert.True(component.LastContact.H1Curtailed);
        Assert.Equal(200f, component.Velocity.X, precision: 1);
    }

    /// <summary>Whether the hero footprint (box 21x15, fixture at (0.5, 0.5)) at the root (x, y) is blocked on the field, like
    /// the mover's own test: a corner without ground, on a non-walkable cell, or above foot + step height.</summary>
    private static bool IsHeroFootprintBlocked(HeightGridCollisionField field, float rootX, float rootY)
    {
        var centerX = rootX + 0.5f;
        var centerY = rootY + 0.5f;
        var xs = new[] { centerX - 10.5f, MathF.BitDecrement(centerX + 10.5f) };
        var ys = new[] { centerY - 7.5f, MathF.BitDecrement(centerY + 7.5f) };
        foreach (var x in xs)
        {
            foreach (var y in ys)
            {
                if (!((ICollisionField)field).TrySampleGround(new Vector3(x, y, 3f), float.MaxValue, 0u, out var sample) || !sample.IsWalkable || sample.GroundHeight > 3f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The contact is exact: the position reached is free, and the next float in the direction of the move is blocked.</summary>
    private static void AssertExactContact(HeightGridCollisionField field, float rootX, float rootY, bool moveAlongY, int sign)
    {
        Assert.False(IsHeroFootprintBlocked(field, rootX, rootY), "the position reached is blocked");
        var nextX = moveAlongY ? rootX : (sign > 0 ? MathF.BitIncrement(rootX) : MathF.BitDecrement(rootX));
        var nextY = moveAlongY ? (sign > 0 ? MathF.BitIncrement(rootY) : MathF.BitDecrement(rootY)) : rootY;
        Assert.True(IsHeroFootprintBlocked(field, nextX, nextY), "the next float in the direction of the move is free: the contact is not reached");
    }

    /// <summary>Flat at 0 and walkable, except every cell of column <paramref name="blockedColumn"/> and of row
    /// <paramref name="blockedRow"/> (a negative index blocks none), which are non-walkable.</summary>
    private static HeightGridCollisionField CreateBlockedLineField(int width, int depth, int blockedColumn, int blockedRow)
    {
        var heights = new float[width * depth];
        var walkable = new bool[width * depth];
        for (var b = 0; b < depth; b++)
        {
            for (var a = 0; a < width; a++)
            {
                walkable[b * width + a] = a != blockedColumn && b != blockedRow;
            }
        }

        return new HeightGridCollisionField(Vector3.Zero, 16f, width, depth, heights, walkable, up: Vector3.UnitZ);
    }

    /// <summary>A pawn with the hero's body: box 21x15x32, local position (0.5, 0.5, 16).</summary>
    private static (Entity Entity, TestCharacterControllerComponent Component) CreateHeroPawn(ICollisionField field)
    {
        var entity = CreateEntityWithRoot();
        var world = CreateWorld(new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new TopDownElevationSimulationSpacePolicy()));
        world.CollisionField = field;
        SetWorld(entity, world);
        var collisionComponent = new CollisionComponent();
        collisionComponent.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(21f, 15f, 32f) })
        {
            LocalPosition = new Vector3(0.5f, 0.5f, 16f),
        });
        entity.AddComponent(collisionComponent);
        AttachToRoot(entity, collisionComponent);
        var component = new TestCharacterControllerComponent();
        ConfigureFieldAwareSettings(component.Settings);
        entity.AddComponent(component);
        return (entity, component);
    }

    private static void AssertPosition(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, precision: 3);
        Assert.Equal(expected.Y, actual.Y, precision: 3);
        Assert.Equal(expected.Z, actual.Z, precision: 3);
    }

    private static (Entity Entity, TestCharacterControllerComponent Component) CreatePawn(ICollisionField field)
    {
        var entity = CreateEntityWithRoot();
        var world = CreateWorld(new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new TopDownElevationSimulationSpacePolicy()));
        world.CollisionField = field;
        SetWorld(entity, world);
        var collisionComponent = CreateBoxCollision();
        entity.AddComponent(collisionComponent);
        AttachToRoot(entity, collisionComponent);
        var component = new TestCharacterControllerComponent();
        ConfigureFieldAwareSettings(component.Settings);
        entity.AddComponent(component);
        return (entity, component);
    }

    private static void ConfigureFieldAwareSettings(CharacterControllerSettings settings)
    {
        settings.StepHeight = 3f;
        settings.GroundSnapDistance = 4f;
        settings.Gravity = 1250f;
        settings.MaxFallSpeed = 800f;
        settings.SkinWidth = 0.5f;
        settings.WalkabilityMask = 0u;
        settings.Radius = 8f;
        settings.Height = 32f;
    }

    /// <summary>
    /// Wires a fixture-carrying collision component as a scene-graph child of the entity's root, the
    /// way the converter places it (E3.a: <c>CollisionComponent</c> as a direct child of the root),
    /// so that <see cref="SceneComponent.Position"/> composes with the root's position the way the
    /// mover's footprint resolution expects.
    /// </summary>
    private static void AttachToRoot(Entity entity, SceneComponent component)
    {
        component.Parent = entity.RootComponent;
        entity.RootComponent!.Children.Add(component);
    }

    /// <summary>Alundra's G2 body box: 16x16x32, centered 16 above the root, foot at up-offset 0.</summary>
    private static CollisionComponent CreateBoxCollision()
    {
        var component = new CollisionComponent();
        component.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(16f, 16f, 32f) })
        {
            LocalPosition = new Vector3(0f, 0f, 16f),
        });
        return component;
    }

    private static HeightGridCollisionField CreateFlatField()
    {
        const int width = 8;
        const int depth = 8;
        var heights = new float[width * depth];
        return new HeightGridCollisionField(Vector3.Zero, 16f, width, depth, heights, up: Vector3.UnitZ);
    }

    /// <summary>Flat at 0, raised to <paramref name="raisedHeight"/> for every cell at x &gt;= 64 (column index &gt;= 4).</summary>
    private static HeightGridCollisionField CreateColumnHeightField(float raisedHeight)
    {
        const int width = 8;
        const int depth = 8;
        var heights = new float[width * depth];
        for (var b = 0; b < depth; b++)
        {
            for (var a = 4; a < width; a++)
            {
                heights[b * width + a] = raisedHeight;
            }
        }

        return new HeightGridCollisionField(Vector3.Zero, 16f, width, depth, heights, up: Vector3.UnitZ);
    }

    /// <summary>Flat at 0, non-walkable for every cell at x &gt;= 64 (column index &gt;= 4).</summary>
    private static HeightGridCollisionField CreateNonWalkableColumnField()
    {
        const int width = 8;
        const int depth = 8;
        var heights = new float[width * depth];
        var walkable = new bool[width * depth];
        for (var i = 0; i < walkable.Length; i++)
        {
            walkable[i] = true;
        }

        for (var b = 0; b < depth; b++)
        {
            for (var a = 4; a < width; a++)
            {
                walkable[b * width + a] = false;
            }
        }

        return new HeightGridCollisionField(Vector3.Zero, 16f, width, depth, heights, walkable, up: Vector3.UnitZ);
    }

    private static Entity CreateEntityWithRoot()
    {
        return new Entity
        {
            RootComponent = new TestSceneComponent(),
        };
    }

    private static World CreateWorld(IPhysicsWorld physicsWorldContext)
    {
        var world = new World();
        typeof(World)
            .GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(world, physicsWorldContext);
        return world;
    }

    private static void SetWorld(Entity entity, World world)
    {
        typeof(Entity)
            .GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(entity, world);
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone()
        {
            return new TestSceneComponent();
        }
    }

    private sealed class TestCharacterControllerComponent : CharacterControllerComponent
    {
        public void SetVelocityForTest(Vector3 velocity)
        {
            SetVelocity(velocity);
        }
    }
}
