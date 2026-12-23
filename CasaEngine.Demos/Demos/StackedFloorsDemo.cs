using System;
using System.Collections.Generic;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A variant of <see cref="TriangleCollisionFieldDemo"/> on stacked floors (ADR-0326 to ADR-0328): a floor at height 0 and,
/// over part of it, a low deck at <see cref="DeckHeight"/>, less than the step height of the pawn above the floor. The pawn
/// walks in <see cref="CharacterFieldMoveMode.Footprint"/> mode. With <see cref="CharacterFieldGroundSelection.AtOrBelowProbe"/>
/// it is lifted onto the deck as soon as it reaches it; with <see cref="CharacterFieldGroundSelection.NearestToFoot"/> it keeps
/// the floor nearest to its foot and walks under the deck. The deck is group 1 of the mesh: switching its collision off
/// (<see cref="TriangleMeshCollisionField.SetGroupCollisionEnabled"/>) lets the floor under it show through. The strip along
/// the edge of the deck carries a free flag that the demo gives to <see cref="TriangleMeshCollisionField.MarkFallbackTrianglesFromFlags"/>:
/// those triangles are fallbacks of the nearest floor query, drawn with a cyan star by the physics debug view.
/// Set <c>CASAENGINE_STACKED_FLOORS_DEMO_AUTOWALK=1</c> to make the pawn walk on its own from the floor under the deck, and
/// <c>CASAENGINE_STACKED_FLOORS_DEMO_SELECTION=NearestToFoot</c> or <c>CASAENGINE_STACKED_FLOORS_DEMO_DECK_OFF=1</c> to start with the
/// other selection or with the deck switched off. The selection, the deck state, the floor and the height of the pawn are written
/// to the log each time they change.
/// </summary>
public class StackedFloorsDemo : Demo
{
    private const float DeckHeight = 0.25f;
    private const float StepHeight = 0.3f;
    private const int DeckGroup = 1;
    private const uint FallbackFlag = 0x1;
    private const string SelectionAction = "StackedFloors.Selection";
    private const string DeckCollisionAction = "StackedFloors.DeckCollision";

    private static readonly Vector3 StartPosition = new(-3f, 0f, 1.5f);
    private static readonly Color DeckColor = new(150, 120, 190);
    private static readonly Color DeckOffColor = new(70, 70, 70);

    private CasaEngineGame _game;
    private TriangleMeshCollisionField _field;
    private Entity _pawn;
    private CharacterControllerComponent _controller;
    private LitDiffuseMaterial _deckMaterial;
    private bool _autoWalk;
    private string _lastReport;
    private readonly StringBuilder _hud = new();

    public override string Title => "Stacked floors";

    public override string Description =>
        "A pawn walks on two stacked floors: a floor and, over part of it, a low deck less than one step above it. With the " +
        "default ground selection the pawn is lifted onto the deck; with the nearest floor to the foot it walks under it. " +
        "Switch the collision of the deck off to let the floor under it show through.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("move the pawn", DemoInput.MoveLeft, DemoInput.MoveRight, DemoInput.MoveUp, DemoInput.MoveDown),
        DemoControl.ForActions("switch the ground selection (at or below the probe, nearest to the foot)", SelectionAction),
        DemoControl.ForActions("switch the collision of the deck (group 1 of the field) on or off", DeckCollisionAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The purple slab is the deck, 0.25 above the floor; the step height of the pawn is 0.3.",
        "At or below the probe: the pawn steps onto the deck. Nearest to the foot: it stays on the floor and walks under the deck.",
        "With the collision of the deck off, the deck is crossed out in purple and its edges turn red: the pawn walks on the floor below.",
        "The strip along the edge of the deck is made of fallback triangles (cyan stars): on their edge they lose the nearest floor query to any other floor.",
    };

    public override string DocumentationPath => "docs/engine/triangle-collision-field.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        var world = game.GameManager.CurrentWorld;

        _field = new TriangleMeshCollisionField(CreateMesh());
        _field.MarkFallbackTrianglesFromFlags(FallbackFlag);
        world.CollisionField = _field;

        world.AddEntity(CreateBlock(game.GraphicsDevice, "floor", new Vector3(12f, 0.1f, 8f), new Vector3(0f, -0.05f, 0f), new Color(96, 120, 100), out _));
        world.AddEntity(CreateBlock(game.GraphicsDevice, "deck", new Vector3(6.5f, 0.05f, 5f), new Vector3(2.75f, DeckHeight - 0.025f, 1.5f), DeckColor, out _deckMaterial));

        _pawn = CreatePawn(game.GraphicsDevice);
        _controller = _pawn.GetRequiredComponent<CharacterControllerComponent>();
        world.AddEntity(_pawn);

        if (Environment.GetEnvironmentVariable("CASAENGINE_STACKED_FLOORS_DEMO_SELECTION") == nameof(CharacterFieldGroundSelection.NearestToFoot))
        {
            _controller.Settings.FieldGroundSelection = CharacterFieldGroundSelection.NearestToFoot;
        }

        if (Environment.GetEnvironmentVariable("CASAENGINE_STACKED_FLOORS_DEMO_DECK_OFF") == "1")
        {
            SetDeckCollision(false);
        }

        _autoWalk = Environment.GetEnvironmentVariable("CASAENGINE_STACKED_FLOORS_DEMO_AUTOWALK") == "1";
        _lastReport = null;
    }

    /// <summary>
    /// Y up. Triangles 0 and 1: the floor, height 0, x in [-6, 6], z in [-4, 4] (group 0). Triangles 2 and 3: the deck, height
    /// <see cref="DeckHeight"/>, x in [0, 6], z in [-1, 4] (group 1). Triangles 4 and 5: a strip of the deck along its edge,
    /// x in [-0.5, 0], with the free flag <see cref="FallbackFlag"/> (group 1). The neighbours are computed from the shared vertices.
    /// </summary>
    private static CollisionTriangleMesh CreateMesh()
    {
        var vertices = new List<Vector3>
        {
            new(-6f, 0f, -4f), new(6f, 0f, -4f), new(6f, 0f, 4f), new(-6f, 0f, 4f),
            new(0f, DeckHeight, -1f), new(6f, DeckHeight, -1f), new(6f, DeckHeight, 4f), new(0f, DeckHeight, 4f),
            new(-0.5f, DeckHeight, -1f), new(-0.5f, DeckHeight, 4f),
        };

        var triangles = new List<CollisionMeshTriangle>
        {
            new(0, 1, 2),
            new(0, 2, 3),
            new(4, 5, 6, group: DeckGroup),
            new(4, 6, 7, group: DeckGroup),
            new(8, 4, 7, group: DeckGroup, flags: FallbackFlag),
            new(8, 7, 9, group: DeckGroup, flags: FallbackFlag),
        };

        var up = Vector3.Up;
        return new CollisionTriangleMesh(vertices, CollisionTriangleMeshNeighbours.Compute(vertices, triangles, up), up);
    }

    /// <summary>The pawn: a root at the feet, a box to look at, a box collider and a character controller in footprint mode.</summary>
    private static Entity CreatePawn(GraphicsDevice graphicsDevice)
    {
        var entity = new Entity { Name = "pawn" };
        var root = new DemoRootComponent { Position = StartPosition };
        entity.RootComponent = root;

        var mesh = CreateMeshComponent(graphicsDevice, new BoxPrimitive(0.6f, 1f, 0.6f), new Color(200, 80, 70), out _);
        mesh.LocalPosition = new Vector3(0f, 0.5f, 0f);
        root.AddChildComponent(mesh);

        var body = new CollisionComponent();
        body.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        body.PhysicsDefinition.ProfileName = CollisionProfileNames.Pawn;
        body.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(0.6f, 1f, 0.6f) }) { LocalPosition = new Vector3(0f, 0.5f, 0f) });
        root.AddChildComponent(body);

        entity.AddComponent(new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings
            {
                MaxHorizontalSpeed = 3f,
                Acceleration = 30f,
                Deceleration = 35f,
                Radius = 0.3f,
                Height = 1f,
                StepHeight = StepHeight,
                GroundSnapDistance = 0.5f,
                FieldMoveMode = CharacterFieldMoveMode.Footprint,
            },
        });

        return entity;
    }

    private static Entity CreateBlock(GraphicsDevice graphicsDevice, string name, Vector3 size, Vector3 position, Color color, out LitDiffuseMaterial material)
    {
        var entity = new Entity { Name = name };
        var block = CreateMeshComponent(graphicsDevice, new BoxPrimitive(size.X, size.Y, size.Z), color, out material);
        entity.RootComponent = block;
        block.Position = position;
        return entity;
    }

    private static StaticModelComponent CreateMeshComponent(GraphicsDevice graphicsDevice, GeometricPrimitive primitive, Color color, out LitDiffuseMaterial material)
    {
        material = new LitDiffuseMaterial { DiffuseColor = color };
        var component = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(primitive) };
        component.StaticModel.Meshes[0].Initialize(graphicsDevice);
        component.StaticModel.Meshes[0].Material = material;
        return component;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 8f, 10f), new Vector3(0f, 0.3f, 0f));
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null || _field == null || _controller == null || _pawn?.RootComponent == null)
        {
            return;
        }

        if (DemoInput.WasPressed(_game, SelectionAction))
        {
            var settings = _controller.Settings;
            settings.FieldGroundSelection = settings.FieldGroundSelection == CharacterFieldGroundSelection.AtOrBelowProbe
                ? CharacterFieldGroundSelection.NearestToFoot
                : CharacterFieldGroundSelection.AtOrBelowProbe;
        }

        if (DemoInput.WasPressed(_game, DeckCollisionAction))
        {
            SetDeckCollision(!_field.IsGroupCollisionEnabled(DeckGroup));
        }

        // X of the intent is world X, Y is "away from the camera" (-Z).
        var intent = Vector2.Zero;
        if (_autoWalk)
        {
            intent = _pawn.RootComponent.Position.X < 3f ? new Vector2(1f, 0f) : Vector2.Zero;
        }
        else
        {
            intent.X = (DemoInput.IsDown(_game, DemoInput.MoveRight) ? 1f : 0f) - (DemoInput.IsDown(_game, DemoInput.MoveLeft) ? 1f : 0f);
            intent.Y = (DemoInput.IsDown(_game, DemoInput.MoveUp) ? 1f : 0f) - (DemoInput.IsDown(_game, DemoInput.MoveDown) ? 1f : 0f);
        }

        _controller.SetMoveIntent(intent);
        Report();
    }

    private void SetDeckCollision(bool enabled)
    {
        _field.SetGroupCollisionEnabled(DeckGroup, enabled);
        _deckMaterial.DiffuseColor = enabled ? DeckColor : DeckOffColor;
    }

    /// <summary>The floor the pawn stands on: the one nearest to its foot, at most one step above it.</summary>
    private int FloorUnderPawn(out bool fallback)
    {
        fallback = false;
        if (!_field.TrySampleNearestGround(_pawn.RootComponent.Position, StepHeight, float.MaxValue, 0u, out var sample))
        {
            return -1;
        }

        fallback = _field.IsTriangleFallback(sample.TriangleId);
        return sample.TriangleId;
    }

    private string DescribeFloor()
    {
        var triangle = FloorUnderPawn(out var fallback);
        if (triangle < 0)
        {
            return "none";
        }

        var name = _field.Mesh.GetTriangle(triangle).Group == DeckGroup ? "deck" : "floor";
        return fallback ? $"{name} (triangle {triangle}, fallback)" : $"{name} (triangle {triangle})";
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _field == null || _pawn?.RootComponent == null)
        {
            return;
        }

        _hud.Clear();
        _hud.Append("Ground selection: ").AppendLine(_controller.Settings.FieldGroundSelection.ToString());
        _hud.Append("Deck collision: ").AppendLine(_field.IsGroupCollisionEnabled(DeckGroup) ? "on" : "off");
        _hud.Append("Pawn height: ").AppendLine(_pawn.RootComponent.Position.Y.ToString("0.00"));

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hud.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    // One log line each time the selection, the deck state, the floor or the hundredth of the height changes.
    private void Report()
    {
        var position = _pawn.RootComponent.Position;
        var report = $"selection {_controller.Settings.FieldGroundSelection}, deck {(_field.IsGroupCollisionEnabled(DeckGroup) ? "on" : "off")}, " +
                     $"floor {DescribeFloor()}, height {MathF.Round(position.Y, 2):0.00}, grounded {_controller.IsGrounded}";

        if (report != _lastReport)
        {
            _lastReport = report;
            Logs.WriteInfo($"[StackedFloorsDemo] {report}");
        }
    }

    public override void Clean()
    {
        _game = null;
        _field = null;
        _pawn = null;
        _controller = null;
        _deckMaterial = null;
        _lastReport = null;
    }

    private sealed class DemoRootComponent : SceneComponent
    {
        public override EntityComponent Clone() => new DemoRootComponent();
    }
}
