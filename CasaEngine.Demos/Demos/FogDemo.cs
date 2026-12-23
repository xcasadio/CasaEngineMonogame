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
/// The distance fog of the world environment (ADR-0321): a ground and eight columns of objects that recede in depth, one column per
/// kind of surface (a lit diffuse sphere, an opaque PBR sphere, an alpha-tested PBR sphere whose base colour texture has an alpha below 1, a
/// transparent PBR sphere, an unlit sphere, two skinned characters, one drawn by the PBR skinning technique, and an unlit sphere whose material
/// ignores the fog). The fog is a block of the world
/// environment, <c>world.EnvironmentSettings.Fog</c>. Every field of that block is tuned live: one key goes through the modes, one toggles the
/// height attenuation, one picks the field to change and two raise or lower it; the text in the corner shows the current values.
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
    private const string HeightAction = "Fog.Height";
    private const string NextFieldAction = "Fog.NextField";
    private const string IncreaseAction = "Fog.Increase";
    private const string DecreaseAction = "Fog.Decrease";

    private const int Columns = 8;
    private const int Rows = 4;
    private const float ColumnSpacing = 3.2f;
    private const float RowSpacing = 14.0f;
    private const float SphereRadius = 1.4f;
    private const float SkinnedScale = 0.045f;

    private static readonly Color FogDisplayColor = new(158, 173, 194);

    // The fog colours the colour field goes through (display colours). The background follows the fog colour, so the far rows vanish into it.
    private static readonly Color[] ColorPresets =
    {
        FogDisplayColor,
        new(214, 190, 160),
        new(150, 190, 160),
        new(235, 235, 240),
    };

    private static readonly string[] FieldNames =
    {
        "Start", "End", "Density", "Height", "Height falloff", "Max opacity", "Colour", "Colour intensity",
    };
    private static readonly Vector3 CameraPosition = new(0.0f, 5.0f, 22.0f);
    private static readonly Vector3 CameraTarget = new(0.0f, 2.0f, -30.0f);

    private CasaEngineGame? _game;
    private FogMode _mode = FogMode.Linear;
    private bool _heightFalloff;
    private int _field;
    private int _colorPreset;
    private readonly StringBuilder _hudBuilder = new();

    // The labels of the keys the input configuration binds (ADR-0096), read once when the demo starts.
    private string _modeKey = string.Empty;
    private string _heightKey = string.Empty;
    private string _fieldKey = string.Empty;
    private string _increaseKey = string.Empty;
    private string _decreaseKey = string.Empty;

    public override string Title => "Fog";

    public override string Description =>
        "A distance fog set on the world environment. The same fog reaches a lit diffuse surface, an opaque and a " +
        "transparent PBR surface, an unlit surface and a skinned character, near to far. The material of the last column " +
        "ignores it.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("go through the fog modes: off, linear, exponential, exponential squared", ModeAction),
        DemoControl.ForActions("turn the height attenuation on or off", HeightAction),
        DemoControl.ForActions("pick the field to change: start, end, density, height, height falloff, max opacity, colour, colour intensity", NextFieldAction),
        DemoControl.ForActions("raise or lower the picked field (the colour field goes through four colours)", IncreaseAction, DecreaseAction),
    };

    public override string DocumentationPath => "docs/engine/fog.md";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Each column keeps one kind of surface; the far rows fade into the fog colour in every column but the last one.",
        "The two columns of red unlit spheres have the same material settings but one, Disable Fog: the last column keeps its colour at any distance.",
        "A colour intensity above 1 makes the fog brighten the far rows; below 1 it darkens them.",
        "The two blue spheres of the PBR columns, one with an opaque base colour and one whose alpha-tested base colour texture has an alpha below 1, receive the same fog.",
        "Every field of the fog block can be changed live; the values read in the corner of the screen.",
    };

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _modeKey = KeyOf(game, ModeAction);
        _heightKey = KeyOf(game, HeightAction);
        _fieldKey = KeyOf(game, NextFieldAction);
        _increaseKey = KeyOf(game, IncreaseAction);
        _decreaseKey = KeyOf(game, DecreaseAction);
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

        bool changed = false;
        if (DemoInput.WasPressed(_game, ModeAction))
        {
            _mode = _mode == FogMode.ExponentialSquared ? FogMode.Off : _mode + 1;
            changed = true;
        }

        if (DemoInput.WasPressed(_game, HeightAction))
        {
            _heightFalloff = !_heightFalloff;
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
            // The fields the keys do not touch are already in the settings; only the mode and the height switch come from this demo.
            FogSettings fog = _game.GameManager.CurrentWorld.EnvironmentSettings.Fog;
            fog.Mode = _mode;
            fog.HeightFalloffEnabled = _heightFalloff;
            _game.GameManager.CurrentWorld.EnvironmentSettings.MarkDirty();
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _game == null)
        {
            return;
        }

        FogSettings fog = game.GameManager.CurrentWorld.EnvironmentSettings.Fog;
        CultureInfo culture = CultureInfo.InvariantCulture;
        _hudBuilder.Clear();
        _hudBuilder.AppendLine("=== Fog ===");
        _hudBuilder.AppendLine($"[{_modeKey}] Mode: {fog.Mode}");
        _hudBuilder.AppendLine($"[{_heightKey}] Height attenuation: {(fog.HeightFalloffEnabled ? "On" : "Off")}");
        _hudBuilder.AppendLine($"[{_fieldKey}] Field: {FieldNames[_field]}   [{_decreaseKey}]/[{_increaseKey}] Change");
        for (int i = 0; i < FieldNames.Length; i++)
        {
            string value = i switch
            {
                0 => fog.Start.ToString("F1", culture),
                1 => fog.End.ToString("F1", culture),
                2 => fog.Density.ToString("F3", culture),
                3 => fog.Height.ToString("F1", culture),
                4 => fog.HeightFalloff.ToString("F2", culture),
                5 => fog.MaxOpacity.ToString("F2", culture),
                7 => fog.ColorIntensity.ToString("F2", culture),
                _ => $"({(int)MathF.Round(fog.Color.X * 255.0f)}, {(int)MathF.Round(fog.Color.Y * 255.0f)}, {(int)MathF.Round(fog.Color.Z * 255.0f)})",
            };
            _hudBuilder.AppendLine($"{(i == _field ? ">" : " ")} {FieldNames[i]}: {value}");
        }

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudBuilder.ToString(), new Vector2(10f, 10f), Color.Black);
        spriteBatch.End();
    }

    private static string KeyOf(CasaEngineGame game, string action) => DemoBindingText.KeyLabel(DemoInput.Describe(game, action).Key);

    // direction is +1 or -1. The settings normalise what they are given (non-negative values, opacity in [0, 1]).
    private void AdjustField(int direction)
    {
        WorldEnvironmentSettings settings = _game!.GameManager.CurrentWorld.EnvironmentSettings;
        FogSettings fog = settings.Fog;
        switch (_field)
        {
            case 0:
                fog.Start += direction * 2.0f;
                break;
            case 1:
                fog.End += direction * 2.0f;
                break;
            case 2:
                fog.Density += direction * 0.005f;
                break;
            case 3:
                fog.Height += direction * 0.5f;
                break;
            case 4:
                fog.HeightFalloff += direction * 0.05f;
                break;
            case 5:
                fog.MaxOpacity += direction * 0.05f;
                break;
            case 7:
                fog.ColorIntensity += direction * 0.25f;
                break;
            default:
                _colorPreset = (_colorPreset + direction + ColorPresets.Length) % ColorPresets.Length;
                Color preset = ColorPresets[_colorPreset];
                fog.Color = new Vector3(preset.R, preset.G, preset.B) / 255.0f;
                settings.BackgroundColor = preset;
                break;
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
        var unlitWithoutFog = new UnlitTextureMaterial { Name = "FogUnlitDisabled", Tint = new Color(230, 90, 80), DisableFog = true };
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
            AddSphere(world, graphicsDevice, "Fog unlit without fog " + row, new Vector3(ColumnX(7), SphereRadius, z), unlitWithoutFog);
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
