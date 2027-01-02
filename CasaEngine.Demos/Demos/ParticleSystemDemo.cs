using System;
using System.Collections.Generic;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Builds four particle effects in code and plays them: a looping fire, a one-shot spark burst, a one-shot smoke
/// puff and a dust trail left by an entity that runs along the front of the scene. An effect is data (a
/// <see cref="ParticleEffectAsset"/> holding emitter definitions); an entity plays it through a
/// <see cref="ParticleSystemComponent"/>.
/// <para/>
/// Types to look at: <see cref="ParticleEmitterDefinition"/> (emission, shape, initial values, simulation and renderer
/// modules), <see cref="FloatCurve"/> and <see cref="ColorGradient"/> (values over a particle's lifetime) and
/// <see cref="ParticleBlendMode"/>. The dust trail uses the arc and orientation of a circle shape, a start velocity added
/// per axis, a damping per axis and a uniform start size (ADR-0356). The same data can be authored in the editor and loaded
/// from a file; here it is built in code so everything is visible in one place.
/// </summary>
public sealed class ParticleSystemDemo : Demo
{
    // Longer than the one-shot effects' durations (0.8 s for the sparks, 1.25 s for the smoke), so each has ended
    // when Update restarts it.
    private const float BurstIntervalSeconds = 1.35f;
    // The entity of the dust trail runs from x = -3 to x = 3 in 3 s, in front of the three other effects.
    private const float DustRunStartX = -3.0f;
    private const float DustRunEndX = 3.0f;
    private const float DustRunSeconds = 3.0f;
    private const float DustRunZ = 1.3f;
    // Id of the soft round sprite in the demo's asset catalogue (Textures\soft_particle.texture in AssetInfos.json).
    private static readonly Guid SoftParticleTextureAssetId = new("2af8c1e7-8d4e-4a87-b146-8b84d888fff2");
    private ParticleSystemComponent? _sparkBurst;
    private ParticleSystemComponent? _smokePuff;
    private ParticleSystemComponent? _dustTrail;
    private float _burstTimer;
    private float _runTimer;

    public override string Title => "Particle system demo";

    public override string Description =>
        "The CPU particle system: a looping additive fire, recurring spark bursts, alpha-blended smoke " +
        "puffs and a dust trail behind a running emitter, drawn as sorted billboards.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Three emitters, three blend setups: additive fire and sparks, alpha smoke.",
        "The billboards always face the camera: orbit around the fire to see it.",
        "The dust trail: puffs leave on a horizontal arc behind the moving emitter, rise, slow down sideways only, and stay square.",
    };

    public override string DocumentationPath => "docs/engine/particle-system-features.md";

    public override void Initialize(CasaEngineGame game)
    {
        var world = game.GameManager.CurrentWorld;

        // A dark ground so the additive effects stand out. Then three entities, one effect each, side by side. Only the
        // spark and smoke components are kept: Update restarts them, while the fire loops by itself.
        AddGround(game);
        AddParticleEntity(world, "Fire Loop", new Vector3(0.0f, 0.1f, 0.0f), CreateFireLoop(), playOnStart: true, out _);
        AddParticleEntity(world, "Spark Burst", new Vector3(-2.4f, 0.35f, 0.0f), CreateSparkBurst(), playOnStart: true, out _sparkBurst);
        AddParticleEntity(world, "Smoke Puff", new Vector3(2.4f, 0.35f, 0.0f), CreateSmokePuff(), playOnStart: true, out _smokePuff);
        AddParticleEntity(world, "Dust Trail", new Vector3(DustRunStartX, 0.05f, DustRunZ), CreateDustTrail(), playOnStart: true, out _dustTrail);
        // Start the timer full so the first Update restarts the bursts at once instead of waiting a whole interval.
        _burstTimer = BurstIntervalSeconds;
    }

    // The base Demo creates a camera posed by an orbit component. The view is close to the fire; orbit to see
    // that the particles are billboards.
    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0.0f, 1.8f, 4.6f), new Vector3(0.0f, 0.65f, 0.0f));
    }

    // The two one-shot effects play once and stop, so Update restarts them on a timer; Restart(clearParticles: true)
    // drops the particles still alive so every burst starts clean.
    public override void Update(GameTime gameTime)
    {
        UpdateRunner((float)gameTime.ElapsedGameTime.TotalSeconds);

        _burstTimer += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_burstTimer < BurstIntervalSeconds)
        {
            return;
        }

        _burstTimer = 0.0f;
        _sparkBurst?.Restart(clearParticles: true);
        _smokePuff?.Restart(clearParticles: true);
    }

    public override void Clean()
    {
        _sparkBurst = null;
        _smokePuff = null;
        _dustTrail = null;
        _burstTimer = 0.0f;
        _runTimer = 0.0f;
    }

    // The entity of the dust trail runs along +X in front of the scene and starts again at the left. The effect is in world
    // space, so each puff stays where it was born and the puffs make a trail.
    private void UpdateRunner(float elapsedSeconds)
    {
        if (_dustTrail == null)
        {
            return;
        }

        _runTimer = (_runTimer + elapsedSeconds) % DustRunSeconds;
        float x = MathHelper.Lerp(DustRunStartX, DustRunEndX, _runTimer / DustRunSeconds);
        _dustTrail.LocalPosition = new Vector3(x, 0.05f, DustRunZ);
    }

    private static void AddGround(CasaEngineGame game)
    {
        // A plain lit box with no specular, so the ground does not compete with the particles.
        var entity = new Entity { Name = "particle demo ground" };
        var meshComponent = new StaticModelComponent();
        entity.RootComponent = meshComponent;
        meshComponent.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(8.0f, 0.08f, 4.5f));
        meshComponent.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
        meshComponent.StaticModel.Meshes[0].Material = new LitDiffuseMaterial
        {
            DiffuseColor = new Color(42, 48, 58),
            AmbientColor = new Vector3(0.2f, 0.22f, 0.25f),
            SpecularColor = Vector3.Zero,
        };
        meshComponent.LocalPosition = new Vector3(0.0f, -0.08f, 0.0f);
        game.GameManager.CurrentWorld.AddEntity(entity);
    }

    private static void AddParticleEntity(
        CasaEngine.Framework.Scene.World.World world,
        string name,
        Vector3 position,
        ParticleEffectAsset asset,
        bool playOnStart,
        out ParticleSystemComponent component)
    {
        // The component is the entity's root, so LocalPosition places the emitter. Each emitter loops as the asset says, and
        // PlayOnStart is read by SetParticleEffectAsset, so it is assigned before.
        var entity = new Entity { Name = name };
        component = new ParticleSystemComponent
        {
            PlayOnStart = playOnStart,
            SimulateInEditor = true,
        };
        entity.RootComponent = component;
        component.LocalPosition = position;
        component.SetParticleEffectAsset(asset);
        world.AddEntity(entity);
    }

    internal static ParticleEffectAsset CreateFireLoop()
    {
        // The fire: a looping emitter with a steady rate. Emission decides when particles appear, Shape where and in which
        // direction, Initial their starting values (each a random range), Simulation how they change, Renderer how they
        // are drawn.
        var asset = new ParticleEffectAsset { Name = "FireLoop_Minimal" };
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Name = "Fire Loop",
            Duration = 1.2f,
            Looping = true,
            MaxParticles = 128,
        };

        emitter.GetOrAddModule<RateModule>().Rate = 23.0f;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Point;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.28f;
        emitter.GetOrAddModule<ShapeModule>().AngleDegrees = 18.0f;
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(0.55f, 0.95f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(0.8f, 1.75f);
        emitter.FindModule<ParticleModule>().Rotation = new FloatRange(-0.4f, 0.4f);
        emitter.FindModule<ParticleModule>().AngularVelocity = new FloatRange(-1.2f, 1.2f);
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.14f, 0.2f), new Vector2(0.28f, 0.42f));
        emitter.FindModule<ParticleModule>().StartColor = CreateFireLoopStartColor();
        // World space: a particle's position is transformed by the entity's world matrix when it is born and simulated in
        // world coordinates afterwards, so it does not follow the entity. Each frame the velocity gains Gravity times
        // GravityScale; here that is upward (positive Y), which makes the flames rise.
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0.0f, 1.6f, 0.0f) * 0.45f;
        emitter.GetOrAddModule<DragModule>().Drag = 0.2f;
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = CreateFireLoopSizeOverLifetime();
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = CreateFireLoopAlphaOverLifetime();
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = CreateFireLoopVelocityOverLifetime();
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = CreateFireLoopColorOverLifetime();
        // Additive blending adds the colour to what is behind it, which suits light. Sorting by distance orders the quads
        // of this effect from far to near. RenderQueue orders the emitters of one effect only: two effects are drawn from the
        // farthest to the nearest, each as one object, and ParticleSystemComponent.DrawOrder comes before that distance (ADR-0590).
        emitter.FindModule<DrawModule>().TextureAssetId = SoftParticleTextureAssetId;
        emitter.GetOrAddModule<FlipbookModule>().FrameOverLifetime = CreateFireLoopFrameOverLifetime();
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Additive;
        emitter.FindModule<DrawModule>().SortMode = ParticleSortMode.Distance;
        emitter.FindModule<DrawModule>().RenderQueue = 3050;
        asset.Emitters.Add(emitter);
        return asset;
    }

    // The helpers below build the fire's curves and gradients. Each key is (position along the particle's life from 0 to
    // 1, value).
    private static ColorGradient CreateFireLoopStartColor()
    {
        var gradient = new ColorGradient();
        gradient.AddColorKey(0.0f, new Color(255, 215, 59));
        gradient.AddAlphaKey(0.0f, 0.9f);
        gradient.AddAlphaKey(1.0f, 0.0f);
        return gradient;
    }

    private static FloatCurve CreateFireLoopSizeOverLifetime()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, 0.55f);
        curve.AddKey(0.35f, 1.15f);
        curve.AddKey(1.0f, 0.39999998f);
        return curve;
    }

    private static FloatCurve CreateFireLoopAlphaOverLifetime()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, -0.05f);
        curve.AddKey(0.12f, 1.0f);
        curve.AddKey(1.0f, -0.05f);
        return curve;
    }

    private static FloatCurve CreateFireLoopVelocityOverLifetime()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, 0.95f);
        curve.AddKey(1.0f, 0.3f);
        return curve;
    }

    private static ColorGradient CreateFireLoopColorOverLifetime()
    {
        var gradient = new ColorGradient();
        gradient.AddColorKey(0.0f, Color.White);
        gradient.AddColorKey(0.38f, new Color(255, 128, 24));
        gradient.AddColorKey(0.72f, new Color(214, 32, 32));
        gradient.AddColorKey(1.0f, new Color(84, 75, 73));
        gradient.AddAlphaKey(0.0f, 1.0f);
        gradient.AddAlphaKey(1.0f, 0.0f);
        return gradient;
    }

    private static FloatCurve CreateFireLoopFrameOverLifetime()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, 0.0f);
        curve.AddKey(1.0f, -0.05f);
        return curve;
    }

    internal static ParticleEffectAsset CreateSparkBurst()
    {
        // The sparks: a non-looping emitter with one burst at time 0 (28 to 40 particles) instead of a rate. Update
        // restarts it to fire the burst again.
        var asset = new ParticleEffectAsset { Name = "Demo_SparkBurst" };
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Name = "Spark Burst",
            Duration = 0.8f,
            Looping = false,
            MaxParticles = 96,
        };

        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 28, CountMax = 40 });
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Cone;
        emitter.GetOrAddModule<ShapeModule>().AngleDegrees = 38.0f;
        emitter.GetOrAddModule<ShapeModule>().EmitFromShell = true;
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(0.25f, 0.65f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(2.0f, 4.5f);
        emitter.FindModule<ParticleModule>().Rotation = new FloatRange(-MathHelper.Pi, MathHelper.Pi);
        emitter.FindModule<ParticleModule>().AngularVelocity = new FloatRange(-2.0f, 2.0f);
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.04f), new Vector2(0.09f));
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.White;
        // Gravity points down here (negative Y), reduced by GravityScale, so the sparks are pulled down gently. Queue 3100
        // is the highest of the three effects, so the sparks are drawn last.
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0.0f, -9.8f, 0.0f) * 0.18f;
        emitter.GetOrAddModule<DragModule>().Drag = 0.08f;
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.FadeOut();
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Fire();
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(0.7f);
        emitter.FindModule<DrawModule>().TextureAssetId = SoftParticleTextureAssetId;
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Additive;
        emitter.FindModule<DrawModule>().SortMode = ParticleSortMode.Distance;
        emitter.FindModule<DrawModule>().RenderQueue = 3100;
        emitter.FindModule<DrawModule>().Layer = 1;
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static ParticleEffectAsset CreateDustTrail()
    {
        // The dust trail: a looping emitter whose puffs leave from one point. The shape is a circle of radius 0 and an arc of
        // 140 degrees, turned flat by RotationDegrees (pitch 90) and aimed behind an emitter that runs toward +X (yaw 180, roll -70
        // to centre the arc); DirectionFromAngle makes each puff leave along its own angle, which a zero radius could not do.
        // VelocityAdd draws the rise on its own, Damping slows the puffs on X and Z only (the rise keeps its speed), and
        // UniformSize draws one size for both axes so every quad is a square. All of them are off by default.
        var asset = new ParticleEffectAsset { Name = "DustTrail_Minimal" };
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Name = "Dust Trail",
            Duration = 1.0f,
            Looping = true,
            MaxParticles = 96,
        };

        emitter.GetOrAddModule<RateModule>().Rate = 16.0f;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Circle;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.0f;
        emitter.GetOrAddModule<ShapeModule>().ArcDegrees = 140.0f;
        emitter.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(90.0f, 180.0f, -70.0f);
        emitter.GetOrAddModule<ShapeModule>().DirectionFromAngle = true;
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(0.5f, 0.8f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(1.5f, 3.0f);
        emitter.FindModule<ParticleModule>().Rotation = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().AngularVelocity = FloatRange.Constant(0.0f);
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.2f, 0.2f), new Vector2(0.45f, 0.45f));
        emitter.FindModule<ParticleModule>().UniformSize = true;
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = new Vector3Range(new Vector3(0.0f, 0.6f, 0.0f), new Vector3(0.0f, 1.0f, 0.0f));
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(new Color(176, 156, 128, 204));
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.GetOrAddModule<DampingModule>().Damping = new Vector3(3.0f, 0.0f, 3.0f);
        var size = new FloatCurve();
        size.AddKey(0.0f, 0.5f);
        size.AddKey(1.0f, 1.4f);
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = size;
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.FadeOut();
        emitter.FindModule<DrawModule>().TextureAssetId = SoftParticleTextureAssetId;
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Alpha;
        emitter.FindModule<DrawModule>().SortMode = ParticleSortMode.Distance;
        emitter.FindModule<DrawModule>().RenderQueue = 3000;
        asset.Emitters.Add(emitter);
        return asset;
    }

    private static ParticleEffectAsset CreateSmokePuff()
    {
        // The smoke: also a one-shot burst, but with ParticleBlendMode.Alpha (the other two are additive), and it rises
        // slowly under a small upward gravity.
        var asset = new ParticleEffectAsset { Name = "Demo_SmokePuff" };
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Name = "Smoke Puff",
            Duration = 1.25f,
            Looping = false,
            MaxParticles = 64,
        };

        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0.0f, CountMin = 12, CountMax = 18 });
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Cone;
        emitter.GetOrAddModule<ShapeModule>().AngleDegrees = 22.0f;
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(0.75f, 1.35f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(0.35f, 0.9f);
        emitter.FindModule<ParticleModule>().Rotation = new FloatRange(-0.4f, 0.4f);
        emitter.FindModule<ParticleModule>().AngularVelocity = new FloatRange(-0.45f, 0.45f);
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.18f), new Vector2(0.42f));
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.White;
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0.0f, 0.55f, 0.0f) * 0.3f;
        emitter.GetOrAddModule<DragModule>().Drag = 0.25f;
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.Pulse();
        emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = ColorGradient.Smoke();
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(0.45f);
        emitter.FindModule<DrawModule>().TextureAssetId = SoftParticleTextureAssetId;
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Alpha;
        emitter.FindModule<DrawModule>().SortMode = ParticleSortMode.Distance;
        emitter.FindModule<DrawModule>().RenderQueue = 3000;
        asset.Emitters.Add(emitter);
        return asset;
    }
}