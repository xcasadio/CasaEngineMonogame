using CasaEngine.Editor;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Xunit;

namespace CasaEngine.Tests.Particles;

public class ParticleEmitterPresetsTests
{
    public static TheoryData<int> Presets => new()
    {
        (int)ParticleEffectPresetKind.Default,
        (int)ParticleEffectPresetKind.FireLoop,
        (int)ParticleEffectPresetKind.SmokePuff,
        (int)ParticleEffectPresetKind.SparkBurst,
    };

    [Theory]
    [MemberData(nameof(Presets))]
    public void Preset_StartColorIsNotTransparentAtBirth(int preset)
    {
        ParticleEmitterDefinition definition = ParticleEmitterPresets.Create((ParticleEffectPresetKind)preset);

        Assert.True(definition.FindModule<ParticleModule>().StartColor.Evaluate(0.0f).A > 0);
    }

    [Theory]
    [MemberData(nameof(Presets))]
    public void Preset_ParticleIsVisibleAtMidLife(int preset)
    {
        ParticleEmitterDefinition definition = ParticleEmitterPresets.Create((ParticleEffectPresetKind)preset);
        var runtime = new ParticleEmitterRuntime(definition);
        Assert.Equal(1, runtime.Emit(1));
        int index = runtime.AliveParticleIndices[0];

        runtime.Update(runtime.GetParticle(index).Lifetime * 0.5f);

        Assert.True(runtime.GetParticle(index).Alpha > 0.0f);
    }
}
