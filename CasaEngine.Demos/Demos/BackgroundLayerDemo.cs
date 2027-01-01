using System;
using System.Collections.Generic;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>Compares ordinary and background mesh depth with procedural geometry and particles.</summary>
public sealed class BackgroundLayerDemo : Demo
{
    private CasaEngineGame _game;
    private StaticModelComponent _slab;
    private StaticModelComponent _panel;
    private bool _background;
    private bool _twoGroups = true;
    private bool _reversePriority;
    private string _status = "";

    public override string Title => "Background Layer";
    public override string Description => "Compare background depth groups with ordinary mesh depth, an actor and depth-tested effects.";
    public override string DocumentationPath => "docs/engine/demos-check-notes.md";
    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("toggle Default / Background", "Cutscene.Restart"),
        DemoControl.ForActions("toggle one / two background groups", "Ik.Toggle"),
        DemoControl.ForActions("reverse background priorities", "Cutscene.Reset"),
    };
    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The slab and panel are closer to the camera than the actor and effects.",
        "Background releases their depth: effects cross the backdrop but remain hidden by the actor.",
        "Two groups obey priority rather than distance; one group retains self-occlusion.",
    };

    public override void ConfigureSceneLighting(World world)
    {
        var environment = world.EnvironmentSettings;
        environment.Type = EnvironmentType.None;
        environment.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        environment.BackgroundColor = new Color(22, 25, 34);
        environment.AmbientColor = Vector3.One;
        environment.AmbientIntensity = 1f;
        environment.SpecularIntensity = 0f;
        environment.MarkDirty();
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        string view = Environment.GetEnvironmentVariable("CASAENGINE_BACKGROUND_DEMO_VIEW") ?? "front";
        Vector3 eye = view switch
        {
            "front" => new Vector3(0f, 0f, 9f),
            "side" => new Vector3(3f, 1f, 9f),
            _ => throw new InvalidOperationException($"Unknown background demo view '{view}'; expected front or side."),
        };
        DemoCameraFraming.Frame(camera, eye, Vector3.Zero);
    }

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        string mode = Environment.GetEnvironmentVariable("CASAENGINE_BACKGROUND_DEMO_MODE") ?? "default";
        (_background, _twoGroups, _reversePriority) = mode switch
        {
            "default" => (false, true, false),
            "one" => (true, false, false),
            "two" => (true, true, false),
            "reverse" => (true, true, true),
            _ => throw new InvalidOperationException($"Unknown background demo mode '{mode}'; expected default, one, two or reverse."),
        };
        _slab = AddBox("Slab", new Vector3(0f, 0f, 1.5f), new Vector3(6f, 3.6f, 0.1f), new Color(95, 105, 115));
        _panel = AddBox("Panel", new Vector3(1.3f, 0.65f, 1.0f), new Vector3(2.4f, 1.5f, 0.1f), new Color(172, 115, 64));
        AddBox("Actor", new Vector3(0f, 0f, 0.8f), new Vector3(0.9f, 2.2f, 0.3f), new Color(225, 195, 72));

        AddEffect("Additive", new BoxPrimitive(3.5f, 0.45f, 0.05f), new Vector3(0f, 0.35f, 0.5f),
            RiggedMaterialBlendMode.Additive, new Vector4(0.05f, 0.3f, 0.8f, 0.8f));
        var disc = AddEffect("Subtractive disc", new CylinderPrimitive(0.05f, 2f, 32), new Vector3(0f, -0.75f, 0.5f),
            RiggedMaterialBlendMode.Subtractive, new Vector4(0.6f, 0.15f, 0.1f, 0.8f));
        disc.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Right, MathHelper.PiOver2);
        AddParticles();
        ApplyModes();
    }

    private StaticModelComponent AddBox(string name, Vector3 position, Vector3 size, Color color)
    {
        var model = StaticModel.CreateFromPrimitive(new BoxPrimitive(size.X, size.Y, size.Z));
        model.Meshes[0].Material = new LitDiffuseMaterial
        {
            DiffuseColor = color,
            AmbientColor = Vector3.One,
            SpecularColor = Vector3.Zero,
        };
        model.Meshes[0].Initialize(_game.GraphicsDevice);
        var component = new StaticModelComponent { StaticModel = model, LocalPosition = position };
        _game.GameManager.CurrentWorld.AddEntity(new Entity { Name = name, RootComponent = component });
        return component;
    }

    private StaticModelComponent AddEffect(string name, GeometricPrimitive primitive, Vector3 position,
        RiggedMaterialBlendMode blend, Vector4 color)
    {
        var model = StaticModel.CreateFromPrimitive(primitive);
        model.Meshes[0].Material = new CasaEngine.Framework.Materials.Runtime.StaticEffectMaterial
        {
            BlendMode = blend,
            Modulation = color,
            RasterizerState = RasterizerState.CullNone,
        };
        model.Meshes[0].Initialize(_game.GraphicsDevice);
        var component = new StaticModelComponent { StaticModel = model, LocalPosition = position };
        _game.GameManager.CurrentWorld.AddEntity(new Entity { Name = name, RootComponent = component });
        return component;
    }

    private void AddParticles()
    {
        var asset = new ParticleEffectAsset { Name = "Depth tested particles" };
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Particles", Duration = 2f, Looping = true, MaxParticles = 80 };
        emitter.GetOrAddModule<RateModule>().Rate = 30f;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Box;
        emitter.GetOrAddModule<ShapeModule>().Size = new Vector3(3.5f, 0.35f, 0f);
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(1f, 1.5f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(0f, 0f);
        emitter.FindModule<ParticleModule>().Rotation = new FloatRange(0f, 0f);
        emitter.FindModule<ParticleModule>().AngularVelocity = new FloatRange(0f, 0f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(0.12f));
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Additive;
        emitter.FindModule<DrawModule>().DepthTest = true;
        emitter.GetOrAddModule<FlipbookModule>().Columns = 2;
        emitter.GetOrAddModule<FlipbookModule>().Rows = 2;
        emitter.GetOrAddModule<FlipbookModule>().FrameCount = 4;
        emitter.GetOrAddModule<FlipbookModule>().FrameOverLifetime = FloatCurve.Constant(0.3f);
        asset.Emitters.Add(emitter);
        var component = new ParticleSystemComponent { PlayOnStart = true, LocalPosition = new Vector3(0f, 0.75f, 0.5f) };
        component.SetParticleEffectAsset(asset);
        _game.GameManager.CurrentWorld.AddEntity(new Entity { Name = "Depth tested particles", RootComponent = component });
    }

    public override void Update(GameTime gameTime)
    {
        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            _background = !_background;
            ApplyModes();
        }
        if (DemoInput.WasPressed(_game, "Ik.Toggle"))
        {
            _twoGroups = !_twoGroups;
            ApplyModes();
        }
        if (DemoInput.WasPressed(_game, "Cutscene.Reset"))
        {
            _reversePriority = !_reversePriority;
            ApplyModes();
        }
    }

    private void ApplyModes()
    {
        _slab.RenderLayer = _panel.RenderLayer = _background ? MeshRenderLayer.Background : MeshRenderLayer.Default;
        _slab.BackgroundPriority = _reversePriority ? 1 : 0;
        _panel.BackgroundPriority = _twoGroups ? (_reversePriority ? 0 : 1) : _slab.BackgroundPriority;
        string priority = _twoGroups ? (_reversePriority ? "slab higher" : "panel higher") : "same priority";
        _status = $"{(_background ? "Background" : "Default")} | {(_twoGroups ? "two groups" : "one group")} | {priority}";
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null) return;
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        game.FontSystem.GetFont(14).DrawText(spriteBatch, _status, new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        if (_game?.GameManager.CurrentWorld is { } world)
        {
            world.EnvironmentSettings.ResetToDefaults();
            world.EnvironmentSettings.MarkDirty();
        }
        _game = null;
        _slab = null;
        _panel = null;
    }
}
