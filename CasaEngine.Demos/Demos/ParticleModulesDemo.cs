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
/// subtractive blend (<see cref="ParticleBlendMode.Subtractive"/>, ADR-0438): a smoke of quads and a column of boxes that
/// take light away from a light background, with a colour that differs per channel. States 2 and 3 are the forces
/// (<see cref="ForceModule"/>, ADR-0439): the ones that accelerate, then the ones that move. State 4 is the rotation of mesh
/// particles (ADR-0408): a tumble that the ground slows down, a model along its velocity, a model facing the camera. State 5 is
/// the stretched billboard and state 6 the ribbon behind each particle (<see cref="RibbonModule"/>, ADR-0409). State 7 is
/// the directional force (ADR-0548) in two emitters that turn: in their axes, then in those of the world. State 9 is the module
/// stack (ADR-0656): one rising spiral with its orbit and radial forces in both orders, then with a module doubled, then with
/// one switched off. State 10 is the parameters of an effect (ADR-0657): one file, two entities, one with its own values and
/// one whose density the game changes.
/// </summary>
/// <remarks>
/// <c>CASAENGINE_PARTICLE_MODULES_STATE=&lt;state number&gt;</c> starts the demo in that state, for a capture
/// (<c>CASAENGINE_START_DEMO="Particle modules"</c>, <c>CASAENGINE_CAPTURE_SCREENSHOT_PATH</c>).
/// </remarks>
public sealed class ParticleModulesDemo : Demo
{
    private const string NextAction = "ParticleModules.Next";
    private const string StateVariable = "CASAENGINE_PARTICLE_MODULES_STATE";

    // Ids of the soft round sprite and of the models in the demos' asset catalogue.
    private static readonly Guid SoftParticle = new("2af8c1e7-8d4e-4a87-b146-8b84d888fff2");
    private static readonly Guid Box = new("6a220bb5-1903-4943-a7ff-297fc87f4201");
    private static readonly Guid Debris = new("6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b7b01");
    private static readonly Guid Dart = new("6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b7b02");
    private static readonly Guid Halo = new("6f0a3f52-1f0e-4a57-9c7d-2d0c6c1b7b03");

    // Content/Particles/parameter_fountain.particle: parameters "density" (rate) and "tint" (start colour).
    private static readonly Guid ParameterFountain = new("7b1f4c9e-2d63-4a58-9c0e-6a1d3f5b8e24");

    private static readonly Color LightBackground = new(214, 217, 223);
    private static readonly Color DarkBackground = new(18, 20, 26);

    private sealed record State(string Label, Color Background, Action<ParticleModulesDemo> Build);

    private static readonly State[] States =
    {
        new("subtractive blend: quads on the left, boxes on the right", LightBackground, demo => demo.BuildSubtractive()),
        new("forces that accelerate: an attraction on the left, a vortex on the right", DarkBackground, demo =>
        {
            demo.Play(new Vector3(-1.7f, 1.3f, 0f), CreateInhale());
            demo.Play(new Vector3(1.7f, 0.2f, 0f), CreateWhirl());
        }),
        new("forces that move: a ring in orbit, a shell that converges, a rising spiral", DarkBackground, demo =>
        {
            demo.Play(new Vector3(-1.9f, 1.2f, 0f), CreateRing());
            demo.Play(new Vector3(0f, 1.2f, 0f), CreateConverge());
            demo.Play(new Vector3(1.9f, 0.1f, 0f), CreateSpiral());
        }),
        new("mesh rotation: debris that tumble and bounce, darts along their path, halos facing the camera", DarkBackground, demo =>
        {
            demo.Play(new Vector3(-1.9f, 0.4f, 0f), CreateDebris());
            demo.Play(new Vector3(-0.5f, 0.2f, 0f), CreateDarts());
            demo.Play(new Vector3(2.1f, 1.2f, 0f), CreateHalos());
        }),
        new("stretched billboards: rain on the left, lines that converge on the right", DarkBackground, demo =>
        {
            demo.Play(new Vector3(-1.6f, 2.9f, 0f), CreateRain());
            demo.Play(new Vector3(1.6f, 1.2f, 0f), CreateLines());
        }),
        new("ribbons: comets on the left, a vertical ribbon in orbit on the right", DarkBackground, demo =>
        {
            demo.Play(new Vector3(-1.7f, 0f, 0f), CreateComets());
            demo.Play(new Vector3(1.6f, 1.1f, 0f), CreateOrbitRibbon());
        }),
        new("directional force in emitters that turn: in their axes on the left, in the world on the right", DarkBackground, demo =>
        {
            demo._turning.Add(demo.Play(new Vector3(-1.7f, 1.3f, 0f), CreateJets()));
            demo._turning.Add(demo.Play(new Vector3(1.2f, 0.4f, 0f), CreateWind()));
        }),
        new("smoothed ribbon: the same fast circle, straight on the left, smoothed on the right", DarkBackground, demo =>
        {
            demo.Play(new Vector3(-1.5f, 1.2f, 0f), CreateFastArc(null));
            demo.Play(new Vector3(1.5f, 1.2f, 0f), CreateFastArc(new RibbonSmoothing()));
        }),
        new("module stack: both orders of two forces on the left, a doubled module in the middle, one switched off on the right", DarkBackground, demo =>
        {
            demo.Play(new Vector3(-1.9f, 0.1f, 0f), CreateStack("Orbit then radial", new Color(120, 255, 170), radialFirst: false));
            demo.Play(new Vector3(-1.9f, 0.1f, 0f), CreateStack("Radial then orbit", new Color(255, 110, 200), radialFirst: true));

            ParticleEmitterDefinition doubled = CreateStack("Doubled orbit", new Color(255, 220, 120), radialFirst: false);
            doubled.Modules.Add(CreateStackOrbit());
            demo.Play(new Vector3(0.2f, 0.1f, 0f), doubled);

            ParticleEmitterDefinition cut = CreateStack("Radial off", new Color(110, 190, 255), radialFirst: false);
            cut.FindModule<RadialModule>().Enabled = false;
            demo.Play(new Vector3(2.1f, 0.1f, 0f), cut);
        }),
        new("parameters: one effect, its own values on the left, a density the game changes on the right", DarkBackground, demo =>
        {
            var own = new ParticleSystemComponent();
            own.ParameterOverrides["density"] = ParticleParameterValue.From(0.5f);
            own.ParameterOverrides["tint"] = ParticleParameterValue.From(new Color(90, 170, 255));
            demo.PlayAsset(new Vector3(-1.5f, 0.1f, 0f), "Own values", own);

            demo._breathing = demo.PlayAsset(new Vector3(1.5f, 0.1f, 0f), "Changed by the game", new ParticleSystemComponent());
        }),
    };

    private const float TurnsPerSecond = 0.25f;

    private readonly List<Entity> _entities = new();
    private readonly List<Entity> _turning = new();
    private float _turn;
    private ParticleSystemComponent? _breathing;
    private float _breath;
    private CasaEngineGame? _game;
    private int _state;

    public override string Title => "Particle modules";

    public override string Description =>
        "The modules of a particle emitter, one state each. The subtractive blend takes light away from what is behind the " +
        "particles, for a dark smoke or a shadow that a normal blend cannot give. The forces pull, turn, spread or gather the " +
        "particles around a centre or an axis. Mesh particles tumble, follow their path or face the camera. Stretched billboards " +
        "draw rain and speed lines, and a ribbon shows where each particle passed, along straight segments or a smooth curve. " +
        "A directional force pushes like a jet that turns with its emitter, or like a wind that does not. The last state shows " +
        "what the stack of modules changes: the order of two forces, a module used twice and a module switched off. Parameters " +
        "give one effect different values on each entity, and let the game change them while it plays.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new[]
    {
        DemoControl.ForActions("next state", NextAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Subtractive blend: the quads and the boxes darken the light background; where they overlap, it gets darker again.",
        "Attraction and vortex: the speed grows, so the sparks rush into the centre and whirl faster as they rise.",
        "Orbit and radial: the ring keeps its size, the shell closes on its centre, and the spiral opens then closes.",
        "Mesh rotation: the debris tumble slower after each bounce and rest without turning; each dart points where it goes.",
        "Stretched billboards: each drop is as long as its speed; the lines are bright at the front and fade at the back.",
        "Ribbons: the tail of a comet ends after half a second and outlives it; the orbiting one stays vertical and tapers.",
        "Directional force: both emitters turn; the jet on the left sweeps around, the sparks on the right always leave to the right.",
        "Smoothed ribbon: the same fast circle with few points, broken on the left and round on the right.",
        "Module stack: white where the two orders of the forces agree, green and pink where they part; the doubled orbit winds the " +
        "yellow spiral tighter; with the radial force off, the blue sparks stay on their small circle.",
        "Parameters: the blue fountain stays sparse with the values of its entity; the orange one thins out and thickens again.",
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

        _turn = (_turn + (float)gameTime.ElapsedGameTime.TotalSeconds * TurnsPerSecond) % 1f;
        foreach (Entity entity in _turning)
        {
            entity.RootComponent.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Backward, _turn * MathHelper.TwoPi);
        }

        if (_breathing != null)
        {
            // Between 0.2 and 3.8, one cycle every four seconds. SetParameter allocates nothing.
            _breath = (_breath + (float)gameTime.ElapsedGameTime.TotalSeconds) % 4f;
            _breathing.SetParameter("density", 2f - 1.8f * MathF.Cos(_breath * MathHelper.PiOver2));
        }
    }

    public override void Clean()
    {
        _entities.Clear();
        _turning.Clear();
        _breathing = null;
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
        _turning.Clear();
        _breathing = null;
        _breath = 0f;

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
        var component = new ParticleSystemComponent { PlayOnStart = true };
        var entity = new Entity { Name = emitter.Name, RootComponent = component };
        component.LocalPosition = position;
        component.SetParticleEffectAsset(asset);
        _game!.GameManager.CurrentWorld.AddEntity(entity);
        _entities.Add(entity);
        return entity;
    }

    /// <summary>Plays the effect of the demo content that declares parameters: both entities share the asset.</summary>
    private ParticleSystemComponent PlayAsset(Vector3 position, string name, ParticleSystemComponent component)
    {
        component.PlayOnStart = true;
        component.ParticleEffectAssetId = ParameterFountain;
        component.LocalPosition = position;
        var entity = new Entity { Name = name, RootComponent = component };
        _game!.GameManager.CurrentWorld.AddEntity(entity);
        _entities.Add(entity);
        return component;
    }

    private void BuildSubtractive()
    {
        // The colour is the light taken away: this one takes more red than blue, so the smoke turns bluish.
        ParticleEmitterDefinition smoke = CreateDarkSmoke("Dark smoke quads");
        smoke.FindModule<DrawModule>().TextureAssetId = SoftParticle;
        Play(new Vector3(-1.4f, 0.1f, 0f), smoke);

        ParticleEmitterDefinition boxes = CreateDarkSmoke("Dark boxes");
        boxes.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.25f), new Vector2(0.5f));
        boxes.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        boxes.FindModule<DrawModule>().ModelAssetId = Box;
        Play(new Vector3(1.4f, 0.1f, 0f), boxes);
    }

    /// <summary>Soft light sprites without gravity or a start speed, so that only the forces move them.</summary>
    private static ParticleEmitterDefinition CreateSpark(string name, Color color, float rate, float lifetime, float size)
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = name, Looping = true, Duration = 2f, MaxParticles = 256 };
        emitter.GetOrAddModule<RateModule>().Rate = rate;
        emitter.GetOrAddModule<ShapeModule>().EmitFromShell = true;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(lifetime);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        emitter.FindModule<ParticleModule>().UniformSize = true;
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(size));
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(color);
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Pulse();
        emitter.FindModule<DrawModule>().TextureAssetId = SoftParticle;
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Additive;
        return emitter;
    }

    /// <summary>Born at rest on a sphere, the sparks fall faster and faster into its centre.</summary>
    private static ParticleEmitterDefinition CreateInhale()
    {
        ParticleEmitterDefinition emitter = CreateSpark("Inhale", new Color(255, 170, 70), 90f, 0.85f, 0.16f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        emitter.GetOrAddModule<ShapeModule>().Radius = 1.3f;
        emitter.Modules.Add(new AttractionModule { Strength = new FloatRange(3f, 3.5f) });
        return emitter;
    }

    /// <summary>A vortex speeds the sparks up around the axis while an attraction from the axis keeps them near it.</summary>
    private static ParticleEmitterDefinition CreateWhirl()
    {
        ParticleEmitterDefinition emitter = CreateSpark("Whirl", new Color(110, 190, 255), 70f, 1.8f, 0.16f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.7f;
        emitter.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(90f, 0f, 0f);
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(0f, 0.9f, 0f));
        emitter.Modules.Add(new VortexModule { Strength = FloatRange.Constant(1.8f) });
        emitter.Modules.Add(new AttractionModule
        {
            From = ParticleForceOrigin.Axis,
            Strength = FloatRange.Constant(9f),
        });
        return emitter;
    }

    /// <summary>A tilted ring whose sparks all turn at the same rate, on a circle that never changes.</summary>
    private static ParticleEmitterDefinition CreateRing()
    {
        ParticleEmitterDefinition emitter = CreateSpark("Ring", new Color(255, 220, 120), 40f, 1.8f, 0.18f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.9f;
        emitter.GetOrAddModule<ShapeModule>().ArcDegrees = 40f;
        emitter.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(-45f, 0f, 0f);
        emitter.Modules.Add(new OrbitModule
        {
            Axis = new Vector3(0f, 1f, 1f),
            Strength = FloatRange.Constant(200f),
        });
        return emitter;
    }

    /// <summary>A shell that closes on its centre: the curve makes it start slowly, and it stops at the centre.</summary>
    private static ParticleEmitterDefinition CreateConverge()
    {
        ParticleEmitterDefinition emitter = CreateSpark("Converge", new Color(190, 130, 255), 0f, 1.6f, 0.14f);
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0f, CountMin = 120, CountMax = 120 });
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        emitter.GetOrAddModule<ShapeModule>().Radius = 1f;
        emitter.Modules.Add(new RadialModule
        {
            Strength = FloatRange.Constant(-1.4f),
            OverLifetime = FloatCurve.FadeIn(),
        });
        return emitter;
    }

    /// <summary>A rising spiral: an orbit turns the sparks while a radial force opens the spiral, then closes it.</summary>
    private static ParticleEmitterDefinition CreateSpiral()
    {
        ParticleEmitterDefinition emitter = CreateSpark("Spiral", new Color(120, 255, 170), 45f, 2.2f, 0.16f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.15f;
        emitter.GetOrAddModule<ShapeModule>().ArcDegrees = 1f;
        emitter.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(90f, 0f, 0f);
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(0f, 1.1f, 0f));
        emitter.Modules.Add(new OrbitModule { Strength = FloatRange.Constant(420f) });
        var openThenClose = new FloatCurve();
        openThenClose.AddKey(0f, 1f);
        openThenClose.AddKey(1f, -1f);
        emitter.Modules.Add(new RadialModule
        {
            From = ParticleForceOrigin.Axis,
            Strength = FloatRange.Constant(1.2f),
            OverLifetime = openThenClose,
        });
        return emitter;
    }

    /// <summary>
    /// A rising spiral for the module stack: the radial force pushes away from an axis beside the one the sparks orbit, so the
    /// order of the two forces changes their path.
    /// </summary>
    private static ParticleEmitterDefinition CreateStack(string name, Color color, bool radialFirst)
    {
        ParticleEmitterDefinition emitter = CreateSpark(name, color, 45f, 2.2f, 0.08f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.15f;
        emitter.GetOrAddModule<ShapeModule>().ArcDegrees = 1f;
        emitter.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(90f, 0f, 0f);
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(0f, 1.1f, 0f));
        var radial = new RadialModule
        {
            From = ParticleForceOrigin.Axis,
            Center = new Vector3(0.7f, 0f, 0f),
            Strength = FloatRange.Constant(1.1f),
        };
        OrbitModule orbit = CreateStackOrbit();
        emitter.Modules.Add(radialFirst ? radial : orbit);
        emitter.Modules.Add(radialFirst ? orbit : radial);
        return emitter;
    }

    private static OrbitModule CreateStackOrbit() => new() { Strength = FloatRange.Constant(420f) };

    /// <summary>Slabs thrown up that tumble around a random axis; each contact with the ground takes half of their rotation.</summary>
    private static ParticleEmitterDefinition CreateDebris()
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Debris", Looping = true, Duration = 3f, MaxParticles = 64 };
        emitter.GetOrAddModule<RateModule>().Rate = 0f;
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0f, CountMin = 16, CountMax = 16 });
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Cone;
        emitter.GetOrAddModule<ShapeModule>().AngleDegrees = 16f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2.9f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(3f, 5f);
        emitter.FindModule<ParticleModule>().UniformSize = true;
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.16f), new Vector2(0.34f));
        emitter.GetOrAddModule<MeshRotationModule>().RotationDegrees = new Vector3Range(new Vector3(-180f), new Vector3(180f));
        emitter.GetOrAddModule<MeshRotationModule>().AngularVelocity = new Vector3Range(new Vector3(-540f), new Vector3(540f));
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0f, -9.81f, 0f);
        emitter.Modules.Add(new GroundModule { GroundHeight = 0f, Restitution = 0.45f, TangentialRetention = 0.7f, AngularRetention = 0.5f });
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        emitter.FindModule<DrawModule>().ModelAssetId = Debris;
        return emitter;
    }

    /// <summary>A fountain of darts: the point follows the velocity along the arc, while the dart spins around its own length.</summary>
    private static ParticleEmitterDefinition CreateDarts()
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Darts", Looping = true, Duration = 2f, MaxParticles = 64 };
        emitter.GetOrAddModule<RateModule>().Rate = 7f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(1.5f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = new Vector3Range(new Vector3(0.7f, 6f, -0.3f), new Vector3(1.5f, 7f, 0.3f));
        emitter.FindModule<ParticleModule>().UniformSize = true;
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(0.5f));
        emitter.GetOrAddModule<MeshRotationModule>().AngularVelocity = Vector3Range.Constant(new Vector3(0f, 0f, 360f));
        emitter.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0f, -9.81f, 0f);
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        emitter.FindModule<DrawModule>().ModelAssetId = Dart;
        emitter.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.Velocity;
        return emitter;
    }

    /// <summary>Flat rings that stay parallel to the screen wherever the camera is, turn on themselves, slow down and fade.</summary>
    private static ParticleEmitterDefinition CreateHalos()
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Halos", Looping = true, Duration = 2f, MaxParticles = 16 };
        emitter.GetOrAddModule<RateModule>().Rate = 2f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(1.8f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        emitter.FindModule<ParticleModule>().UniformSize = true;
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(1.6f));
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(new Color(110, 200, 255));
        emitter.GetOrAddModule<MeshRotationModule>().AngularVelocity = Vector3Range.Constant(new Vector3(0f, 0f, 220f));
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.FadeIn();
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.FadeOut();
        emitter.GetOrAddModule<MeshRotationModule>().AngularVelocityOverLife = FloatCurve.FadeOut();
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        emitter.FindModule<DrawModule>().ModelAssetId = Halo;
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Additive;
        emitter.FindModule<DrawModule>().MeshAlignment = ParticleMeshAlignment.CameraPlane;
        return emitter;
    }

    /// <summary>Rain: thin quads that point where they fall and get longer with their speed.</summary>
    private static ParticleEmitterDefinition CreateRain()
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Rain", Looping = true, Duration = 2f, MaxParticles = 256 };
        emitter.GetOrAddModule<RateModule>().Rate = 170f;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Box;
        emitter.GetOrAddModule<ShapeModule>().Size = new Vector3(2.4f, 0f, 1.6f);
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(0.5f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = new Vector3Range(new Vector3(-0.9f, -6.5f, 0f), new Vector3(-0.7f, -5f, 0f));
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(new Vector2(0.03f, 0.05f));
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(new Color(170, 200, 235));
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(0.8f);
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.StretchedBillboard;
        emitter.FindModule<DrawModule>().TextureAssetId = SoftParticle;
        emitter.FindModule<DrawModule>().SpeedScale = 0.05f;
        return emitter;
    }

    /// <summary>Lines born on a sphere that rush to its centre, bright at the front and transparent at the back.</summary>
    private static ParticleEmitterDefinition CreateLines()
    {
        ParticleEmitterDefinition emitter = CreateSpark("Converging lines", new Color(150, 215, 255), 110f, 0.55f, 0.05f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        emitter.GetOrAddModule<ShapeModule>().Radius = 1.3f;
        emitter.Modules.Add(new RadialModule { Strength = new FloatRange(-2.6f, -2.2f) });
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.StretchedBillboard;
        emitter.FindModule<DrawModule>().SpeedScale = 0.2f;
        emitter.FindModule<DrawModule>().StretchBackColor = new Color(40, 80, 255, 0);
        return emitter;
    }

    /// <summary>Bright heads thrown up that fall back, each one with a tail that tapers, cools down and outlives it.</summary>
    private static ParticleEmitterDefinition CreateComets()
    {
        ParticleEmitterDefinition emitter = CreateSpark("Comets", new Color(255, 225, 170), 5f, 1.1f, 0.2f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Cone;
        emitter.GetOrAddModule<ShapeModule>().EmitFromShell = false;
        emitter.GetOrAddModule<ShapeModule>().AngleDegrees = 16f;
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(5f, 6.5f);
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0f, -9.81f, 0f);
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1f);

        var color = new ColorGradient();
        color.AddColorKey(0f, new Color(255, 200, 110), 3f);
        color.AddColorKey(1f, new Color(255, 60, 20));
        color.AddAlphaKey(0f, 1f);
        color.AddAlphaKey(1f, 0f);
        emitter.Modules.Add(new RibbonModule
        {
            LifetimeSeconds = 0.5f,
            MaxPoints = 40,
            Width = 0.12f,
            WidthOverTrail = FloatCurve.FadeOut(),
            ColorOverTrail = color,
            InheritParticleColor = false,
            DieWithParticle = false,
        });
        return emitter;
    }

    /// <summary>One point in orbit, not drawn, that leaves a vertical ribbon whose height goes down to nothing.</summary>
    private static ParticleEmitterDefinition CreateOrbitRibbon()
    {
        ParticleEmitterDefinition emitter = CreateSpark("Orbit ribbon", new Color(110, 200, 255), 0f, 4f, 0.1f);
        emitter.Duration = 4f;
        emitter.MaxParticles = 2;
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0f, CountMin = 1, CountMax = 1 });
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        emitter.GetOrAddModule<ShapeModule>().Radius = 1f;
        emitter.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(90f, 0f, 0f);
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1f);
        emitter.Modules.Add(new OrbitModule { Strength = FloatRange.Constant(260f) });
        emitter.Modules.Add(new RibbonModule
        {
            LifetimeSeconds = 1f,
            MaxPoints = 64,
            Width = 0.7f,
            WidthOverTrail = FloatCurve.FadeOut(),
            Alignment = RibbonAlignment.Axis,
            DieWithParticle = false,
            DrawParticle = false,
        });
        return emitter;
    }

    /// <summary>A jet in the axes of its emitter: the emitter turns, so the sparks already born bend with it.</summary>
    private static ParticleEmitterDefinition CreateJets()
    {
        ParticleEmitterDefinition emitter = CreateSpark("Jets", new Color(255, 190, 90), 110f, 1.1f, 0.14f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.04f;
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.Modules.Add(new DirectionalModule
        {
            Axis = Vector3.Right,
            Strength = new FloatRange(1.8f, 2.2f),
        });
        return emitter;
    }

    /// <summary>A wind of the world that rises over the life, on sparks born from an arc that turns with its emitter.</summary>
    private static ParticleEmitterDefinition CreateWind()
    {
        ParticleEmitterDefinition emitter = CreateSpark("Wind", new Color(130, 210, 255), 90f, 1.6f, 0.16f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.3f;
        emitter.GetOrAddModule<ShapeModule>().ArcDegrees = 200f;
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.Modules.Add(new DirectionalModule
        {
            Axis = new Vector3(1f, 0.6f, 0f),
            Space = ParticleSimulationSpace.World,
            Strength = FloatRange.Constant(2.4f),
            OverLifetime = FloatCurve.FadeIn(),
        });
        return emitter;
    }

    /// <summary>A fast particle whose ribbon has a point every sixth of a turn: too few for straight segments (ADR-0418).</summary>
    private static ParticleEmitterDefinition CreateFastArc(RibbonSmoothing smoothing)
    {
        ParticleEmitterDefinition emitter = CreateSpark("Fast arc", new Color(255, 190, 90), 0f, 4f, 0.2f);
        emitter.Duration = 4f;
        emitter.MaxParticles = 2;
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0f, CountMin = 1, CountMax = 1 });
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        emitter.GetOrAddModule<ShapeModule>().Radius = 1f;
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.Constant(1f);
        emitter.Modules.Add(new OrbitModule { Axis = Vector3.UnitZ, Strength = FloatRange.Constant(600f) });
        emitter.Modules.Add(new RibbonModule
        {
            LifetimeSeconds = 0.5f,
            MinVertexDistance = 0.95f,
            Width = 0.2f,
            WidthOverTrail = FloatCurve.FadeOut(),
            Smoothing = smoothing,
        });
        return emitter;
    }

    private static ParticleEmitterDefinition CreateDarkSmoke(string name)
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = name, Looping = true, Duration = 2f, MaxParticles = 64 };
        emitter.GetOrAddModule<RateModule>().Rate = 14f;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Cone;
        emitter.GetOrAddModule<ShapeModule>().AngleDegrees = 16f;
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(1.4f, 2f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(0.8f, 1.3f);
        emitter.FindModule<ParticleModule>().UniformSize = true;
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.6f), new Vector2(1f));
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(new Color(70, 56, 38, 255));
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.FadeOut();
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Subtractive;
        return emitter;
    }
}
