using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Shifting a group of entities (ADR-0290): <c>World.ShiftEntities(entities, offset)</c> moves the entities the game picks by a
/// vector, in one frame, as a change of origin, and nothing else moves. The scene holds a group of three entities (an orange
/// column with a yellow ball as a child component, and a blue block) and two things that are not in the group: a green block and a red
/// column of a static entity. One key shifts the group by a fixed vector, back and forth. The group jumps in one frame while the
/// green and the red entities stay where they are, and the text in the corner reads their positions before and after.
/// <para>
/// This is the part of the operation that moves the transforms and the spatial index. The character controller, the moves in
/// progress, the physics bodies, the audio, the particles and the locked feet are added by the following steps of the feature.
/// </para>
/// <para>
/// Harness variable (optional): <c>CASAENGINE_ENTITY_SHIFT_DEMO_SHIFTED=1</c> starts the demo with the group already shifted once.
/// </para>
/// </summary>
public sealed class EntityShiftDemo : Demo
{
    private const string ShiftedVariable = "CASAENGINE_ENTITY_SHIFT_DEMO_SHIFTED";
    private const string ShiftAction = "EntityShift.Shift";

    private static readonly Vector3 ShiftVector = new(18.0f, 0.0f, 0.0f);

    private static readonly Vector3 CameraPosition = new(0.0f, 18.0f, 26.0f);
    private static readonly Vector3 CameraTarget = new(0.0f, 0.0f, 0.0f);

    private CasaEngineGame? _game;
    private readonly List<Entity> _group = new();
    private Entity? _leader;
    private Entity? _bystander;
    private Entity? _staticMarker;
    private StaticModelComponent? _ball;
    private int _shiftCount;
    private bool _shifted;
    private bool _startShifted;
    private string _shiftKey = string.Empty;
    private readonly StringBuilder _hudBuilder = new();

    public override string Title => "Entity shift";

    public override string Description =>
        "Moves a group of entities by a vector in one frame, as a change of origin. The entities of the group jump together, " +
        "children and spatial index included; the others do not move.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("shift the group by 18 units along X, then back", ShiftAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The column, its ball and the blue block jump by the same vector in one frame; the ball, a child component, follows its column.",
        "The green block and the red static column are not in the group and do not move.",
        "The positions in the corner of the screen are the ones the world reports after the shift.",
    };

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _shiftKey = DemoBindingText.KeyLabel(DemoInput.Describe(game, ShiftAction).Key);

        var world = game.GameManager.CurrentWorld;
        GraphicsDevice graphicsDevice = game.GraphicsDevice;

        AddPrimitive(
            world,
            graphicsDevice,
            "Entity shift ground",
            new BoxPrimitive(1.0f, 1.0f, 1.0f),
            new Vector3(0.0f, -0.2f, 0.0f),
            new Vector3(70.0f, 0.4f, 30.0f),
            new LitPbrMaterial { Name = "EntityShiftGround", BaseColor = new Color(120, 130, 120), Metallic = 0.0f, Roughness = 0.9f });

        var orange = new LitPbrMaterial { Name = "EntityShiftOrange", BaseColor = new Color(235, 130, 40), Metallic = 0.0f, Roughness = 0.5f };
        var yellow = new LitPbrMaterial { Name = "EntityShiftYellow", BaseColor = new Color(240, 215, 70), Metallic = 0.0f, Roughness = 0.4f };
        var blue = new LitPbrMaterial { Name = "EntityShiftBlue", BaseColor = new Color(60, 110, 220), Metallic = 0.0f, Roughness = 0.5f };
        var green = new LitPbrMaterial { Name = "EntityShiftGreen", BaseColor = new Color(70, 190, 90), Metallic = 0.0f, Roughness = 0.5f };
        var red = new LitPbrMaterial { Name = "EntityShiftRed", BaseColor = new Color(210, 60, 60), Metallic = 0.0f, Roughness = 0.5f };

        // The group: a column with a ball as a child component, and a block. Only the column and the block are listed.
        _leader = CreatePrimitiveEntity(graphicsDevice, "Entity shift leader", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(-9.0f, 1.5f, 0.0f), new Vector3(2.0f, 3.0f, 2.0f), orange);

        // A child component follows the root of its entity and takes its scale: the local values undo the (2, 3, 2) of the column,
        // so that the ball is a round 1.6 units wide, 2.5 above the column's centre.
        _ball = CreateMesh(graphicsDevice, new SpherePrimitive(1.0f, 16), new Vector3(0.0f, 2.5f / 3.0f, 0.0f), new Vector3(0.8f, 1.6f / 3.0f, 0.8f), yellow);
        _leader.RootComponent.AddChildComponent(_ball);
        world.AddEntity(_leader);
        _group.Add(_leader);

        _group.Add(AddPrimitive(world, graphicsDevice, "Entity shift follower", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(-6.0f, 0.75f, 4.0f), new Vector3(1.5f), blue));

        // Not in the group: a movable block and a static column.
        _bystander = AddPrimitive(world, graphicsDevice, "Entity shift bystander", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(0.0f, 1.0f, -6.0f), new Vector3(2.0f), green);
        _staticMarker = AddPrimitive(world, graphicsDevice, "Entity shift static marker", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(0.0f, 2.0f, 10.0f), new Vector3(1.5f, 4.0f, 1.5f), red);
        _staticMarker.Policies.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);

        // The entities enter the world at its next update: the group is shifted from the first update of the demo that sees it.
        _startShifted = Environment.GetEnvironmentVariable(ShiftedVariable) == "1";
    }

    public override void ConfigureSceneLighting(World world)
    {
        var settings = world.EnvironmentSettings;
        settings.Type = EnvironmentType.None;
        settings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        settings.BackgroundColor = new Color(150, 185, 225);
        settings.AmbientColor = new Vector3(0.45f);
        settings.MarkDirty();

        DemoSceneLightRig.AddDirectionalLight(
            world,
            "EntityShiftSun",
            Vector3.Normalize(new Vector3(0.4f, -0.8f, -0.45f)),
            Color.White,
            Color.White,
            1.2f,
            castShadows: false);
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, CameraPosition, CameraTarget);
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null)
        {
            return;
        }

        if (_startShifted && _leader?.World != null)
        {
            _startShifted = false;
            Shift();
        }

        if (DemoInput.WasPressed(_game, ShiftAction))
        {
            Shift();
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _leader?.RootComponent == null || _ball == null || _bystander?.RootComponent == null || _staticMarker?.RootComponent == null)
        {
            return;
        }

        _hudBuilder.Clear();
        _hudBuilder.AppendLine("=== Entity shift ===");
        _hudBuilder.AppendLine($"[{_shiftKey}] Shift the group by {Format(ShiftVector)} (then back)   shifts: {_shiftCount}");
        _hudBuilder.AppendLine($"Group leader (orange):  {Format(_leader.RootComponent.Position)}");
        _hudBuilder.AppendLine($"Group ball, a child component (yellow):  {Format(_ball.Position)}");
        _hudBuilder.AppendLine($"Bystander (green, not in the group):  {Format(_bystander.RootComponent.Position)}");
        _hudBuilder.AppendLine($"Static marker (red, not in the group):  {Format(_staticMarker.RootComponent.Position)}");

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudBuilder.ToString(), new Vector2(10f, 10f), Color.Black);
        spriteBatch.End();
    }

    public override void Clean()
    {
        _group.Clear();
        _leader = null;
        _ball = null;
        _bystander = null;
        _staticMarker = null;
        _shiftCount = 0;
        _shifted = false;
        _startShifted = false;
        _game = null;
    }

    private static string Format(Vector3 value)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        return $"({value.X.ToString("F1", culture)}, {value.Y.ToString("F1", culture)}, {value.Z.ToString("F1", culture)})";
    }

    private void Shift()
    {
        if (_game == null)
        {
            return;
        }

        // The group goes forth, then back: the second press undoes the first.
        _shifted = !_shifted;
        _game.GameManager.CurrentWorld.ShiftEntities(_group, _shifted ? ShiftVector : -ShiftVector);
        _shiftCount++;
    }

    private static Entity CreatePrimitiveEntity(
        GraphicsDevice graphicsDevice,
        string name,
        GeometricPrimitive primitive,
        Vector3 position,
        Vector3 scale,
        MaterialBase material)
    {
        var entity = new Entity { Name = name };
        entity.RootComponent = CreateMesh(graphicsDevice, primitive, position, scale, material);
        return entity;
    }

    private static StaticModelComponent CreateMesh(
        GraphicsDevice graphicsDevice,
        GeometricPrimitive primitive,
        Vector3 position,
        Vector3 scale,
        MaterialBase material)
    {
        var mesh = new StaticModelComponent { CastShadows = false };
        mesh.StaticModel = StaticModel.CreateFromPrimitive(primitive);
        mesh.StaticModel.Meshes[0].Initialize(graphicsDevice);
        mesh.StaticModel.Meshes[0].Material = material;
        mesh.LocalPosition = position;
        mesh.LocalScale = scale;
        return mesh;
    }

    private static Entity AddPrimitive(
        World world,
        GraphicsDevice graphicsDevice,
        string name,
        GeometricPrimitive primitive,
        Vector3 position,
        Vector3 scale,
        MaterialBase material)
    {
        Entity entity = CreatePrimitiveEntity(graphicsDevice, name, primitive, position, scale, material);
        world.AddEntity(entity);
        return entity;
    }
}
