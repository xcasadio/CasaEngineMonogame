using System.Collections.Generic;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Additive and subtractive mesh materials (ADR-0288). A grey plane, a red disc whose glTF material declares
/// <c>"extras": { "blend_mode": "subtractive" }</c> and a blue disc whose material declares <c>"additive"</c>, both
/// <c>alphaMode: BLEND</c> with an alpha of 0.5. Only a white ambient light shades them, so the colour of each surface is
/// its vertex colour: the subtractive disc takes half its red away from the grey (0.5, 0.5, 0.5) and leaves (0, 0.5, 0.5);
/// the additive disc adds half its blue and gives (0.5, 0.5, 1).
/// <para/>
/// Types to look at: <see cref="RiggedModelMaterial.BlendMode"/> and <see cref="RiggedMaterialBlendMode"/>.
/// </summary>
public class MeshBlendModesDemo : Demo
{
    private const string ModelFileName = "SkinnedMesh\\blend_discs.model";

    private CasaEngineGame _game;

    public override string Title => "Mesh blend modes";
    public override string Description =>
        "A grey plane with two discs in front of it. The left disc is subtractive: it darkens the plane by its red colour. " +
        "The right disc is additive: it brightens the plane by its blue colour. Both have an alpha of one half.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The plane is a mid grey (128, 128, 128): only a white ambient light shades the scene.",
        "The left disc is red, subtractive, alpha 0.5: the plane loses half a red there and turns teal, about (0, 128, 128).",
        "The right disc is blue, additive, alpha 0.5: the plane gains half a blue there and turns light blue, about (128, 128, 255).",
        "The mode is written in the glTF file, in the extras of each material: \"blend_mode\": \"subtractive\" or \"additive\".",
    };

    public override string DocumentationPath => "docs/engine/demos-check-notes.md";

    // A plain background and a white ambient light only, so the colours on screen are the vertex colours of the model.
    public override void ConfigureSceneLighting(CasaEngine.Framework.Scene.World.World world)
    {
        var environmentSettings = world.EnvironmentSettings;
        environmentSettings.Type = EnvironmentType.None;
        environmentSettings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        environmentSettings.BackgroundColor = new Color(20, 20, 20);
        environmentSettings.BackgroundCubemap = null;
        environmentSettings.SpecularEnvironmentCubemap = null;
        environmentSettings.AmbientColor = Vector3.One;
        environmentSettings.AmbientIntensity = 1.0f;
        environmentSettings.SpecularIntensity = 0.0f;
        environmentSettings.MarkDirty();
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 0f, 6f), Vector3.Zero);
    }

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;

        // The model is the asset SkinnedMesh/blend_discs.model, which names its glTF file by id (see AssetInfos.json).
        var skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>(ModelFileName);
        skinnedMesh.Initialize(game.AssetContentManager);

        var entity = new Entity { Name = "BlendDiscs" };
        entity.RootComponent = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
        game.GameManager.CurrentWorld.AddEntity(entity);
    }

    public override void Update(GameTime gameTime)
    {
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
        font.DrawText(spriteBatch, "subtractive (left)   additive (right)", new Vector2(10f, 10f), Color.White);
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

        _game = null;
    }
}
