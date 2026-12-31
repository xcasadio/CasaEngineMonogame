using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Translucent meshes among sprites (ADR-0570, ADR-0571). A large opaque sprite is the scenery. In front of it stand an opaque
/// sprite, a cut-out one and a blended one. A translucent plate goes back and forth through each of them, always in front of the
/// scenery: the scenery never hides it. The plate and the blended sprite are drawn in the order of their distances.
/// <para/>
/// <c>CASAENGINE_TRANSLUCENT_ORDER_DEMO_TIME</c> (seconds) freezes the plates at that time, for a capture: 1 is the nearest
/// place, 3 the farthest one.
/// </summary>
public sealed class TranslucentDrawOrderDemo : Demo
{
    private const string TimeVariable = "CASAENGINE_TRANSLUCENT_ORDER_DEMO_TIME";
    private const string PanelSpriteFileName = @"TileSets\checkboard_panel.sprite";
    private const string CutOutSpriteFileName = @"TileSets\player_100.sprite";
    private const float PeriodSeconds = 4f;
    private const float Travel = 1f;
    private const float SceneryZ = -2.5f;

    // Pixels of the two pictures: the panel is 165 pixels wide, the character 48.
    private const float PanelPixels = 165f;
    private const float CutOutPixels = 48f;

    private static readonly float[] Columns = { -3.2f, 0f, 3.2f };

    private readonly List<StaticModelComponent> _plates = new();
    private CasaEngineGame _game;
    private double _seconds;
    private bool _frozen;

    public override string Title => "Translucent meshes among sprites";

    public override string Description =>
        "Three translucent plates go back and forth through three sprites, in front of a large opaque sprite: they are drawn after " +
        "the opaque sprites, and sorted by distance with the blended one.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The checkerboard behind everything is one opaque sprite: the plates are always seen in front of it.",
        "Left, an opaque sprite: the plate is seen over it when it is nearer, and only around it when it is farther.",
        "Middle, a cut-out sprite: when the plate is behind the character, it is seen around it, through the transparent texels.",
        "Right, a blended sprite: the nearer of the two is drawn over the other, so the colour of their overlap turns from blue to green.",
    };

    public override string DocumentationPath => "docs/engine/render-pipeline.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _seconds = 0d;
        _frozen = false;
        ReadFrozenSeconds();

        World world = game.GameManager.CurrentWorld;
        AddSprite(world, "Scenery", PanelSpriteFileName, new Vector3(0f, 0f, SceneryZ), 14f / PanelPixels, new Color(150, 150, 170));
        AddSprite(world, "Opaque sprite", PanelSpriteFileName, new Vector3(Columns[0], 0f, 0f), 1.8f / PanelPixels, new Color(255, 190, 90));

        // The hotspot of the character is near its feet.
        AddSprite(world, "Cut-out sprite", CutOutSpriteFileName, new Vector3(Columns[1], -0.8f, 0f), 3.2f / CutOutPixels, Color.White);
        StaticSpriteComponent glass = AddSprite(world, "Blended sprite", PanelSpriteFileName, new Vector3(Columns[2], 0f, 0f), 1.8f / PanelPixels,
            new Color(90, 255, 120, 130));
        if (glass != null)
        {
            glass.BlendMode = SpriteBlendMode.AlphaBlend;
        }

        foreach (float x in Columns)
        {
            _plates.Add(AddPlate(world, game.GraphicsDevice, x));
        }

        PlacePlates();
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 0f, 9f), Vector3.Zero);
    }

    public override void Update(GameTime gameTime)
    {
        if (_frozen)
        {
            return;
        }

        _seconds += gameTime.ElapsedGameTime.TotalSeconds;
        PlacePlates();
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null)
        {
            return;
        }

        var font = game.FontSystem.GetFont(16);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, "opaque (left)   cut-out (middle)   blended (right)", new Vector2(10f, 10f), Color.White);
        font.DrawText(spriteBatch, PlateZ() >= 0f ? "plates: in front of the three sprites" : "plates: behind the three sprites", new Vector2(10f, 32f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        _plates.Clear();
        _game = null;
    }

    private float PlateZ() => Travel * MathF.Sin((float)(_seconds % PeriodSeconds) / PeriodSeconds * MathHelper.TwoPi);

    private void PlacePlates()
    {
        float z = PlateZ();
        for (int i = 0; i < _plates.Count; i++)
        {
            _plates[i].LocalPosition = new Vector3(Columns[i] + 0.5f, 0.5f, z);
        }
    }

    private static StaticSpriteComponent AddSprite(World world, string name, string fileName, Vector3 position, float scale, Color color)
    {
        var assetInfo = AssetCatalog.GetByFileName(fileName);
        if (assetInfo == null)
        {
            Logs.WriteWarning($"[TranslucentDrawOrderDemo] Sprite asset '{fileName}' was not found.");
            return null;
        }

        var sprite = new StaticSpriteComponent { SpriteAssetId = assetInfo.Id, Color = color, LocalPosition = position, LocalScale = new Vector3(scale, scale, 1f) };
        world.AddEntity(new Entity { Name = name, RootComponent = sprite });
        return sprite;
    }

    private static StaticModelComponent AddPlate(World world, GraphicsDevice device, float x)
    {
        var plate = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(1.8f, 1.8f, 0.05f)) };
        plate.StaticModel.Meshes[0].Initialize(device);
        plate.StaticModel.Meshes[0].Material = new UnlitTextureMaterial
        {
            Tint = new Color(40, 120, 255),
            Alpha = 0.55f,
            Queue = RenderQueue.Transparent,
            BlendState = BlendState.NonPremultiplied,
            DepthStencilState = DepthStencilState.DepthRead,
        };
        world.AddEntity(new Entity { Name = $"Plate {x.ToString(CultureInfo.InvariantCulture)}", RootComponent = plate });
        return plate;
    }

    private void ReadFrozenSeconds()
    {
        string text = Environment.GetEnvironmentVariable(TimeVariable);
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) && double.IsFinite(seconds) && seconds >= 0d)
        {
            _seconds = seconds;
            _frozen = true;
            return;
        }

        Logs.WriteWarning($"[TranslucentDrawOrderDemo] {TimeVariable} '{text}' is not a number of seconds; the plates move.");
    }
}
