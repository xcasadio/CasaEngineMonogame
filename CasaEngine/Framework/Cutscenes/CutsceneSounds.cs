using CasaEngine.Framework.Audio;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The sounds the running play of a director can still act on (ADR-0425): those a PlaySound action named, and those that end with
/// the play. Each keeps the service that started it: the preview of the editor changes services while a sound plays.
/// </summary>
internal sealed class CutsceneSounds
{
    private readonly List<Entry> _entries = [];

    /// <param name="name">The name later actions use, or null for a sound that only ends with the play.</param>
    /// <param name="volumeScale">The volume of the voice for a cutscene volume of 1.</param>
    public void Add(string name, AudioService service, AudioVoiceHandle voice, float volumeScale, bool endsWithPlay)
    {
        for (int index = _entries.Count - 1; index >= 0; index--)
        {
            Entry entry = _entries[index];
            if (!entry.Service.IsAlive(entry.Voice))
            {
                _entries.RemoveAt(index);
            }
            else if (name != null && string.Equals(entry.Name, name, StringComparison.Ordinal))
            {
                Forget(index);
            }
        }

        _entries.Add(new Entry(name, service, voice, volumeScale, endsWithPlay));
    }

    /// <summary>Ramps the volume of a sound, from the one it has reached. An unknown name or a voice that is over is ignored.</summary>
    public void Fade(string name, float targetVolume, float seconds)
    {
        int index = Find(name);
        if (index >= 0)
        {
            Entry entry = _entries[index];
            entry.Service.FadeVoice(entry.Voice, targetVolume * entry.VolumeScale, seconds);
        }
    }

    /// <summary>Stops a sound, with a fade out when <paramref name="seconds"/> is above 0. Its name then designates nothing.</summary>
    public void Stop(string name, float seconds)
    {
        int index = Find(name);
        if (index >= 0)
        {
            Entry entry = _entries[index];
            entry.Service.StopWithFade(entry.Voice, seconds);
            Forget(index);
        }
    }

    /// <summary>The play is over: the sounds bound to it stop, and no name designates a sound any more.</summary>
    public void EndPlay()
    {
        for (int index = 0; index < _entries.Count; index++)
        {
            Entry entry = _entries[index];
            if (entry.EndsWithPlay)
            {
                entry.Service.Stop(entry.Voice);
            }
        }

        _entries.Clear();
    }

    private int Find(string name)
    {
        for (int index = 0; index < _entries.Count; index++)
        {
            if (string.Equals(_entries[index].Name, name, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    // Takes the name away. The voice is still to stop with the play when it is bound to it.
    private void Forget(int index)
    {
        Entry entry = _entries[index];
        if (entry.EndsWithPlay)
        {
            _entries[index] = entry with { Name = null };
        }
        else
        {
            _entries.RemoveAt(index);
        }
    }

    private readonly record struct Entry(string Name, AudioService Service, AudioVoiceHandle Voice, float VolumeScale, bool EndsWithPlay);
}
