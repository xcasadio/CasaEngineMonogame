using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor;

internal enum ParticleEffectPresetKind
{
    Default,
    FireLoop,
    SmokePuff,
    SparkBurst,
}

/// <summary>The emitters the editor creates for each particle effect preset.</summary>
internal static class ParticleEmitterPresets
{
    internal static ParticleEmitterDefinition Create(ParticleEffectPresetKind presetKind)
    {
        return presetKind switch
        {
            ParticleEffectPresetKind.FireLoop => CreateFireLoopEmitterPreset(),
            ParticleEffectPresetKind.SmokePuff => CreateSmokePuffEmitterPreset(),
            ParticleEffectPresetKind.SparkBurst => CreateSparkBurstEmitterPreset(),
            _ => CreateDefaultEmitterPreset(),
        };
    }

    private static ParticleEmitterDefinition CreateDefaultEmitterPreset()
    {
        var emitter = new ParticleEmitterDefinition
        {
            Name = "Emitter",
            Duration = 5.0f,
            Looping = true,
            SimulationSpace = ParticleSimulationSpace.World,
            MaxParticles = 256,
            Modules =
            {
                new RateModule { Rate = 12.0f },
                new ShapeModule
                {
                    ShapeType = ParticleShapeType.Circle,
                    Radius = 0.25f,
                },
            },
        };
        ParticleModule particle = emitter.FindModule<ParticleModule>();
        particle.Lifetime = new FloatRange(0.8f, 1.2f);
        particle.Speed = new FloatRange(0.5f, 1.2f);
        particle.Size = new Vector2Range(new Vector2(0.12f, 0.12f), new Vector2(0.24f, 0.24f));
        particle.StartColor = ColorGradient.White;
        var settings = new ParticleEmitterSettings(emitter);
        settings.Gravity = Vector3.Up;
        settings.GravityScale = 0.15f;
        settings.Drag = 0.1f;
        settings.ColorOverLifetime = ColorGradient.MagicBlue();
        return emitter;
    }

    private static ParticleEmitterDefinition CreateFireLoopEmitterPreset()
    {
        var emitter = new ParticleEmitterDefinition
        {
            Name = "Fire Loop",
            Duration = 1.2f,
            Looping = true,
            SimulationSpace = ParticleSimulationSpace.World,
            MaxParticles = 128,
            Renderer = new ParticleRendererModule
            {
                BlendMode = ParticleBlendMode.Additive,
                SortMode = ParticleSortMode.Distance,
                RenderQueue = 3050,
            },
            Modules =
            {
                new RateModule { Rate = 24.0f },
                new ShapeModule
                {
                    ShapeType = ParticleShapeType.Circle,
                    Radius = 0.28f,
                    AngleDegrees = 18.0f,
                },
            },
        };
        ParticleModule particle = emitter.FindModule<ParticleModule>();
        particle.Lifetime = new FloatRange(0.55f, 0.95f);
        particle.Speed = new FloatRange(0.8f, 1.65f);
        particle.Rotation = new FloatRange(-0.4f, 0.4f);
        particle.AngularVelocity = new FloatRange(-1.2f, 1.2f);
        particle.Size = new Vector2Range(new Vector2(0.14f, 0.2f), new Vector2(0.28f, 0.42f));
        particle.StartColor = ColorGradient.White;
        var settings = new ParticleEmitterSettings(emitter);
        settings.Gravity = new Vector3(0.0f, 1.6f, 0.0f);
        settings.GravityScale = 0.45f;
        settings.Drag = 0.2f;
        settings.SizeOverLifetime = FloatCurve.Pop();
        settings.ColorOverLifetime = ColorGradient.Fire();
        settings.VelocityOverLifetime = FloatCurve.FadeOut();
        return emitter;
    }

    private static ParticleEmitterDefinition CreateSmokePuffEmitterPreset()
    {
        var emitter = new ParticleEmitterDefinition
        {
            Name = "Smoke Puff",
            Duration = 1.25f,
            Looping = false,
            SimulationSpace = ParticleSimulationSpace.World,
            MaxParticles = 64,
            Renderer = new ParticleRendererModule
            {
                BlendMode = ParticleBlendMode.Alpha,
                SortMode = ParticleSortMode.Distance,
                RenderQueue = 3000,
            },
            Modules =
            {
                new RateModule(),
                new BurstsModule { Bursts = { new ParticleBurst { Time = 0.0f, CountMin = 12, CountMax = 18 } } },
                new ShapeModule
                {
                    ShapeType = ParticleShapeType.Circle,
                    Radius = 0.35f,
                    AngleDegrees = 15.0f,
                },
            },
        };
        ParticleModule particle = emitter.FindModule<ParticleModule>();
        particle.Lifetime = new FloatRange(0.75f, 1.25f);
        particle.Speed = new FloatRange(0.35f, 0.8f);
        particle.Rotation = new FloatRange(-0.25f, 0.25f);
        particle.AngularVelocity = new FloatRange(-0.4f, 0.4f);
        particle.Size = new Vector2Range(new Vector2(0.15f, 0.15f), new Vector2(0.35f, 0.35f));
        particle.StartColor = ColorGradient.White;
        var settings = new ParticleEmitterSettings(emitter);
        settings.Gravity = new Vector3(0.0f, -0.15f, 0.0f);
        settings.GravityScale = 0.2f;
        settings.Drag = 0.15f;
        settings.SizeOverLifetime = FloatCurve.EaseOut();
        settings.ColorOverLifetime = ColorGradient.Smoke();
        settings.VelocityOverLifetime = FloatCurve.FadeOut();
        return emitter;
    }

    private static ParticleEmitterDefinition CreateSparkBurstEmitterPreset()
    {
        var emitter = new ParticleEmitterDefinition
        {
            Name = "Spark Burst",
            Duration = 0.85f,
            Looping = false,
            SimulationSpace = ParticleSimulationSpace.World,
            MaxParticles = 96,
            Renderer = new ParticleRendererModule
            {
                BlendMode = ParticleBlendMode.Additive,
                SortMode = ParticleSortMode.Distance,
                RenderQueue = 3100,
                Layer = 1,
            },
            Modules =
            {
                new RateModule(),
                new BurstsModule { Bursts = { new ParticleBurst { Time = 0.0f, CountMin = 28, CountMax = 40 } } },
                new ShapeModule
                {
                    ShapeType = ParticleShapeType.Cone,
                    Radius = 0.08f,
                    AngleDegrees = 34.0f,
                    EmitFromShell = true,
                },
            },
        };
        ParticleModule particle = emitter.FindModule<ParticleModule>();
        particle.Lifetime = new FloatRange(0.25f, 0.65f);
        particle.Speed = new FloatRange(2.0f, 4.5f);
        particle.Rotation = new FloatRange(-3.14f, 3.14f);
        particle.AngularVelocity = new FloatRange(-2.0f, 2.0f);
        particle.Size = new Vector2Range(new Vector2(0.035f, 0.035f), new Vector2(0.08f, 0.08f));
        particle.StartColor = ColorGradient.Spark();
        var settings = new ParticleEmitterSettings(emitter);
        settings.Gravity = new Vector3(0.0f, -9.8f, 0.0f);
        settings.GravityScale = 0.18f;
        settings.Drag = 0.08f;
        settings.SizeOverLifetime = FloatCurve.FadeOut();
        settings.AlphaOverLifetime = FloatCurve.FadeOut();
        settings.VelocityOverLifetime = FloatCurve.EaseOut();
        return emitter;
    }
}
