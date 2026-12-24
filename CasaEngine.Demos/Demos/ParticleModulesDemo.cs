using System;
using System.Collections.Generic;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The motion and drawing modules of a particle emitter, one state per module, each effect built in code. State 1 is the
/// subtractive blend (<see cref="ParticleBlendMode.Subtractive"/>, ADR-0406): a smoke of quads and a column of boxes that
/// take light away from a light background, with a colour that differs per channel.
/// </summary>
/// <remarks>
/// <c>CASAENGINE_PARTICLE_MODULES_STATE=&lt;state number&gt;</c> starts the demo in that state, for a capture
/// (<c>CASAENGINE_START_DEMO="Particle modules"</c>, <c>CASAENGINE_CAPTURE_SCREENSHOT_PATH</c>).
/// </remarks>
public sealed class ParticleModulesDemo : Demo
{
    private const string NextAction = "ParticleModules.Next";
    private const string StateVariable = "CASAENGINE_PARTICLE_MODULES_STATE";

    // Ids of the soft round sprite and of the untextured box in the demos' asset catalogue.
    private static readonly Guid SoftParticle = new("2af8c1e7-8d4e-4a87-b146-8b84d888fff2");
    private static readonly Guid Box = new("6a220bb5-1903-4943-a7ff-297fc87f4201");

    private static readonly Color LightBackground = new(214, 217, 223);

    private sealed record State(string Label, Color Background, Action<ParticleModulesDemo> Build);

    private static readonly State[] States =
    {
        new("subtractive blend: quads on the left, boxes on the right", LightBackground, demo => demo.BuildSubtractive()),
    };

    private readonly List<Entity> _entities = new();
    private CasaEngineGame? _game;
    private int _state;

    public override string Title => "Particle modules";

    public override string Description =>
        "The modules of a particle emitter, one state each. The subtractive blend takes light away from what is behind the " +
        "particles, for a dark smoke or a shadow that a normal blend cannot give.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new[]
    {
        DemoControl.ForActions("next state", NextAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Subtractive blend: the quads and the boxes darken the light background; where they overlap, it gets darker again.",
    };

    public override string DocumentationPath => "docs/engine/particle-system-features.md";

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 1.6f, 6f), new Vector3(0f, 1.2f, 0f));
    }

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        int first = int.TryParse(Environment.GetEnvironmentVariable(StateVariable), out int requested) ? requested - 1 : 0;
        SelectState(Math.Clamp(first, 0, States.Length - 1));
    }

    public override void Update(GameTime gameTime)
    {
        if (DemoInput.WasPressed(_game!, NextAction))
        {
            SelectState((_state + 1) % States.Length);
        }
    }

    public override void Clean()
    {
        _entities.Clear();
        _game = null;
    }

    private void SelectState(int state)
    {
        _state = state;
        World world = _game!.GameManager.CurrentWorld;
        foreach (Entity entity in _entities)
        {
            world.RemoveEntity(entity);
        }

        _entities.Clear();

        // A plain background and a white ambient light: the colours on screen are the ones of the particles.
        WorldEnvironmentSettings environment = world.EnvironmentSettings;
        environment.Type = EnvironmentType.None;
        environment.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        environment.BackgroundColor = States[state].Background;
        environment.AmbientColor = Vector3.One;
        environment.AmbientIntensity = 1f;
        environment.MarkDirty();

        States[state].Build(this);
    }

    /// <summary>Plays an effect of one emitter at a position.</summary>
    private Entity Play(Vector3 position, ParticleEmitterDefinition emitter)
    {
        var asset = new ParticleEffectAsset { Name = emitter.Name, Seed = 7u };
        asset.Emitters.Add(emitter);
        var component = new ParticleSystemComponent { PlayOnStart = true, Looping = true };
        var entity = new Entity { Name = emitter.Name, RootComponent = component };
        component.LocalPosition = position;
        component.SetParticleEffectAsset(asset);
        _game!.GameManager.CurrentWorld.AddEntity(entity);
        _entities.Add(entity);
        return entity;
    }

    private void BuildSubtractive()
    {
        // The colour is the light taken away: this one takes more red than blue, so the smoke turns bluish.
        ParticleEmitterDefinition smoke = CreateDarkSmoke("Dark smoke quads");
        smoke.Renderer.TextureAssetId = SoftParticle;
        Play(new Vector3(-1.4f, 0.1f, 0f), smoke);

        ParticleEmitterDefinition boxes = CreateDarkSmoke("Dark boxes");
        boxes.Initial.Size = new Vector2Range(new Vector2(0.25f), new Vector2(0.5f));
        boxes.Renderer.RenderMode = ParticleRenderMode.Mesh;
        boxes.Renderer.ModelAssetId = Box;
        Play(new Vector3(1.4f, 0.1f, 0f), boxes);
    }

    private static ParticleEmitterDefinition CreateDarkSmoke(string name)
    {
        var emitter = new ParticleEmitterDefinition { Name = name, Looping = true, Duration = 2f, MaxParticles = 64 };
        emitter.Emission.RateOverTime = 14f;
        emitter.Shape.ShapeType = ParticleShapeType.Cone;
        emitter.Shape.AngleDegrees = 16f;
        emitter.Initial.Lifetime = new FloatRange(1.4f, 2f);
        emitter.Initial.Speed = new FloatRange(0.8f, 1.3f);
        emitter.Initial.UniformSize = true;
        emitter.Initial.Size = new Vector2Range(new Vector2(0.6f), new Vector2(1f));
        emitter.Initial.StartColor = ColorGradient.Constant(new Color(70, 56, 38, 255));
        emitter.Simulation.Gravity = Vector3.Zero;
        emitter.Simulation.AlphaOverLifetime = FloatCurve.FadeOut();
        emitter.Renderer.BlendMode = ParticleBlendMode.Subtractive;
        return emitter;
    }
}
