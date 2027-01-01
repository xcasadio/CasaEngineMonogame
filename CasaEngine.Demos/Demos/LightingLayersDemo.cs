using System;
using System.Collections.Generic;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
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
/// Lighting layers and the ambient of a model (ADR-0608). Three identical characters stand on one floor, each on a lighting layer of its
/// own with its own lights and its own ambient. The sun is on the default layer with the floor: it lights no character, and all three
/// cast its shadow on the floor.
/// </summary>
/// <remarks>
/// Everything is set by three properties of the components: <see cref="LightComponent.LightingLayers"/>,
/// <see cref="PrimitiveComponent.LightingLayers"/> and <see cref="PrimitiveComponent.AmbientOverride"/>. <c>CASAENGINE_LIGHTING_LAYERS_STILL=1</c>
/// holds the lamp and the bind pose, for a capture (<c>CASAENGINE_START_DEMO="Lighting layers"</c>, <c>CASAENGINE_CAPTURE_SCREENSHOT_PATH</c>).
/// </remarks>
public class LightingLayersDemo : Demo
{
    private const string ModelFileName = "SkinnedMesh\\flipbook_character.model";
    private const string StillVariable = "CASAENGINE_LIGHTING_LAYERS_STILL";
    private const string AnimationName = "Sway";
    private const float CharacterScale = 1.5f;
    private const float CharacterSpacing = 3.2f;
    private const float SecondsPerTurn = 6.0f;

    private CasaEngineGame _game;
    private LightComponent _lamp;
    private float _angle;
    private bool _isStill;

    public override string Title => "Lighting layers";

    public override string Description =>
        "Three identical characters on one floor, each lit by its own lights and its own ambient. The sun only reaches the floor, " +
        "where the characters still cast their shadow.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Left, layer 2: a warm light from the left and a warm ambient.",
        "Middle, layer 3: a green lamp turns around the character, close to its neighbours and to the floor, and lights neither; its ambient is black.",
        "Right, layer 4: a cold light from the right and a blue ambient.",
        "The sun and the floor stay on the default layer: no character receives the sun, and their shadows are still on the floor.",
    };

    public override string DocumentationPath => "docs/engine/light-component.md";

    public override void ConfigureSceneLighting(World world)
    {
        var environmentSettings = world.EnvironmentSettings;
        environmentSettings.Type = EnvironmentType.None;
        environmentSettings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        environmentSettings.BackgroundColor = new Color(30, 36, 44);
        environmentSettings.BackgroundCubemap = null;
        environmentSettings.SpecularEnvironmentCubemap = null;
        environmentSettings.AmbientColor = new Vector3(0.3f);
        environmentSettings.AmbientIntensity = 1.0f;
        environmentSettings.SpecularIntensity = 0.0f;
        environmentSettings.Shadows.Enabled = true;
        environmentSettings.Shadows.Resolution = 2048;
        environmentSettings.Shadows.DepthBias = 0.001f;
        environmentSettings.Shadows.NormalBias = 0.002f;
        environmentSettings.Shadows.MaxDistance = 48.0f;
        environmentSettings.MarkDirty();

        AddLight(world, "Sun", LightType.Directional, LightingLayers.Default, new Color(1.0f, 0.97f, 0.9f), 0.7f, yawDegrees: 25f, castShadows: true);
        AddLight(world, "WarmLight", LightType.Directional, LightingLayers.Layer2, new Color(255, 170, 90), 1.0f, yawDegrees: -60f);
        AddLight(world, "ColdLight", LightType.Directional, LightingLayers.Layer4, new Color(120, 170, 255), 1.0f, yawDegrees: 60f);
        _lamp = AddLight(world, "TurningLamp", LightType.Point, LightingLayers.Layer3, new Color(90, 255, 120), 2.0f, yawDegrees: 0f);
        _lamp.Range = 6.0f;
        PlaceLamp();
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 4.2f, 12.5f), new Vector3(0f, 1.6f, 0f));
    }

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        World world = game.GameManager.CurrentWorld;
        _isStill = Environment.GetEnvironmentVariable(StillVariable) == "1";
        _angle = MathHelper.ToRadians(35.0f);

        AddCharacter(world, "WarmCharacter", -CharacterSpacing, LightingLayers.Layer2, new Color(70, 40, 20));
        AddCharacter(world, "LampCharacter", 0f, LightingLayers.Layer3, Color.Black);
        AddCharacter(world, "ColdCharacter", CharacterSpacing, LightingLayers.Layer4, new Color(20, 40, 90));
        AddFloor(world);
    }

    public override void Update(GameTime gameTime)
    {
        if (_isStill)
        {
            return;
        }

        _angle = MathHelper.WrapAngle(_angle + MathHelper.TwoPi * (float)gameTime.ElapsedGameTime.TotalSeconds / SecondsPerTurn);
        PlaceLamp();
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null)
        {
            return;
        }

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, "One character per lighting layer. Left: warm light.  Middle: turning lamp, no ambient.  Right: cold light.  The sun reaches the floor only.",
            new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The environment belongs to the world: reset it to the engine defaults so the next demo does not inherit this one's.
        if (_game?.GameManager.CurrentWorld is { } world)
        {
            world.EnvironmentSettings.ResetToDefaults();
            world.EnvironmentSettings.MarkDirty();
        }

        _lamp = null;
        _game = null;
    }

    private static LightComponent AddLight(World world, string name, LightType type, LightingLayers layers, Color color, float intensity,
        float yawDegrees, bool castShadows = false)
    {
        var light = new LightComponent
        {
            Type = type,
            LightingLayers = layers,
            Color = color,
            SpecularColor = Color.Black,
            Intensity = intensity,
            CastShadows = castShadows,
            LocalOrientation = Quaternion.CreateFromYawPitchRoll(MathHelper.ToRadians(yawDegrees), -MathHelper.ToRadians(40f), 0f),
        };
        world.AddEntity(new Entity { Name = name, RootComponent = light });
        return light;
    }

    private void AddCharacter(World world, string name, float x, LightingLayers layers, Color ambient)
    {
        var skinnedMesh = _game.AssetContentManager.LoadFromFile<SkinnedMesh>(ModelFileName);
        skinnedMesh.Initialize(_game.AssetContentManager);

        var component = new SkinnedMeshComponent
        {
            SkinnedMesh = skinnedMesh,
            LightingLayers = layers,
            AmbientOverride = ambient,
            LocalPosition = new Vector3(x, 0f, 0f),
            LocalScale = new Vector3(CharacterScale),
        };
        world.AddEntity(new Entity { Name = name, RootComponent = component });

        if (!_isStill)
        {
            component.PlayAnimation(AnimationName, loop: true);
        }
    }

    private void AddFloor(World world)
    {
        var model = StaticModel.CreateFromPrimitive(new BoxPrimitive(16f, 0.25f, 10f));
        model.Meshes[0].Initialize(_game.GraphicsDevice);
        model.Meshes[0].Material = new LitDiffuseMaterial { Name = "Floor", DiffuseColor = new Color(150, 154, 160) };

        var component = new StaticModelComponent
        {
            StaticModel = model,
            CastShadows = false,
            LocalPosition = new Vector3(0f, -0.125f, 0f),
        };
        world.AddEntity(new Entity { Name = "Floor", RootComponent = component });
    }

    private void PlaceLamp()
    {
        _lamp.LocalPosition = new Vector3(MathF.Sin(_angle) * 1.8f, 1.8f, MathF.Cos(_angle) * 1.8f);
    }
}
