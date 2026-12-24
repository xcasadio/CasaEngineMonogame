using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The sounds a play of a <see cref="CutsceneDirector"/> holds (ADR-0419): the ones its <c>PlaySound</c> actions named or
/// bound to the play (ADR-0479). They end
/// with the play, or before it when their entity leaves the world. Kept and reused by the director: nothing is allocated once
/// the list has grown to the most sounds held at once.
/// </summary>
internal sealed class CutsceneHeldSounds
{
    /// <summary>The fade of every stop that asks for none: too short to be heard as a fade, long enough not to click.</summary>
    internal const float ShortFadeSeconds = 0.01f;

    private readonly World _world;
    private readonly List<HeldSound> _sounds = [];

    public CutsceneHeldSounds(World world)
    {
        _world = world;
    }

    /// <summary>The voices held now, the ones that fade out included.</summary>
    public int Count => _sounds.Count;

    /// <summary>
    /// Holds a voice that just started. The service that started it is kept with it, because the one of the game or of the
    /// effect host may change during the play. <paramref name="entity"/> is the entity the sound is played at, or null.
    /// </summary>
    /// <param name="name">The name later actions use, or null for a sound that only ends with the play.</param>
    /// <param name="volumeScale">The volume of the voice for a cutscene volume of 1.</param>
    public void Add(AudioService audioService, AudioVoiceHandle voice, string name, Entity entity, float volumeScale = 1f)
    {
        _sounds.Add(new HeldSound(audioService, voice, name, entity, volumeScale, false));
    }

    /// <summary>
    /// Holds every voice in pause, or lets them go. A state, not a change: the director gives the one of the moment again and
    /// again, and a voice something else pauses stays silent (<see cref="AudioService.SetHeldByOwner"/>).
    /// </summary>
    public void SetPaused(bool isPaused)
    {
        for (int index = 0; index < _sounds.Count; index++)
        {
            _sounds[index].AudioService.SetHeldByOwner(_sounds[index].Voice, isPaused);
        }
    }

    /// <summary>
    /// Forgets the voices that ended and stops the ones whose entity left the world. The director calls it at each step or
    /// update, so that a short sound a <c>Repeat</c> starts again and again does not grow the list.
    /// </summary>
    public void Refresh()
    {
        int kept = 0;
        for (int index = 0; index < _sounds.Count; index++)
        {
            HeldSound sound = _sounds[index];
            if (!sound.AudioService.IsAlive(sound.Voice))
            {
                continue;
            }

            if (sound.Entity != null && !CutsceneActionCoroutineFactory.IsEntityInWorld(_world, sound.Entity))
            {
                StopVoice(sound, 0f);
                continue;
            }

            _sounds[kept++] = sound;
        }

        _sounds.RemoveRange(kept, _sounds.Count - kept);
    }

    /// <summary>Ramps the volume of the voices of that name, from the one they have reached. A voice that fades out to its stop goes on stopping.</summary>
    public void Fade(string name, float targetVolume, float seconds)
    {
        for (int index = 0; index < _sounds.Count; index++)
        {
            HeldSound sound = _sounds[index];
            if (!sound.IsStopping && string.Equals(sound.Name, name, StringComparison.Ordinal))
            {
                sound.AudioService.FadeVoice(sound.Voice, targetVolume * sound.VolumeScale, seconds);
            }
        }
    }

    /// <summary>
    /// Stops the voices of that name, with a fade. A voice that already fades out takes the new fade, from the volume reached.
    /// </summary>
    public void Stop(string name, float fadeOutSeconds)
    {
        for (int index = 0; index < _sounds.Count; index++)
        {
            HeldSound sound = _sounds[index];
            if (string.Equals(sound.Name, name, StringComparison.Ordinal))
            {
                StopVoice(sound, fadeOutSeconds);
                _sounds[index] = sound with { IsStopping = true };
            }
        }
    }

    /// <summary>
    /// Stops every voice at the end of the play. A play that completed lets the fades already asked finish; an interrupted one
    /// cuts them short.
    /// </summary>
    public void StopAll(bool letFadesFinish)
    {
        for (int index = 0; index < _sounds.Count; index++)
        {
            HeldSound sound = _sounds[index];
            if (!letFadesFinish || !sound.IsStopping)
            {
                StopVoice(sound, 0f);
            }
        }

        _sounds.Clear();
    }

    /// <summary>The only way a held voice is stopped: with a fade, never shorter than the short one. A silent voice, paused or ended, stops at once.</summary>
    private static void StopVoice(in HeldSound sound, float fadeOutSeconds)
    {
        if (sound.AudioService.IsPlaying(sound.Voice))
        {
            sound.AudioService.StopWithFade(sound.Voice, Math.Max(fadeOutSeconds, ShortFadeSeconds));
        }
        else
        {
            sound.AudioService.Stop(sound.Voice);
        }
    }

    /// <param name="IsStopping">True once a stop was asked: the voice fades out.</param>
    private readonly record struct HeldSound(AudioService AudioService, AudioVoiceHandle Voice, string Name, Entity Entity, float VolumeScale, bool IsStopping);
}
