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
using CasaEngine.Framework.Scene.Regions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A pawn walks on a <see cref="TriangleMeshCollisionField"/>: a lower floor, a ramp and an upper platform, all made of
/// triangles that know their neighbours. The character controller runs in <see cref="CharacterFieldMoveMode.TriangleMover"/>
/// mode: it keeps the triangle it stands on, slides along the edges it cannot cross and stays one radius away from them.
/// The ramp is group 1 of the mesh: switching the group off at run time cuts the two levels apart.
/// The physics debug view draws the field: green edges can be crossed, red ones block, yellow is the pawn's last moves.
/// Two ground regions (<c>World.GroundRegions</c>) are drawn by the physics debug view and the pawn raises their enter, inside
/// and exit events; two interactive solids stand on the floor, and the action key asks <c>SolidRegistry.TryFindInteractionTarget</c>
/// who is in front of the pawn, with the orientation of its root, which the demo writes from the last move intent.
/// Set <c>CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK=1</c> to make the pawn walk on its own: across the first region, then it
/// looks toward each solid and asks for its target, then it walks up the ramp. The region events, the answers and the
/// triangle and the height it reaches are written to the log.
/// </summary>
public class TriangleCollisionFieldDemo : Demo
{
    private const float UpperHeight = 1.5f;
    private const int RampGroup = 1;
    private const string ToggleRampAction = "TriangleField.ToggleRamp";
    private const string InteractAction = "TriangleField.Interact";

    private const int FloorRegionId = 1;
    private const int PlatformRegionId = 2;
    private const float InteractRange = 3f;
    private const float InteractConeHalfAngle = MathF.PI / 6f;
    private const float InteractVerticalGap = 1.5f;
    private const float AutoWalkSettleSeconds = 0.6f;
    private const int HudEventCount = 3;

    private static readonly Vector3 StartPosition = new(-3f, 0f, 0f);

    // The two interactive solids, on the floor to the north (+Z, toward the camera) and the south of the pawn's path.
    private static readonly Vector3 SignpostPosition = new(-0.3f, 0.5f, 2f);
    private static readonly Vector3 ChestPosition = new(-0.3f, 0.5f, -2f);

    private enum AutoWalkPhase
    {
        CrossRegion,
        Settle,
        ClimbRamp,
    }

    private CasaEngineGame _game;
    private TriangleMeshCollisionField _field;
    private Entity _pawn;
    private CharacterControllerComponent _controller;
    private LitDiffuseMaterial _rampMaterial;
    private bool _autoWalk;
    private string _lastReport;

    // Ground regions and interaction: the events are logged and kept for the on-screen text.
    private GroundRegionSystem _regions;
    private readonly HashSet<int> _insideLogged = [];
    private readonly string[] _lastEvents = new string[HudEventCount];
    private int _eventCount;
    private string _lastTarget = "-";
    private AutoWalkPhase _autoWalkPhase;
    private float _settleRemaining;
    private bool _exitedFloorRegion;
    private readonly StringBuilder _hud = new();

    public override string Title => "Triangle collision field demo";

    public override string Description =>
        "A pawn walks on a collision field made of triangles: a floor, a ramp and an upper platform. The pawn slides " +
        "along the border and keeps its radius away from it. Switch the ramp off to cut the two levels apart. Two yellow " +
        "ground regions tell when the pawn enters, stays in and leaves them, and the action key shows which of the two " +
        "interactive solids is in front of the pawn.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("move the pawn", DemoInput.MoveLeft, DemoInput.MoveRight, DemoInput.MoveUp, DemoInput.MoveDown),
        DemoControl.ForActions("switch the ramp (group 1 of the field) on or off", ToggleRampAction),
        DemoControl.ForActions("ask who is in front of the pawn (the pawn faces its last move)", InteractAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Green edges can be crossed, red edges block: the pawn slides along them, one radius inside.",
        "The ramp is a group of triangles: when it is off, its edges turn red and its triangles are crossed out in grey.",
        "The yellow triangle and circle are the last moves of the pawn: the triangle it stands on and its radius.",
        "The yellow rectangles are ground regions: the on-screen text shows the region under the pawn and its last events.",
        "The two small blocks on the floor are interactive solids (they are not drawn by the debug view): the action key names the one the pawn faces, or none.",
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

        world.AddEntity(CreateSolid(game.GraphicsDevice, "Signpost", SignpostPosition, new Color(200, 120, 60)));
        world.AddEntity(CreateSolid(game.GraphicsDevice, "Chest", ChestPosition, new Color(60, 150, 200)));

        _pawn = CreatePawn(game.GraphicsDevice);
        _controller = _pawn.GetRequiredComponent<CharacterControllerComponent>();
        world.AddEntity(_pawn);

        // Two regions of the ground, drawn by the physics debug view: a mat on the floor and a pad on the platform.
        _regions = world.GroundRegions;
        _regions.Add(FloorRegionId, RegionCorners(-2f, -0.5f, 0.02f), Vector3.Up);
        _regions.Add(PlatformRegionId, RegionCorners(4f, 5.5f, UpperHeight + 0.02f), Vector3.Up);
        _regions.EventRaised += OnRegionEvent;

        _autoWalk = Environment.GetEnvironmentVariable("CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK") == "1";
        _autoWalkPhase = AutoWalkPhase.CrossRegion;
        _exitedFloorRegion = false;
        _lastReport = null;
    }

    /// <summary>A rectangle of the ground, x from <paramref name="minX"/> to <paramref name="maxX"/> and z from -1.5 to 1.5.</summary>
    private static Vector3[] RegionCorners(float minX, float maxX, float height)
    {
        return new[]
        {
            new Vector3(minX, height, -1.5f), new Vector3(maxX, height, -1.5f),
            new Vector3(maxX, height, 1.5f), new Vector3(minX, height, 1.5f),
        };
    }

    /// <summary>A small block that is an interactive solid: its entity has a <see cref="SolidCylinderComponent"/>.</summary>
    private static Entity CreateSolid(GraphicsDevice graphicsDevice, string name, Vector3 position, Color color)
    {
        var entity = CreateBlock(graphicsDevice, name, new Vector3(0.5f, 1f, 0.5f), position, color, out _);
        entity.AddComponent(new SolidCylinderComponent { Radius = 0.25f, HalfHeight = 0.5f, IsInteractive = true });
        return entity;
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

        // A small nose on the local +Z side: it shows where the pawn looks, which is what the interaction search uses.
        var nose = CreateMeshComponent(graphicsDevice, new BoxPrimitive(0.2f, 0.2f, 0.3f), new Color(250, 230, 120), out _);
        nose.LocalPosition = new Vector3(0f, 0.7f, 0.4f);
        root.AddChildComponent(nose);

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
                RaisesRegionEvents = true,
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
            intent = AutoWalkIntent((float)gameTime.ElapsedGameTime.TotalSeconds);
        }
        else
        {
            intent.X = (DemoInput.IsDown(_game, DemoInput.MoveRight) ? 1f : 0f) - (DemoInput.IsDown(_game, DemoInput.MoveLeft) ? 1f : 0f);
            intent.Y = (DemoInput.IsDown(_game, DemoInput.MoveUp) ? 1f : 0f) - (DemoInput.IsDown(_game, DemoInput.MoveDown) ? 1f : 0f);
        }

        // The controller does not orient the root in this mode: the demo turns it toward the last move intent.
        if (intent != Vector2.Zero)
        {
            Face(new Vector3(intent.X, 0f, -intent.Y));
        }

        _controller.SetMoveIntent(intent);

        if (DemoInput.WasPressed(_game, InteractAction))
        {
            Interact();
        }

        Report();
    }

    /// <summary>
    /// The automatic walk: across the first region, a short stop in which the pawn looks toward each solid and asks for its
    /// target, then up the ramp as before.
    /// </summary>
    private Vector2 AutoWalkIntent(float elapsedSeconds)
    {
        switch (_autoWalkPhase)
        {
            case AutoWalkPhase.CrossRegion:
                if (_exitedFloorRegion)
                {
                    _autoWalkPhase = AutoWalkPhase.Settle;
                    _settleRemaining = AutoWalkSettleSeconds;
                    return Vector2.Zero;
                }

                return new Vector2(1f, 0f);

            case AutoWalkPhase.Settle:
                _settleRemaining -= elapsedSeconds;
                if (_settleRemaining > 0f)
                {
                    return Vector2.Zero;
                }

                // Two fixed orientations, one toward each solid (the first is on the +Z side, the second on the -Z side).
                Face(Vector3.UnitZ);
                Interact();
                Face(-Vector3.UnitZ);
                Interact();
                _autoWalkPhase = AutoWalkPhase.ClimbRamp;
                return new Vector2(1f, 0f);

            default:
                return new Vector2(1f, 0f);
        }
    }

    /// <summary>Turns the root of the pawn so that its local +Z points along <paramref name="direction"/> (on the ground plane).</summary>
    private void Face(Vector3 direction)
    {
        var yaw = MathF.Atan2(direction.X, direction.Z);
        _pawn.RootComponent.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, yaw);
    }

    /// <summary>Asks the solids of the world who is in front of the pawn, with the orientation of its root, and logs the answer.</summary>
    private void Interact()
    {
        var facing = Vector3.Transform(Vector3.UnitZ, _pawn.RootComponent.Orientation);
        var found = _pawn.World.Solids.TryFindInteractionTarget(
            _pawn, facing, Vector3.Up, InteractRange, InteractConeHalfAngle, InteractVerticalGap, out var target);
        _lastTarget = found ? target.Name : "none";
        Logs.WriteInfo($"[Interaction] {_lastTarget}");
    }

    private void OnRegionEvent(GroundRegionEvent regionEvent)
    {
        var id = regionEvent.Region.Id;
        switch (regionEvent.Kind)
        {
            case GroundRegionEventKind.Entered:
                _insideLogged.Remove(id);
                Remember($"Entered {id}");
                break;
            case GroundRegionEventKind.Inside:
                // Written once per entry, so that the log is not flooded.
                if (!_insideLogged.Add(id))
                {
                    return;
                }

                Remember($"Inside {id}");
                break;
            default:
                _insideLogged.Remove(id);
                if (id == FloorRegionId)
                {
                    _exitedFloorRegion = true;
                }

                Remember($"Exited {id}");
                break;
        }
    }

    private void Remember(string text)
    {
        Logs.WriteInfo($"[GroundRegion] {text}");
        _lastEvents[_eventCount % HudEventCount] = text;
        _eventCount++;
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _regions == null || _pawn?.RootComponent == null)
        {
            return;
        }

        _hud.Clear();
        _hud.Append("Region: ")
            .AppendLine(_regions.TryFindFirstContaining(_pawn.RootComponent.Position, out var region) ? region.Id.ToString() : "none");
        _hud.Append("Last events:");
        for (var i = 0; i < Math.Min(_eventCount, HudEventCount); i++)
        {
            _hud.Append("  ").Append(_lastEvents[(_eventCount - 1 - i) % HudEventCount]);
        }

        _hud.AppendLine();
        _hud.Append("Last target: ").AppendLine(_lastTarget);

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hud.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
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
        if (_regions != null)
        {
            _regions.EventRaised -= OnRegionEvent;
            _regions = null;
        }

        _insideLogged.Clear();
        Array.Clear(_lastEvents);
        _eventCount = 0;
        _lastTarget = "-";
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
