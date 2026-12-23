using CasaEngine.Framework.Audio;

namespace CasaEngine.Framework.UserSettings;

/// <summary>
/// The parts of the engine a declared setting may drive with its <c>engine_target</c> (ADR-0396). The list is closed: a
/// declaration cannot reach anything else. Each target names the values it accepts.
/// </summary>
internal sealed class UserSettingTargets
{
    /// <summary><see cref="AudioService.OutputMode"/>: <c>stereo</c> or <c>mono</c>.</summary>
    public const string AudioOutputModeTarget = "audio.output_mode";

    private const string Stereo = "stereo";
    private const string Mono = "mono";

    private static readonly string[] AudioOutputModes = { Stereo, Mono };

    private readonly AudioService _audio;

    /// <param name="audio">Null when the game has no audio.</param>
    public UserSettingTargets(AudioService audio) => _audio = audio;

    /// <exception cref="ArgumentException">The target does not exist, or does not accept one of the values.</exception>
    public static void Check(string target, IReadOnlyList<string> values)
    {
        if (target != AudioOutputModeTarget)
        {
            throw new ArgumentException($"unknown engine target '{target}' (expected '{AudioOutputModeTarget}').");
        }

        foreach (string value in values)
        {
            if (Array.IndexOf(AudioOutputModes, value) < 0)
            {
                throw new ArgumentException(
                    $"the engine target '{target}' does not accept the value '{value}' (accepted: {string.Join(", ", AudioOutputModes)}).");
            }
        }
    }

    /// <summary>Gives a target checked by <see cref="Check"/> its value.</summary>
    public void Apply(string target, string value)
    {
        if (target == AudioOutputModeTarget && _audio != null)
        {
            _audio.OutputMode = value == Mono ? AudioOutputMode.Mono : AudioOutputMode.Stereo;
        }
    }
}
