using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using Microsoft.Xna.Framework.Audio;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// An error that is neither of the two refusals <see cref="MonoGameAudioBackend.Play"/> handles still gives the
/// voice slot back, or enough of those errors would leave no voice at all.
/// </summary>
public class MonoGameAudioBackendPlayErrorTests
{
    // No SoundEffect and no SoundEffectInstance is constructed: either would open the audio device.
    [Fact]
    public void Play_ThatThrows_GivesTheVoiceBack()
    {
        var effect = (SoundEffect)RuntimeHelpers.GetUninitializedObject(typeof(SoundEffect));
        GC.SuppressFinalize(effect);
        var clip = new MonoGameAudioClip(effect);
        var backend = new MonoGameAudioBackend(voiceCapacity: 2)
        {
            StartInstance = static _ => throw new InvalidOperationException("playback failed"),
        };

        for (var i = 0; i < backend.VoiceCapacity + 1; i++)
        {
            PreloadTheSlots(backend, clip);

            Assert.Throws<InvalidOperationException>(() => backend.Play(clip, AudioVoiceParameters.Default));
        }

        Assert.Equal(backend.VoiceCapacity, backend.FreeVoiceCount);
        Assert.Equal(0, backend.ActiveVoiceCount);
        Assert.True(backend.IsAvailable);
    }

    // A slot keeps the instance it last used for a clip: giving it one that was never constructed keeps Play from
    // creating one, which would open the audio device.
    private static void PreloadTheSlots(MonoGameAudioBackend backend, MonoGameAudioClip clip)
    {
        var slots = (Array)typeof(MonoGameAudioBackend)
            .GetField("_slots", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(backend)!;
        var idle = (SoundEffectInstance)RuntimeHelpers.GetUninitializedObject(typeof(SoundEffectInstance));
        GC.SuppressFinalize(idle);

        foreach (var slot in slots)
        {
            slot.GetType().GetField("Instance")!.SetValue(slot, idle);
            slot.GetType().GetField("Clip")!.SetValue(slot, clip);
        }
    }
}
