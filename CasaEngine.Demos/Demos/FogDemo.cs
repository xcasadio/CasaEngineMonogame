using System;
using System.Collections.Generic;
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
/// The distance fog of the world environment (ADR-0288): a ground and seven columns of objects that recede in depth, one column per
/// kind of surface (a lit diffuse sphere, an opaque PBR sphere, an alpha-tested PBR sphere whose base colour texture has an alpha below 1, a
/// transparent PBR sphere, an unlit sphere and two skinned characters, one drawn by the PBR skinning technique). The fog is a block of the world
/// environment, <c>world.EnvironmentSettings.Fog</c>; the M key goes through its four modes.
/// <para>
/// Harness variables (optional): <c>CASAENGINE_FOG_DEMO_MODE</c> (<c>off</c>, <c>linear</c>, <c>exponential</c>,
/// <c>exponentialsquared</c>) picks the mode the demo starts in; <c>CASAENGINE_FOG_DEMO_HEIGHT=1</c> turns the height attenuation on.
/// </para>
/// </summary>
public sealed class FogDemo : Demo
{
    private const string ModeVariable = "CASAENGINE_FOG_DEMO_MODE";
    private const string HeightVariable = "CASAENGINE_FOG_DEMO_HEIGHT";
    private const string ModeAction = "Fog.Mode";

    private const int Columns = 7;
    private const int Rows = 4;
    private const float ColumnSpacing = 3.2f;
    private const float RowSpacing = 14.0f;
    private const float SphereRadius = 1.4f;
    private const float SkinnedScale = 0.045f;

    private static readonly Color FogDisplayColor = new(158, 173, 194);
    private static readonly Vector3 CameraPosition = new(0.0f, 5.0f, 22.0f);
    private static readonly Vector3 CameraTarget = new(0.0f, 2.0f, -30.0f);

    private CasaEngineGame? _game;
    private FogMode _mode = FogMode.Linear;
    private bool _heightFalloff;

    public override string Title => "Fog";

    public override string Description =>
        "A distance fog set on the world environment. The same fog reaches a lit diffuse surface, an opaque and a " +
        "transparent PBR surface, an unlit surface and a skinned character, near to far.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("go through the fog modes: off, linear, exponential, exponential squared", ModeAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Each column keeps one kind of surface; the far rows fade into the fog colour in every column.",
        "The two blue spheres of the PBR columns, one with an opaque base colour and one whose alpha-tested base colour texture has an alpha below 1, receive the same fog.",
    };

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _mode = ParseMode(Environment.GetEnvironmentVariable(ModeVariable));
        _heightFalloff = Environment.GetEnvironmentVariable(HeightVariable) == "1";

        var world = game.GameManager.CurrentWorld;
        GraphicsDevice graphicsDevice = game.GraphicsDevice;

        AddGround(world, graphicsDevice);
        AddColumns(game, world, graphicsDevice);
        ApplyFog(world.EnvironmentSettings);
    }

    public override void ConfigureSceneLighting(World world)
    {
        var settings = world.EnvironmentSettings;
        settings.Type = EnvironmentType.None;
        settings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        settings.BackgroundColor = FogDisplayColor;
        settings.AmbientColor = new Vector3(0.45f);
        settings.MarkDirty();

        DemoSceneLightRig.AddDirectionalLight(
            world,
            "FogSun",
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

        if (DemoInput.WasPressed(_game, ModeAction))
        {
            _mode = _mode == FogMode.ExponentialSquared ? FogMode.Off : _mode + 1;
            ApplyFog(_game.GameManager.CurrentWorld.EnvironmentSettings);
        }
    }

    // The fog belongs to the world, not to the demo: put the environment back to the engine defaults.
    public override void Clean()
    {
        if (_game?.GameManager.CurrentWorld is { } world)
        {
            world.EnvironmentSettings.ResetToDefaults();
            world.EnvironmentSettings.MarkDirty();
        }

        _game = null;
    }

    private void ApplyFog(WorldEnvironmentSettings settings)
    {
        FogSettings fog = settings.Fog;
        fog.Mode = _mode;
        fog.Color = new Vector3(FogDisplayColor.R, FogDisplayColor.G, FogDisplayColor.B) / 255.0f;
        fog.Start = 6.0f;
        fog.End = 55.0f;
        fog.Density = 0.035f;
        fog.HeightFalloffEnabled = _heightFalloff;
        fog.Height = 0.0f;
        fog.HeightFalloff = 0.35f;
        fog.MaxOpacity = 1.0f;

        // MarkDirty raises the version of the settings, which is how the renderer's cached resolved environment knows to rebuild.
        settings.MarkDirty();
    }

    private static FogMode ParseMode(string? value)
    {
        return value?.ToLowerInvariant() switch
        {
            "off" => FogMode.Off,
            "exponential" => FogMode.Exponential,
            "exponentialsquared" => FogMode.ExponentialSquared,
            _ => FogMode.Linear,
        };
    }

    private static float ColumnX(int column) => (column - (Columns - 1) * 0.5f) * ColumnSpacing;

    private static float RowZ(int row) => -row * RowSpacing;

    private static void AddGround(World world, GraphicsDevice graphicsDevice)
    {
        AddPrimitive(
            world,
            graphicsDevice,
            "Fog ground",
            new BoxPrimitive(60.0f, 0.4f, 120.0f),
            new Vector3(0.0f, -0.2f, -40.0f),
            new LitPbrMaterial { Name = "FogGround", BaseColor = new Color(120, 118, 108), Metallic = 0.0f, Roughness = 0.9f });
    }

    private static void AddColumns(CasaEngineGame game, World world, GraphicsDevice graphicsDevice)
    {
        var lit = new LitDiffuseMaterial
        {
            Name = "FogLit",
            DiffuseColor = new Color(214, 160, 60),
            AmbientColor = new Vector3(0.3f),
            SpecularColor = new Vector3(0.4f),
            SpecularPower = 32.0f,
        };
        var pbr = new LitPbrMaterial { Name = "FogPbr", BaseColor = new Color(50, 120, 220, 255), Metallic = 0.0f, Roughness = 0.4f };
        // An alpha-test material (drawn by the opaque LitPbr_AlphaTest technique, no blending) whose base colour texture has an alpha
        // of 0.5, above the cutoff: the technique ignores that alpha, so the pixel, fog included, must be the one of the previous column.
        var halfAlphaTexture = new Texture2D(graphicsDevice, 1, 1);
        halfAlphaTexture.SetData(new[] { new Color(50, 120, 220, 128) });
        var pbrAlpha = new LitPbrMaterial
        {
            Name = "FogPbrAlpha",
            BaseColor = Color.White,
            BaseColorTexture = halfAlphaTexture,
            Metallic = 0.0f,
            Roughness = 0.4f,
            Queue = RenderQueue.AlphaTest,
            AlphaCutoff = 0.25f,
            BlendState = BlendState.Opaque,
        };
        var unlit = new UnlitTextureMaterial { Name = "FogUnlit", Tint = new Color(230, 90, 80) };
        var glass = new LitPbrMaterial
        {
            Name = "FogGlass",
            BaseColor = new Color(120, 230, 160, 110),
            Metallic = 0.0f,
            Roughness = 0.2f,
            Queue = RenderQueue.Transparent,
            BlendState = BlendState.AlphaBlend,
            DepthStencilState = DepthStencilState.DepthRead,
        };

        var skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>("SkinnedMesh\\kid_idle.model");
        skinnedMesh.Initialize(game.AssetContentManager);

        for (int row = 0; row < Rows; row++)
        {
            float z = RowZ(row);
            AddSphere(world, graphicsDevice, "Fog lit " + row, new Vector3(ColumnX(0), SphereRadius, z), lit);
            AddSphere(world, graphicsDevice, "Fog pbr " + row, new Vector3(ColumnX(1), SphereRadius, z), pbr);
            AddSphere(world, graphicsDevice, "Fog pbr alpha " + row, new Vector3(ColumnX(2), SphereRadius, z), pbrAlpha);
            AddSphere(world, graphicsDevice, "Fog glass " + row, new Vector3(ColumnX(3), SphereRadius, z), glass);
            AddSphere(world, graphicsDevice, "Fog unlit " + row, new Vector3(ColumnX(4), SphereRadius, z), unlit);
            AddSkinned(world, skinnedMesh, "Fog skinned " + row, new Vector3(ColumnX(5), 0.0f, z), pbrMaterial: null);
            AddSkinned(
                world,
                skinnedMesh,
                "Fog skinned pbr " + row,
                new Vector3(ColumnX(6), 0.0f, z),
                new LitPbrMaterial { Name = "FogSkinnedPbr", BaseColor = Color.White, Metallic = 0.0f, Roughness = 0.5f });
        }
    }

    private static void AddSphere(World world, GraphicsDevice graphicsDevice, string name, Vector3 position, MaterialBase material)
    {
        AddPrimitive(world, graphicsDevice, name, new SpherePrimitive(SphereRadius * 2.0f, 32), position, material);
    }

    private static void AddSkinned(World world, SkinnedMesh skinnedMesh, string name, Vector3 position, LitPbrMaterial? pbrMaterial)
    {
        var entity = new Entity { Name = name };
        var component = new SkinnedMeshComponent
        {
            SkinnedMesh = skinnedMesh,
            SkinningModeSelection = SkinningModeSelection.LinearBlend,
            CastShadows = false,
            ReceiveShadows = false,
            PbrMaterial = pbrMaterial,
        };

        entity.RootComponent = component;
        component.LocalPosition = position;
        component.LocalOrientation = Quaternion.Identity;
        component.LocalScale = new Vector3(SkinnedScale);
        component.PlayAnimation(0);
        world.AddEntity(entity);
    }

    private static void AddPrimitive(
        World world,
        GraphicsDevice graphicsDevice,
        string name,
        GeometricPrimitive primitive,
        Vector3 position,
        MaterialBase material)
    {
        var entity = new Entity { Name = name };
        var mesh = new StaticModelComponent { CastShadows = false };
        entity.RootComponent = mesh;
        mesh.StaticModel = StaticModel.CreateFromPrimitive(primitive);
        mesh.StaticModel.Meshes[0].Initialize(graphicsDevice);
        mesh.StaticModel.Meshes[0].Material = material;
        mesh.LocalPosition = position;
        world.AddEntity(entity);
    }
}
