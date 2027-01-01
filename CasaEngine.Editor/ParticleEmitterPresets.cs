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
            Emission = new ParticleEmissionModule
            {
                RateOverTime = 12.0f,
            },
            Shape = new ParticleShapeModule
            {
                ShapeType = ParticleShapeType.Circle,
                Radius = 0.25f,
            },
            Initial = new ParticleInitialModule
            {
                Lifetime = new FloatRange(0.8f, 1.2f),
                Speed = new FloatRange(0.5f, 1.2f),
                Size = new Vector2Range(new Vector2(0.12f, 0.12f), new Vector2(0.24f, 0.24f)),
                StartColor = ColorGradient.White,
            },
        };
        var settings = new ParticleUpdateSettings(emitter);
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
            Emission = new ParticleEmissionModule
            {
                RateOverTime = 24.0f,
            },
            Shape = new ParticleShapeModule
            {
                ShapeType = ParticleShapeType.Circle,
                Radius = 0.28f,
                AngleDegrees = 18.0f,
            },
            Initial = new ParticleInitialModule
            {
                Lifetime = new FloatRange(0.55f, 0.95f),
                Speed = new FloatRange(0.8f, 1.65f),
                Rotation = new FloatRange(-0.4f, 0.4f),
                AngularVelocity = new FloatRange(-1.2f, 1.2f),
                Size = new Vector2Range(new Vector2(0.14f, 0.2f), new Vector2(0.28f, 0.42f)),
                StartColor = ColorGradient.White,
            },
            Renderer = new ParticleRendererModule
            {
                BlendMode = ParticleBlendMode.Additive,
                SortMode = ParticleSortMode.Distance,
                RenderQueue = 3050,
            },
        };
        var settings = new ParticleUpdateSettings(emitter);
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
            Emission = new ParticleEmissionModule(),
            Shape = new ParticleShapeModule
            {
                ShapeType = ParticleShapeType.Circle,
                Radius = 0.35f,
                AngleDegrees = 15.0f,
            },
            Initial = new ParticleInitialModule
            {
                Lifetime = new FloatRange(0.75f, 1.25f),
                Speed = new FloatRange(0.35f, 0.8f),
                Rotation = new FloatRange(-0.25f, 0.25f),
                AngularVelocity = new FloatRange(-0.4f, 0.4f),
                Size = new Vector2Range(new Vector2(0.15f, 0.15f), new Vector2(0.35f, 0.35f)),
                StartColor = ColorGradient.White,
            },
            Renderer = new ParticleRendererModule
            {
                BlendMode = ParticleBlendMode.Alpha,
                SortMode = ParticleSortMode.Distance,
                RenderQueue = 3000,
            },
        };
        var settings = new ParticleUpdateSettings(emitter);
        settings.Gravity = new Vector3(0.0f, -0.15f, 0.0f);
        settings.GravityScale = 0.2f;
        settings.Drag = 0.15f;
        settings.SizeOverLifetime = FloatCurve.EaseOut();
        settings.ColorOverLifetime = ColorGradient.Smoke();
        settings.VelocityOverLifetime = FloatCurve.FadeOut();
        emitter.Emission.Bursts.Add(new ParticleBurst
        {
            Time = 0.0f,
            CountMin = 12,
            CountMax = 18,
        });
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
            Emission = new ParticleEmissionModule(),
            Shape = new ParticleShapeModule
            {
                ShapeType = ParticleShapeType.Cone,
                Radius = 0.08f,
                AngleDegrees = 34.0f,
                EmitFromShell = true,
            },
            Initial = new ParticleInitialModule
            {
                Lifetime = new FloatRange(0.25f, 0.65f),
                Speed = new FloatRange(2.0f, 4.5f),
                Rotation = new FloatRange(-3.14f, 3.14f),
                AngularVelocity = new FloatRange(-2.0f, 2.0f),
                Size = new Vector2Range(new Vector2(0.035f, 0.035f), new Vector2(0.08f, 0.08f)),
                StartColor = ColorGradient.Spark(),
            },
            Renderer = new ParticleRendererModule
            {
                BlendMode = ParticleBlendMode.Additive,
                SortMode = ParticleSortMode.Distance,
                RenderQueue = 3100,
                Layer = 1,
            },
        };
        var settings = new ParticleUpdateSettings(emitter);
        settings.Gravity = new Vector3(0.0f, -9.8f, 0.0f);
        settings.GravityScale = 0.18f;
        settings.Drag = 0.08f;
        settings.SizeOverLifetime = FloatCurve.FadeOut();
        settings.AlphaOverLifetime = FloatCurve.FadeOut();
        settings.VelocityOverLifetime = FloatCurve.EaseOut();
        emitter.Emission.Bursts.Add(new ParticleBurst
        {
            Time = 0.0f,
            CountMin = 28,
            CountMax = 40,
        });
        return emitter;
    }
}
