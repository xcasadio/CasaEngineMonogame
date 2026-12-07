using System;
using System.Collections.Generic;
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
/// A pawn walks on a <see cref="TriangleMeshCollisionField"/>: a lower floor, a ramp and an upper platform, all made of
/// triangles that know their neighbours. The character controller runs in <see cref="CharacterFieldMoveMode.TriangleMover"/>
/// mode: it keeps the triangle it stands on, slides along the edges it cannot cross and stays one radius away from them.
/// The ramp is group 1 of the mesh: switching the group off at run time cuts the two levels apart.
/// The physics debug view draws the field: green edges can be crossed, red ones block, yellow is the pawn's last moves.
/// Set <c>CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK=1</c> to make the pawn walk up the ramp on its own, which writes the
/// triangle and the height it reaches to the log.
/// </summary>
public class TriangleCollisionFieldDemo : Demo
{
    private const float UpperHeight = 1.5f;
    private const int RampGroup = 1;
    private const string ToggleRampAction = "TriangleField.ToggleRamp";

    private static readonly Vector3 StartPosition = new(-3f, 0f, 0f);

    private CasaEngineGame _game;
    private TriangleMeshCollisionField _field;
    private Entity _pawn;
    private CharacterControllerComponent _controller;
    private LitDiffuseMaterial _rampMaterial;
    private bool _autoWalk;
    private string _lastReport;

    public override string Title => "Triangle collision field demo";

    public override string Description =>
        "A pawn walks on a collision field made of triangles: a floor, a ramp and an upper platform. The pawn slides " +
        "along the border and keeps its radius away from it. Switch the ramp off to cut the two levels apart.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("move the pawn", DemoInput.MoveLeft, DemoInput.MoveRight, DemoInput.MoveUp, DemoInput.MoveDown),
        DemoControl.ForActions("switch the ramp (group 1 of the field) on or off", ToggleRampAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Green edges can be crossed, red edges block: the pawn slides along them, one radius inside.",
        "The ramp is a group of triangles: when it is off, its edges turn red and its triangles are crossed out in grey.",
        "The yellow triangle and circle are the last moves of the pawn: the triangle it stands on and its radius.",
    };

    public override string DocumentationPath => "docs/engine/triangle-collision-field.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        var world = game.GameManager.CurrentWorld;

        _field = new TriangleMeshCollisionField(CreateMesh());
        world.CollisionField = _field;

        world.AddEntity(CreateBlock(game.GraphicsDevice, "floor", new Vector3(6f, 0.1f, 8f), new Vector3(-3f, -0.05f, 0f), new Color(96, 120, 100), out _));
        world.AddEntity(CreateBlock(game.GraphicsDevice, "platform", new Vector3(3f, UpperHeight, 8f), new Vector3(4.5f, UpperHeight * 0.5f - 0.05f, 0f), new Color(120, 110, 140), out _));
        world.AddEntity(CreateBlock(game.GraphicsDevice, "ramp marker", new Vector3(3f, 0.05f, 2f), new Vector3(1.5f, -0.05f, 0f), new Color(220, 190, 80), out _rampMaterial));

        _pawn = CreatePawn(game.GraphicsDevice);
        _controller = _pawn.GetRequiredComponent<CharacterControllerComponent>();
        world.AddEntity(_pawn);

        _autoWalk = Environment.GetEnvironmentVariable("CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK") == "1";
        _lastReport = null;
    }

    /// <summary>
    /// Vertices on a grid of x in {-6, 0, 3, 6} and z in {-4, -1, 1, 4}; the height is 0 left of x = 3 and
    /// <see cref="UpperHeight"/> from x = 3. Two triangles per cell: three cells of floor, one cell of ramp
    /// (group 1, z in [-1, 1]) and three cells of platform. The neighbours are computed from the shared vertices.
    /// </summary>
    private static CollisionTriangleMesh CreateMesh()
    {
        float[] xs = { -6f, 0f, 3f, 6f };
        float[] zs = { -4f, -1f, 1f, 4f };
        var vertices = new List<Vector3>();

        foreach (var x in xs)
        {
            foreach (var z in zs)
            {
                vertices.Add(new Vector3(x, x >= 3f ? UpperHeight : 0f, z));
            }
        }

        var triangles = new List<CollisionMeshTriangle>();

        void AddCell(int column, int row, int group)
        {
            var v00 = column * zs.Length + row;
            var v01 = v00 + 1;
            var v10 = v00 + zs.Length;
            var v11 = v10 + 1;
            triangles.Add(new CollisionMeshTriangle(v00, v10, v11, group: group));
            triangles.Add(new CollisionMeshTriangle(v00, v11, v01, group: group));
        }

        for (var row = 0; row < 3; row++)
        {
            AddCell(0, row, 0);
            AddCell(2, row, 0);
        }

        AddCell(1, 1, RampGroup);

        var up = Vector3.Up;
        return new CollisionTriangleMesh(vertices, CollisionTriangleMeshNeighbours.Compute(vertices, triangles, up), up);
    }

    /// <summary>
    /// The pawn: a root that carries the feet position, a box to look at, a box collider (the controller reads its
    /// footprint and height) and a character controller in triangle mover mode.
    /// </summary>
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
                MaxHorizontalSpeed = 4f,
                Acceleration = 30f,
                Deceleration = 35f,
                Radius = 0.3f,
                Height = 1f,
                StepHeight = 0.3f,
                GroundSnapDistance = 0.5f,
                FieldMoveMode = CharacterFieldMoveMode.TriangleMover,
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
        DemoCameraFraming.Frame(camera, new Vector3(0f, 11f, 12f), new Vector3(0f, 0.5f, 0f));
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null || _field == null || _controller == null || _pawn?.RootComponent == null)
        {
            return;
        }

        if (DemoInput.WasPressed(_game, ToggleRampAction))
        {
            _field.SetGroupActive(RampGroup, !_field.IsGroupActive(RampGroup));
            _rampMaterial.DiffuseColor = _field.IsGroupActive(RampGroup) ? new Color(220, 190, 80) : new Color(70, 70, 70);
        }

        // X of the intent is world X, Y is "away from the camera" (-Z).
        var intent = Vector2.Zero;
        if (_autoWalk)
        {
            intent.X = 1f;
        }
        else
        {
            intent.X = (DemoInput.IsDown(_game, DemoInput.MoveRight) ? 1f : 0f) - (DemoInput.IsDown(_game, DemoInput.MoveLeft) ? 1f : 0f);
            intent.Y = (DemoInput.IsDown(_game, DemoInput.MoveUp) ? 1f : 0f) - (DemoInput.IsDown(_game, DemoInput.MoveDown) ? 1f : 0f);
        }

        _controller.SetMoveIntent(intent);
        Report();
    }

    // One log line each time the triangle, the ramp state or the tenth of the height changes.
    private void Report()
    {
        var position = _pawn.RootComponent.Position;
        var report = $"triangle {_controller.FieldTriangle}, ramp {(_field.IsGroupActive(RampGroup) ? "on" : "off")}, " +
                     $"height {MathF.Round(position.Y, 1):0.0}, grounded {_controller.IsGrounded}";

        if (report != _lastReport)
        {
            _lastReport = report;
            Logs.WriteInfo($"[TriangleCollisionFieldDemo] {report}");
        }
    }

    public override void Clean()
    {
        _game = null;
        _field = null;
        _pawn = null;
        _controller = null;
        _rampMaterial = null;
        _lastReport = null;
    }

    private sealed class DemoRootComponent : SceneComponent
    {
        public override EntityComponent Clone() => new DemoRootComponent();
    }
}
