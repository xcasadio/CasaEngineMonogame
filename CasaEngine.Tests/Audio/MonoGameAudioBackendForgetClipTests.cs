using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using Microsoft.Xna.Framework.Audio;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// Before a sound is freed, <see cref="MonoGameAudioBackend.ForgetClip"/> disposes the idle instances the voice slots
/// kept for it, and leaves every other slot as it is (ADR-0634).
/// </summary>
public class MonoGameAudioBackendForgetClipTests
{
    // No SoundEffect and no SoundEffectInstance is constructed: either would open the audio device.
    [Fact]
    public void ForgetClip_DisposesOnlyTheIdleInstancesOfThatSound()
    {
        var forgotten = NewClip();
        var other = NewClip();
        var backend = new MonoGameAudioBackend(voiceCapacity: 3);
        var slots = Slots(backend);
        var idle = Fill(slots, 0, forgotten, inUse: false);
        var ofAnotherSound = Fill(slots, 1, other, inUse: false);
        var inUse = Fill(slots, 2, forgotten, inUse: true);

        backend.ForgetClip(forgotten);

        Assert.True(idle.IsDisposed);
        Assert.Null(Field(slots, 0, "Instance"));
        Assert.Null(Field(slots, 0, "Clip"));
        Assert.False(ofAnotherSound.IsDisposed);
        Assert.Same(other, Field(slots, 1, "Clip"));
        Assert.False(inUse.IsDisposed);
        Assert.Same(forgotten, Field(slots, 2, "Clip"));
    }

    [Fact]
    public void ForgetClip_OfAPcmSound_DisposesTheInstancesOfTheEffectBuiltFromIt()
    {
        var built = NewClip();
        var pcm = new PcmAudioClip(new short[4], 22050, 1) { BackendResource = built };
        var backend = new MonoGameAudioBackend(voiceCapacity: 1);
        var slots = Slots(backend);
        var idle = Fill(slots, 0, built, inUse: false);

        backend.ForgetClip(pcm);

        Assert.True(idle.IsDisposed);
        Assert.Null(Field(slots, 0, "Clip"));
    }

    private static MonoGameAudioClip NewClip()
    {
        var effect = (SoundEffect)RuntimeHelpers.GetUninitializedObject(typeof(SoundEffect));
        GC.SuppressFinalize(effect);
        return new MonoGameAudioClip(effect);
    }

    private static Array Slots(MonoGameAudioBackend backend)
    {
        return (Array)typeof(MonoGameAudioBackend)
            .GetField("_slots", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(backend)!;
    }

    private static SoundEffectInstance Fill(Array slots, int index, MonoGameAudioClip clip, bool inUse)
    {
        var instance = (SoundEffectInstance)RuntimeHelpers.GetUninitializedObject(typeof(SoundEffectInstance));
        GC.SuppressFinalize(instance);
        var slot = slots.GetValue(index)!;
        slot.GetType().GetField("Instance")!.SetValue(slot, instance);
        slot.GetType().GetField("Clip")!.SetValue(slot, clip);
        slot.GetType().GetField("InUse")!.SetValue(slot, inUse);
        return instance;
    }

    private static object? Field(Array slots, int index, string name)
    {
        var slot = slots.GetValue(index)!;
        return slot.GetType().GetField(name)!.GetValue(slot);
    }
}
