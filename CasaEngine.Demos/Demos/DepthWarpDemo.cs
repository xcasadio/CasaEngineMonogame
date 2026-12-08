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
/// The render-only depth warp of the world environment (ADR-0289): a long field of pillars of every height that recede in depth,
/// drawn with the three kinds of static surface (lit diffuse, PBR and unlit) and two skinned characters. The warp is a block of the
/// world environment, <c>world.EnvironmentSettings.DepthWarp</c>: the height of everything above the pivot height shrinks with the
/// view depth, down to nothing at 1/strength, so the field flattens toward the horizon. Nothing but the drawing changes: the
/// geometry the physics and the collisions see is the real one. One key turns the warp on and off.
/// <para>
/// Harness variable (optional): <c>CASAENGINE_DEPTH_WARP_DEMO_ENABLED=0</c> starts the demo with the warp off.
/// </para>
/// </summary>
public sealed class DepthWarpDemo : Demo
{
    private const string EnabledVariable = "CASAENGINE_DEPTH_WARP_DEMO_ENABLED";
    private const string ToggleAction = "DepthWarp.Toggle";

    private const int Rows = 12;
    private const int Columns = 7;
    private const float ColumnSpacing = 6.0f;
    private const float RowSpacing = 14.0f;
    private const float FirstRowZ = -10.0f;
    private const float PillarWidth = 2.4f;
    private const float SkinnedScale = 0.045f;

    private static readonly Vector3 CameraPosition = new(0.0f, 7.0f, 24.0f);
    private static readonly Vector3 CameraTarget = new(0.0f, 1.0f, -80.0f);

    private CasaEngineGame? _game;
    private bool _enabled = true;
    private string _toggleKey = string.Empty;
    private readonly StringBuilder _hudBuilder = new();

    public override string Title => "Depth warp";

    public override string Description =>
        "A render-only warp of the world environment that flattens the heights above a pivot altitude with the view depth. " +
        "Lit, PBR and unlit pillars and skinned characters flatten toward the horizon; only the drawing changes.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("turn the depth warp on or off", ToggleAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "With the warp on, the pillars shrink with their distance and the far rows are nearly flat; with it off they are the real pillars.",
        "The three static surfaces and the skinned characters are flattened by the same law.",
    };

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _toggleKey = DemoBindingText.KeyLabel(DemoInput.Describe(game, ToggleAction).Key);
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
        settings.MarkDirty();

        DemoSceneLightRig.AddDirectionalLight(
            world,
            "DepthWarpSun",
            Vector3.Normalize(new Vector3(0.4f, -0.8f, -0.45f)),
            Color.White,
            Color.White,
            1.2f);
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

        if (DemoInput.WasPressed(_game, ToggleAction))
        {
            _enabled = !_enabled;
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
        _hudBuilder.AppendLine($"Pivot height: {warp.PivotHeight.ToString("F1", culture)}");
        _hudBuilder.AppendLine($"Strength: {warp.Strength.ToString("F3", culture)} (flat at depth {(1.0f / MathF.Max(warp.Strength, 1e-6f)).ToString("F0", culture)})");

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
            world.EnvironmentSettings.ResetToDefaults();
            world.EnvironmentSettings.MarkDirty();
        }

        _game = null;
    }

    private void ApplyWarp(WorldEnvironmentSettings settings)
    {
        DepthWarpSettings warp = settings.DepthWarp;
        warp.Enabled = _enabled;
        warp.PivotHeight = 0.0f;
        warp.Strength = 0.01f;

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
            new LitPbrMaterial { Name = "DepthWarpGround", BaseColor = new Color(110, 140, 95), Metallic = 0.0f, Roughness = 0.9f });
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
            CastShadows = false,
            ReceiveShadows = false,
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
        MaterialBase material)
    {
        var entity = new Entity { Name = name };
        var mesh = new StaticModelComponent { CastShadows = false };
        entity.RootComponent = mesh;
        mesh.StaticModel = StaticModel.CreateFromPrimitive(primitive);
        mesh.StaticModel.Meshes[0].Initialize(graphicsDevice);
        mesh.StaticModel.Meshes[0].Material = material;
        mesh.LocalPosition = position;
        mesh.LocalScale = scale;
        world.AddEntity(entity);
    }
}
