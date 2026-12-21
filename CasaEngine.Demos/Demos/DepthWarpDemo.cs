using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The render-only depth warp of the world environment (ADR-0322): a long field of pillars of every height that recede in depth,
/// drawn with the three kinds of static surface (lit diffuse, PBR and unlit) and two skinned characters. The warp is a block of the
/// world environment, <c>world.EnvironmentSettings.DepthWarp</c>: the height of everything above the pivot height shrinks with the
/// view depth, down to nothing at 1/strength, so the field flattens toward the horizon. Nothing but the drawing changes: the
/// geometry the physics and the collisions see is the real one. One key turns the warp on and off; the two fields of the block, the
/// pivot height and the strength, are tuned live: one key picks the field and two raise or lower it. The text in the corner shows the values.
/// <para>
/// The depth pre-pass and the shadow pass are warped like the colour passes (ADR-0322): the sun casts shadows, and the shadow of a
/// pillar or of the near character stays under it on the warped ground. The SSAO is turned on with the harness variables of the
/// demo game (<c>CASAENGINE_DEMO_COLOR_PIPELINE=LinearHdr</c> and <c>CASAENGINE_DEMO_SSAO=1</c>): it reads the warped depth.
/// </para>
/// <para>
/// Harness variables (optional): <c>CASAENGINE_DEPTH_WARP_DEMO_ENABLED=0</c> starts the demo with the warp off,
/// <c>CASAENGINE_DEPTH_WARP_DEMO_SHADOWS=0</c> switches the shadows off, and <c>CASAENGINE_DEPTH_WARP_DEMO_SECOND_VIEW=1</c>
/// splits the window into two views of two different cameras, each warped from its own camera. A split of back-buffer views with
/// shadows on needs the <c>LinearHdr</c> colour pipeline: on the <c>Legacy</c> pipeline the shadow views are copied to the back
/// buffer one after the other, and binding the back buffer again clears the view drawn before it (ADR-0105). The demo therefore
/// puts the world in <c>LinearHdr</c> when it starts with two views and shadows; with <c>CASAENGINE_DEMO_COLOR_PIPELINE=Legacy</c>
/// set explicitly, only the last view is visible unless the shadows are off.
/// </para>
/// </summary>
public sealed class DepthWarpDemo : Demo
{
    private const string EnabledVariable = "CASAENGINE_DEPTH_WARP_DEMO_ENABLED";
    private const string ShadowsVariable = "CASAENGINE_DEPTH_WARP_DEMO_SHADOWS";
    private const string SecondViewVariable = "CASAENGINE_DEPTH_WARP_DEMO_SECOND_VIEW";
    private const string ToggleAction = "DepthWarp.Toggle";
    private const string NextFieldAction = "DepthWarp.NextField";
    private const string IncreaseAction = "DepthWarp.Increase";
    private const string DecreaseAction = "DepthWarp.Decrease";

    private const float DefaultPivotHeight = 0.0f;
    private const float DefaultStrength = 0.01f;
    private const float PivotHeightStep = 0.5f;
    private const float StrengthStep = 0.001f;

    private const int Rows = 12;
    private const int Columns = 7;
    private const float ColumnSpacing = 6.0f;
    private const float RowSpacing = 14.0f;
    private const float FirstRowZ = -10.0f;
    private const float PillarWidth = 2.4f;
    private const float SkinnedScale = 0.045f;

    private static readonly string[] FieldNames = { "Pivot height", "Strength" };

    private static readonly Vector3 CameraPosition = new(0.0f, 7.0f, 24.0f);
    private static readonly Vector3 CameraTarget = new(0.0f, 1.0f, -80.0f);

    // The camera of the second view: to the side and higher, looking across the field.
    private static readonly Vector3 SecondCameraPosition = new(-28.0f, 14.0f, -4.0f);
    private static readonly Vector3 SecondCameraTarget = new(8.0f, 0.0f, -70.0f);

    private CasaEngineGame? _game;
    private bool _enabled = true;
    private float _pivotHeight = DefaultPivotHeight;
    private float _strength = DefaultStrength;
    private int _field;
    private PerspectiveCameraComponent? _secondCamera;
    private string _toggleKey = string.Empty;
    private string _fieldKey = string.Empty;
    private string _increaseKey = string.Empty;
    private string _decreaseKey = string.Empty;
    private readonly StringBuilder _hudBuilder = new();

    public override string Title => "Depth warp";

    public override string Description =>
        "A render-only warp of the world environment that flattens the heights above a pivot altitude with the view depth. " +
        "Lit, PBR and unlit pillars and skinned characters flatten toward the horizon, with their shadows and depth; only the drawing changes.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("turn the depth warp on or off", ToggleAction),
        DemoControl.ForActions("pick the field to change: pivot height, strength", NextFieldAction),
        DemoControl.ForActions("raise or lower the picked field", IncreaseAction, DecreaseAction),
    };

    public override string DocumentationPath => "docs/engine/depth-warp.md";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "With the warp on, the pillars shrink with their distance and the far rows are nearly flat; with it off they are the real pillars.",
        "The three static surfaces and the skinned characters are flattened by the same law.",
        "The shadows of the pillars and of the near character stay under them: the shadow pass is warped like the colour pass.",
        "The pivot height and the strength can be changed live; the values read in the corner of the screen.",
    };

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _toggleKey = KeyOf(game, ToggleAction);
        _fieldKey = KeyOf(game, NextFieldAction);
        _increaseKey = KeyOf(game, IncreaseAction);
        _decreaseKey = KeyOf(game, DecreaseAction);
        _enabled = Environment.GetEnvironmentVariable(EnabledVariable) != "0";

        var world = game.GameManager.CurrentWorld;
        GraphicsDevice graphicsDevice = game.GraphicsDevice;

        AddGround(world, graphicsDevice);
        AddPillars(world, graphicsDevice);
        AddCharacters(game, world);
        ApplyWarp(world.EnvironmentSettings);
    }

    public override void ConfigureSceneLighting(World world)
    {
        var settings = world.EnvironmentSettings;
        settings.Type = EnvironmentType.None;
        settings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        settings.BackgroundColor = new Color(150, 185, 225);
        settings.AmbientColor = new Vector3(0.45f);

        // Shadows are off by default in the engine: the world turns them on. The map follows the camera, 64 units around it.
        settings.Shadows.Enabled = Environment.GetEnvironmentVariable(ShadowsVariable) != "0";
        settings.Shadows.Resolution = 2048;
        settings.Shadows.DepthBias = 0.001f;
        settings.Shadows.NormalBias = 0.002f;
        settings.Shadows.MaxDistance = 64.0f;

        // Two views with shadows: the Legacy pipeline would leave only the last view on the back buffer (see the summary).
        if (settings.Shadows.Enabled && Environment.GetEnvironmentVariable(SecondViewVariable) == "1")
        {
            settings.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
        }

        settings.MarkDirty();

        DemoSceneLightRig.AddDirectionalLight(
            world,
            "DepthWarpSun",
            Vector3.Normalize(new Vector3(0.4f, -0.8f, -0.45f)),
            Color.White,
            Color.White,
            1.2f,
            castShadows: true);
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        CameraComponent camera = base.CreateCamera(game);
        if (Environment.GetEnvironmentVariable(SecondViewVariable) == "1")
        {
            var entity = new Entity { Name = "Depth warp second camera" };
            _secondCamera = new PerspectiveCameraComponent();
            entity.RootComponent = _secondCamera;
            entity.Initialize();
            game.GameManager.CurrentWorld.AddEntity(entity);
        }

        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, CameraPosition, CameraTarget);
        if (_secondCamera == null || _game == null)
        {
            return;
        }

        // Two views of the same world side by side (the layout of the split-screen demo), each with its own camera: the warp of
        // each one is measured from its own camera, in the colour, depth and shadow passes.
        var presentation = _game.GraphicsDevice.PresentationParameters;
        var viewManager = _game.GameManager.ViewManager;
        var sceneArea = viewManager.GetLayoutArea(presentation.BackBufferWidth, presentation.BackBufferHeight);
        var rectangles = SplitScreenLayout.Compute(sceneArea, 2, SplitMode.Vertical);

        var first = (PerspectiveCameraComponent)camera;
        first.OnScreenResized(rectangles[0].Width, rectangles[0].Height);
        _secondCamera.SetPositionAndTarget(SecondCameraPosition, SecondCameraTarget);
        _secondCamera.OnScreenResized(rectangles[1].Width, rectangles[1].Height);

        var world = _game.GameManager.CurrentWorld;
        viewManager.Clear();
        viewManager.AutoLayoutMode = SplitMode.Vertical;
        viewManager.Add(new RenderView(world, first, new BackBufferSurface(rectangles[0])) { Name = "Depth warp view 1" });
        viewManager.Add(new RenderView(world, _secondCamera, new BackBufferSurface(rectangles[1])) { Name = "Depth warp view 2" });
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null)
        {
            return;
        }

        bool changed = false;
        if (DemoInput.WasPressed(_game, ToggleAction))
        {
            _enabled = !_enabled;
            changed = true;
        }

        if (DemoInput.WasPressed(_game, NextFieldAction))
        {
            _field = (_field + 1) % FieldNames.Length;
        }

        if (DemoInput.WasPressed(_game, IncreaseAction))
        {
            AdjustField(+1);
            changed = true;
        }

        if (DemoInput.WasPressed(_game, DecreaseAction))
        {
            AdjustField(-1);
            changed = true;
        }

        if (changed)
        {
            ApplyWarp(_game.GameManager.CurrentWorld.EnvironmentSettings);
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _game == null)
        {
            return;
        }

        DepthWarpSettings warp = game.GameManager.CurrentWorld.EnvironmentSettings.DepthWarp;
        CultureInfo culture = CultureInfo.InvariantCulture;
        _hudBuilder.Clear();
        _hudBuilder.AppendLine("=== Depth warp ===");
        _hudBuilder.AppendLine($"[{_toggleKey}] Warp: {(warp.Enabled ? "On" : "Off")}");
        _hudBuilder.AppendLine($"[{_fieldKey}] Field: {FieldNames[_field]}   [{_decreaseKey}]/[{_increaseKey}] Change");
        _hudBuilder.AppendLine($"{(_field == 0 ? ">" : " ")} Pivot height: {warp.PivotHeight.ToString("F1", culture)}");
        _hudBuilder.AppendLine($"{(_field == 1 ? ">" : " ")} Strength: {warp.Strength.ToString("F3", culture)} (flat at depth {(1.0f / MathF.Max(warp.Strength, 1e-6f)).ToString("F0", culture)})");

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudBuilder.ToString(), new Vector2(10f, 10f), Color.Black);
        spriteBatch.End();
    }

    // The warp belongs to the world, not to the demo: put the environment back to the engine defaults.
    public override void Clean()
    {
        if (_game?.GameManager.CurrentWorld is { } world)
        {
            if (_secondCamera != null)
            {
                _game.GameManager.ViewManager.Clear();
            }

            world.EnvironmentSettings.ResetToDefaults();
            world.EnvironmentSettings.MarkDirty();
        }

        _secondCamera = null;
        _game = null;
    }

    private static string KeyOf(CasaEngineGame game, string action) => DemoBindingText.KeyLabel(DemoInput.Describe(game, action).Key);

    // direction is +1 or -1. The strength never goes below 0 (no warp).
    private void AdjustField(int direction)
    {
        if (_field == 0)
        {
            _pivotHeight += direction * PivotHeightStep;
        }
        else
        {
            _strength = MathF.Max(0.0f, _strength + direction * StrengthStep);
        }
    }

    private void ApplyWarp(WorldEnvironmentSettings settings)
    {
        DepthWarpSettings warp = settings.DepthWarp;
        warp.Enabled = _enabled;
        warp.PivotHeight = _pivotHeight;
        warp.Strength = _strength;

        // MarkDirty raises the version of the settings, which is how the renderer's cached resolved environment knows to rebuild.
        settings.MarkDirty();
    }

    private static void AddGround(World world, GraphicsDevice graphicsDevice)
    {
        AddPrimitive(
            world,
            graphicsDevice,
            "Depth warp ground",
            new BoxPrimitive(120.0f, 0.4f, 400.0f),
            new Vector3(0.0f, -0.2f, -150.0f),
            Vector3.One,
            new LitPbrMaterial { Name = "DepthWarpGround", BaseColor = new Color(110, 140, 95), Metallic = 0.0f, Roughness = 0.9f },
            castShadows: false);
    }

    private static void AddPillars(World world, GraphicsDevice graphicsDevice)
    {
        var lit = new LitDiffuseMaterial
        {
            Name = "DepthWarpLit",
            DiffuseColor = new Color(214, 160, 60),
            AmbientColor = new Vector3(0.3f),
            SpecularColor = new Vector3(0.4f),
            SpecularPower = 32.0f,
        };
        var pbr = new LitPbrMaterial { Name = "DepthWarpPbr", BaseColor = new Color(60, 120, 215, 255), Metallic = 0.0f, Roughness = 0.4f };
        var unlit = new UnlitTextureMaterial { Name = "DepthWarpUnlit", Tint = new Color(225, 95, 85) };

        for (int row = 0; row < Rows; row++)
        {
            float z = FirstRowZ - row * RowSpacing;
            for (int column = 0; column < Columns; column++)
            {
                // A deterministic height between 2 and 8: no two neighbours alike.
                float height = 2.0f + ((row * 7 + column * 3) % 5) * 1.5f;
                float x = (column - (Columns - 1) * 0.5f) * ColumnSpacing;
                MaterialBase material = (row + column) % 3 == 0 ? lit : (row + column) % 3 == 1 ? pbr : unlit;
                AddPrimitive(
                    world,
                    graphicsDevice,
                    $"Depth warp pillar {row}-{column}",
                    new BoxPrimitive(1.0f, 1.0f, 1.0f),
                    new Vector3(x, height * 0.5f, z),
                    new Vector3(PillarWidth, height, PillarWidth),
                    material);
            }
        }
    }

    private static void AddCharacters(CasaEngineGame game, World world)
    {
        var skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>("SkinnedMesh\\kid_idle.model");
        skinnedMesh.Initialize(game.AssetContentManager);

        // One near the camera, one far: both are flattened by the depth of each vertex.
        AddSkinned(world, skinnedMesh, "Depth warp skinned near", new Vector3(0.0f, 0.0f, 6.0f), 1.0f);
        AddSkinned(world, skinnedMesh, "Depth warp skinned far", new Vector3(-3.0f, 0.0f, -45.0f), 4.0f);
    }

    private static void AddSkinned(World world, SkinnedMesh skinnedMesh, string name, Vector3 position, float scaleFactor)
    {
        var entity = new Entity { Name = name };
        var component = new SkinnedMeshComponent
        {
            SkinnedMesh = skinnedMesh,
            SkinningModeSelection = SkinningModeSelection.LinearBlend,
            CastShadows = true,
            ReceiveShadows = true,
        };

        entity.RootComponent = component;
        component.LocalPosition = position;
        component.LocalOrientation = Quaternion.Identity;
        component.LocalScale = new Vector3(SkinnedScale * scaleFactor);
        component.PlayAnimation(0);
        world.AddEntity(entity);
    }

    private static void AddPrimitive(
        World world,
        GraphicsDevice graphicsDevice,
        string name,
        GeometricPrimitive primitive,
        Vector3 position,
        Vector3 scale,
        MaterialBase material,
        bool castShadows = true)
    {
        var entity = new Entity { Name = name };
        var mesh = new StaticModelComponent { CastShadows = castShadows };
        entity.RootComponent = mesh;
        mesh.StaticModel = StaticModel.CreateFromPrimitive(primitive);
        mesh.StaticModel.Meshes[0].Initialize(graphicsDevice);
        mesh.StaticModel.Meshes[0].Material = material;
        mesh.LocalPosition = position;
        mesh.LocalScale = scale;
        world.AddEntity(entity);
    }
}
