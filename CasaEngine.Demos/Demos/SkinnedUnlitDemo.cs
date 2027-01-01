using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Lit and unlit skinned materials, side by side (ADR-0607). The two characters are the same glTF file, except for one thing: the
/// material of the right one carries the standard glTF mark <c>KHR_materials_unlit</c>. The engine reads the mark when it loads the file and draws
/// that character with its own colours, without any light; the demo has no code for it.
/// <para/>
/// One directional light that casts shadows turns around the scene, and a pillar stands in front of the characters. The left character
/// brightens, darkens and takes the shadow of the pillar; the right one never changes. Both cast their own shadow on the ground.
/// </summary>
/// <remarks>
/// <c>CASAENGINE_SKINNED_UNLIT_ANGLE=&lt;degrees&gt;</c> stops the light at that angle and holds both characters in their bind pose, for
/// a capture (<c>CASAENGINE_START_DEMO="Lit and unlit characters"</c>, <c>CASAENGINE_CAPTURE_SCREENSHOT_PATH</c>). At 0 the light comes
/// from the front.
/// </remarks>
public class SkinnedUnlitDemo : Demo
{
    private const string LitModelFileName = "SkinnedMesh\\flipbook_character.model";
    private const string UnlitModelFileName = "SkinnedMesh\\flipbook_character_unlit.model";
    private const string AngleVariable = "CASAENGINE_SKINNED_UNLIT_ANGLE";
    private const string AnimationName = "Sway";
    private const float CharacterScale = 1.5f;
    private const float CharacterOffset = 1.9f;
    private const float SecondsPerTurn = 12.0f;

    // How far the light points down: a shadow is a little longer than what casts it.
    private const float LightSlopeDegrees = 38.0f;

    private CasaEngineGame _game;
    private LightComponent _light;
    private float _angle;
    private bool _isFrozen;

    public override string Title => "Lit and unlit characters";

    public override string Description =>
        "The same animated character twice, under a light that turns. The material of the right one is marked unlit in its glTF file: " +
        "it keeps its own colours whatever the light does, and still casts a shadow.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Left, a lit material: the character brightens and darkens as the light turns, and the shadow of the pillar passes over it.",
        "Right, a material marked KHR_materials_unlit: its colours never change, neither with the light nor in the shadow of the pillar.",
        "Both characters cast a shadow on the ground: the unlit mark only concerns the light the material receives.",
        "The two glTF files differ by the mark only. Nothing is set by the code of the demo.",
    };

    public override string DocumentationPath => "docs/engine/skinned-mesh-animation.md";

    public override void ConfigureSceneLighting(World world)
    {
        var environmentSettings = world.EnvironmentSettings;
        environmentSettings.Type = EnvironmentType.None;
        environmentSettings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        environmentSettings.BackgroundColor = new Color(30, 36, 44);
        environmentSettings.BackgroundCubemap = null;
        environmentSettings.SpecularEnvironmentCubemap = null;
        environmentSettings.AmbientColor = new Vector3(0.2f, 0.21f, 0.24f);
        environmentSettings.AmbientIntensity = 1.0f;
        environmentSettings.SpecularIntensity = 0.0f;
        environmentSettings.Shadows.Enabled = true;
        environmentSettings.Shadows.Resolution = 2048;
        environmentSettings.Shadows.DepthBias = 0.001f;
        environmentSettings.Shadows.NormalBias = 0.002f;
        environmentSettings.Shadows.MaxDistance = 48.0f;
        environmentSettings.MarkDirty();

        _light = new LightComponent
        {
            Type = LightType.Directional,
            Color = new Color(1.0f, 0.97f, 0.9f),
            SpecularColor = Color.Black,
            Intensity = 1.0f,
            CastShadows = true,
        };
        world.AddEntity(new Entity { Name = "TurningLight", RootComponent = _light });
        PlaceLight();
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 4.2f, 11.5f), new Vector3(0f, 1.7f, 0f));
    }

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        World world = game.GameManager.CurrentWorld;

        _isFrozen = float.TryParse(Environment.GetEnvironmentVariable(AngleVariable), NumberStyles.Float, CultureInfo.InvariantCulture, out float degrees);
        _angle = _isFrozen ? MathHelper.ToRadians(degrees) : 0.0f;

        AddCharacter(world, "LitCharacter", LitModelFileName, -CharacterOffset);
        AddCharacter(world, "UnlitCharacter", UnlitModelFileName, CharacterOffset);

        // The ground only receives; the pillar stands between the camera and the characters, its shadow passes over both.
        AddBox(world, "Ground", new Vector3(14f, 0.25f, 10f), new Vector3(0f, -0.125f, 0f), new Color(128, 132, 138), castShadows: false);
        AddBox(world, "Pillar", new Vector3(0.5f, 5.5f, 0.5f), new Vector3(0f, 2.75f, 2.6f), new Color(172, 118, 92), castShadows: true);
    }

    public override void Update(GameTime gameTime)
    {
        if (_isFrozen)
        {
            return;
        }

        _angle = MathHelper.WrapAngle(_angle + MathHelper.TwoPi * (float)gameTime.ElapsedGameTime.TotalSeconds / SecondsPerTurn);
        PlaceLight();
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
        font.DrawText(spriteBatch, "Left: lit material.  Right: the same character, its material marked unlit.", new Vector2(10f, 10f), Color.White);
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

        _light = null;
        _game = null;
    }

    private void AddCharacter(World world, string name, string modelFileName, float x)
    {
        var skinnedMesh = _game.AssetContentManager.LoadFromFile<SkinnedMesh>(modelFileName);
        skinnedMesh.Initialize(_game.AssetContentManager);

        var component = new SkinnedMeshComponent
        {
            SkinnedMesh = skinnedMesh,
            LocalPosition = new Vector3(x, 0f, 0f),
            LocalScale = new Vector3(CharacterScale),
        };
        world.AddEntity(new Entity { Name = name, RootComponent = component });

        if (!_isFrozen)
        {
            component.PlayAnimation(AnimationName, loop: true);
        }
    }

    private void AddBox(World world, string name, Vector3 size, Vector3 position, Color color, bool castShadows)
    {
        var model = StaticModel.CreateFromPrimitive(new BoxPrimitive(size.X, size.Y, size.Z));
        model.Meshes[0].Initialize(_game.GraphicsDevice);
        model.Meshes[0].Material = new LitDiffuseMaterial { Name = name, DiffuseColor = color };

        var component = new StaticModelComponent
        {
            StaticModel = model,
            CastShadows = castShadows,
            LocalPosition = position,
        };
        world.AddEntity(new Entity { Name = name, RootComponent = component });
    }

    private void PlaceLight()
    {
        _light.LocalOrientation = Quaternion.CreateFromYawPitchRoll(_angle, -MathHelper.ToRadians(LightSlopeDegrees), 0f);
    }
}
