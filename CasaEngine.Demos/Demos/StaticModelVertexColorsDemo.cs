using CasaEngine.Core.Serialization;
using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A static model that keeps the vertex colours and the embedded image of its glTF source (ADR-0299). The source,
/// <c>StaticModels/painted_tiles.gltf</c>, was written for this repository: a 2 x 2 grid of tiles whose nine vertices each have
/// their own <c>COLOR_0</c>, textured by an 8 x 8 grey checker embedded in the file as a PNG. The editor import turned it into
/// <c>painted_tiles.staticModel</c> (with a <c>colors</c> array) and <c>painted_tiles-image-0.png</c> (the embedded image,
/// written next to it); both files are the unedited output of <c>EditorAssetImportService.ImportFile</c>.
/// <para/>
/// The demo draws the model twice under a white ambient light only: on the left with a lit forward material, on the right with
/// a lit PBR material, both with the checker as base colour texture. In both, the vertex colour multiplies the base colour.
/// <para/>
/// Types to look at: <see cref="StaticModelMesh.GetColors"/>, <see cref="VertexPositionNormalTextureColor"/>.
/// </summary>
public class StaticModelVertexColorsDemo : Demo
{
    private const string ModelFileName = "StaticModels/painted_tiles.staticModel";
    private const string ImageFileName = "StaticModels/painted_tiles-image-0.png";

    private CasaEngineGame _game;

    public override string Title => "Static model vertex colours";
    public override string Description =>
        "Two copies of an imported glTF model: nine coloured vertices over a grey checker image embedded in the file. " +
        "Left: lit forward material. Right: lit PBR material.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The colours blend from vertex to vertex: red, yellow, green on the top row, magenta, white, cyan in the middle, blue, orange, violet at the bottom.",
        "The checker is the image embedded in the glTF file: the import wrote it as painted_tiles-image-0.png.",
        "The white centre vertex shows the checker unchanged; elsewhere the vertex colour tints it.",
        "Both copies look alike: lit forward and lit PBR both multiply the base colour by the vertex colour.",
    };

    public override string DocumentationPath => "docs/engine/demos-check-notes.md";

    // A plain background and a white ambient light only, so the colours on screen are the vertex colours times the checker.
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
        var checker = game.AssetContentManager.LoadFromFile<Texture2D>(ImageFileName);

        AddModel(game, "LitForwardTiles", new Vector3(-1.25f, 0f, 0f), new LitDiffuseMaterial
        {
            BasColor = checker,
            DiffuseColor = Color.White,
            AmbientColor = Vector3.One,
            SpecularColor = Vector3.Zero,
            SamplerState = SamplerState.PointClamp,
            RasterizerState = RasterizerState.CullNone,
        });
        AddModel(game, "LitPbrTiles", new Vector3(1.25f, 0f, 0f), new LitPbrMaterial
        {
            BaseColorTexture = checker,
            Metallic = 0.0f,
            Roughness = 1.0f,
            SamplerState = SamplerState.PointClamp,
            RasterizerState = RasterizerState.CullNone,
        });
    }

    private static void AddModel(CasaEngineGame game, string name, Vector3 position, MaterialBase material)
    {
        var model = new StaticModel();
        model.Load(JsonHelper.ParseObject(File.ReadAllText(Path.Combine(EngineEnvironment.ProjectPath, ModelFileName))));
        foreach (var mesh in model.Meshes)
        {
            // The demo chooses the material: the imported material asset is not part of the demo content.
            mesh.MaterialAssetId = Guid.Empty;
            mesh.TextureAssetId = Guid.Empty;
            mesh.Material = material;
            mesh.Initialize(game.GraphicsDevice);
        }

        var entity = new Entity { Name = name };
        entity.RootComponent = new StaticModelComponent { StaticModel = model, Position = position };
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
        font.DrawText(spriteBatch, "lit forward (left)   lit pbr (right)", new Vector2(10f, 10f), Color.White);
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
