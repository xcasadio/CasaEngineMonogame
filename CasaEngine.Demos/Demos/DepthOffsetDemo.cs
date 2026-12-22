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
/// The depth bias of materials (ADR-0329). A road and a crossing are laid exactly in the plane of the ground, with another
/// triangulation, so that without bias the two surfaces fight in the depth test and the road flickers through the ground. With
/// the bias of their materials (a small negative constant term and a negative slope term) they win the test everywhere. The
/// SSAO is on: it reads the scene depth pre-pass, which carries the same bias. A box stands on the road so that its shadow and
/// its occlusion fall across both surfaces.
/// <para>
/// Harness variable (optional): <c>CASAENGINE_DEPTH_OFFSET_DEMO_BIAS_OFF=1</c> starts the demo without bias, to capture the
/// flickering road.
/// </para>
/// </summary>
public sealed class DepthOffsetDemo : Demo
{
    private const string BiasAction = "DepthOffset.Bias";
    private const string BiasOffVariable = "CASAENGINE_DEPTH_OFFSET_DEMO_BIAS_OFF";

    // The size of one unit of the constant term depends on the backend and the depth format (ADR-0329, D28): the value is small
    // on every backend measured, and the slope term covers the road seen at a grazing angle.
    private const float RoadDepthBias = -2e-5f;
    private const float RoadSlopeScaleDepthBias = -1.0f;

    private static readonly Vector3 CameraPosition = new(0.0f, 4.0f, 18.0f);
    private static readonly Vector3 CameraTarget = new(0.0f, 0.0f, -6.0f);

    private CasaEngineGame? _game;
    private bool _biasOn = true;
    private string _biasKey = string.Empty;
    private readonly List<MaterialBase> _roadMaterials = new();
    private readonly List<Texture2D> _textures = new();
    private readonly StringBuilder _hudBuilder = new();

    public override string Title => "Depth offset";

    public override string Description =>
        "A road and a crossing laid in the plane of the ground: without depth bias they flicker through it, with the bias of their " +
        "materials they win the depth test everywhere. The SSAO reads the biased pre-pass.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("turn the depth bias of the road materials on or off", BiasAction),
    };

    public override string DocumentationPath => "docs/engine/material-depth-bias.md";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "With the bias, the road and the crossing are drawn whole over the ground, near and far.",
        "Without it, stripes of ground show through the road, worst in the distance where the depth is coarse.",
        "The box on the road casts its shadow and its ambient occlusion across both surfaces: the shadow pass has no material bias.",
    };

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _biasKey = DemoBindingText.KeyLabel(DemoInput.Describe(game, BiasAction).Key);
        _biasOn = Environment.GetEnvironmentVariable(BiasOffVariable) != "1";

        var world = game.GameManager.CurrentWorld;
        GraphicsDevice device = game.GraphicsDevice;

        var ground = new LitDiffuseMaterial
        {
            Name = "DepthOffsetGround",
            BasColor = Track(CreateChecker(device, 64, new Color(150, 160, 140), new Color(120, 130, 110))),
            AmbientColor = new Vector3(0.4f),
            SamplerState = SamplerState.LinearWrap,
            UvScale = new Vector2(10.0f, 10.0f),
        };
        AddModel(world, device, "Depth offset ground", new PlanePrimitive(60.0f, 60.0f), Vector3.Zero, Vector3.One, ground, castShadows: false);

        var road = new LitDiffuseMaterial
        {
            Name = "DepthOffsetRoad",
            BasColor = Track(CreateRoad(device, 32, 64)),
            AmbientColor = new Vector3(0.4f),
            SamplerState = SamplerState.LinearWrap,
            UvScale = new Vector2(1.0f, 12.0f),
        };
        var crossing = new LitDiffuseMaterial
        {
            Name = "DepthOffsetCrossing",
            BasColor = Track(CreateChecker(device, 16, new Color(230, 230, 230), new Color(40, 40, 40))),
            AmbientColor = new Vector3(0.4f),
            SamplerState = SamplerState.PointWrap,
            UvScale = new Vector2(6.0f, 1.0f),
        };
        _roadMaterials.Add(road);
        _roadMaterials.Add(crossing);
        ApplyBias();

        // Same plane as the ground (y = 0), other sizes: the triangles differ, so the interpolated depths differ slightly.
        AddModel(world, device, "Depth offset road", new PlanePrimitive(5.0f, 60.0f), Vector3.Zero, Vector3.One, road, castShadows: false);
        AddModel(world, device, "Depth offset crossing", new PlanePrimitive(20.0f, 3.0f), new Vector3(0.0f, 0.0f, -4.0f), Vector3.One, crossing, castShadows: false);

        var box = new LitDiffuseMaterial { Name = "DepthOffsetBox", DiffuseColor = new Color(200, 110, 60), AmbientColor = new Vector3(0.4f) };
        AddModel(world, device, "Depth offset box", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(0.5f, 0.75f, 2.0f), new Vector3(1.5f), box);
    }

    public override void ConfigureSceneLighting(World world)
    {
        var settings = world.EnvironmentSettings;
        settings.Type = EnvironmentType.None;
        settings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        settings.BackgroundColor = new Color(140, 170, 205);
        settings.AmbientColor = new Vector3(0.45f);
        settings.ColorPipeline.SsaoEnabled = true;
        settings.Shadows.Enabled = true;
        settings.Shadows.Resolution = 2048;
        settings.Shadows.DepthBias = 0.001f;
        settings.Shadows.NormalBias = 0.002f;
        settings.Shadows.MaxDistance = 40.0f;
        settings.MarkDirty();

        DemoSceneLightRig.AddDirectionalLight(
            world,
            "DepthOffsetSun",
            Vector3.Normalize(new Vector3(0.4f, -0.8f, -0.45f)),
            Color.White,
            Color.White,
            1.1f,
            castShadows: true);
    }

    public override void InitializeCamera(CameraComponent camera)
        => DemoCameraFraming.Frame(camera, CameraPosition, CameraTarget);

    public override void Update(GameTime gameTime)
    {
        if (_game != null && DemoInput.WasPressed(_game, BiasAction))
        {
            _biasOn = !_biasOn;
            ApplyBias();
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null)
        {
            return;
        }

        CultureInfo culture = CultureInfo.InvariantCulture;
        _hudBuilder.Clear();
        _hudBuilder.AppendLine("=== Depth offset ===");
        _hudBuilder.AppendLine($"[{_biasKey}] Depth bias of the road: {(_biasOn ? "On" : "Off")}");
        _hudBuilder.AppendLine(_biasOn
            ? $"depth_bias {RoadDepthBias.ToString("G3", culture)}   slope_scale_depth_bias {RoadSlopeScaleDepthBias.ToString("G3", culture)}"
            : "depth_bias 0   slope_scale_depth_bias 0");

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudBuilder.ToString(), new Vector2(10f, 10f), Color.Black);
        spriteBatch.End();
    }

    public override void Clean()
    {
        if (_game?.GameManager.CurrentWorld is { } world)
        {
            world.EnvironmentSettings.ResetToDefaults();
            world.EnvironmentSettings.MarkDirty();
        }

        foreach (var texture in _textures)
        {
            texture.Dispose();
        }

        _textures.Clear();
        _roadMaterials.Clear();
        _game = null;
    }

    private void ApplyBias()
    {
        for (int i = 0; i < _roadMaterials.Count; i++)
        {
            _roadMaterials[i].DepthBias = _biasOn ? RoadDepthBias : 0.0f;
            _roadMaterials[i].SlopeScaleDepthBias = _biasOn ? RoadSlopeScaleDepthBias : 0.0f;
        }
    }

    private Texture2D Track(Texture2D texture)
    {
        _textures.Add(texture);
        return texture;
    }

    private static Texture2D CreateChecker(GraphicsDevice device, int size, Color a, Color b)
    {
        var pixels = new Color[size * size];
        int half = size / 2;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                pixels[y * size + x] = ((x < half) ^ (y < half)) ? a : b;
            }
        }

        var texture = new Texture2D(device, size, size);
        texture.SetData(pixels);
        return texture;
    }

    // Dark asphalt, white side lines, a dashed yellow centre line.
    private static Texture2D CreateRoad(GraphicsDevice device, int width, int height)
    {
        var asphalt = new Color(55, 55, 60);
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Color color = asphalt;
                if (x < 2 || x >= width - 2)
                {
                    color = Color.White;
                }
                else if ((x == width / 2 || x == width / 2 - 1) && y < height / 2)
                {
                    color = new Color(240, 200, 40);
                }

                pixels[y * width + x] = color;
            }
        }

        var texture = new Texture2D(device, width, height);
        texture.SetData(pixels);
        return texture;
    }

    private static void AddModel(
        World world,
        GraphicsDevice device,
        string name,
        GeometricPrimitive primitive,
        Vector3 position,
        Vector3 scale,
        MaterialBase material,
        bool castShadows = true)
    {
        var entity = new Entity { Name = name };
        var component = new StaticModelComponent { CastShadows = castShadows };
        entity.RootComponent = component;
        component.StaticModel = StaticModel.CreateFromPrimitive(primitive);
        var mesh = component.StaticModel.Meshes[0];
        mesh.Initialize(device);
        mesh.Material = material;
        component.LocalPosition = position;
        component.LocalScale = scale;
        world.AddEntity(entity);
    }
}
