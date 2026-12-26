using CasaEngine.Framework.Effects;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The rules of the play parameters of a cutscene (ADR-0303): named numbers that the game gives to
/// <c>CutsceneDirector.Play(asset, roles, parameters)</c> and that an action reads by name, like
/// <c>MoveRelative.stop_distance_add</c>. An asset does not declare them: the actions that name one are the declaration, and
/// a play that does not supply a named parameter is invalid.
/// </summary>
public static class CutscenePlayParameters
{
    /// <summary>
    /// A parameter name is not empty and made of ASCII letters, digits, <c>-</c> and <c>_</c>: the rule of the role names
    /// (<see cref="CutsceneRoles.IsValidName"/>), so that the two kinds of names read the same way in a file.
    /// </summary>
    public static bool IsValidName(string parameterName)
        => CutsceneRoles.IsValidName(parameterName);

    /// <summary>
    /// The name of the play parameter the action reads, or null when the action reads none (or names none, an empty name
    /// meaning none).
    /// </summary>
    public static string GetParameterReference(CutsceneActionData action)
    {
        string name = action switch
        {
            MoveRelativeCutsceneActionData moveRelative => moveRelative.StopDistanceAddParameter,
            PlayClipCutsceneActionData playClip => playClip.StartSecondsAddParameter,
            _ => null,
        };

        return string.IsNullOrEmpty(name) ? null : name;
    }

    /// <summary>The names of the play parameters the tracks of an <c>AnimateTransform</c> read (<c>scale_by</c>), none for another action.</summary>
    public static IEnumerable<string> GetTrackParameterReferences(CutsceneActionData action)
    {
        if (action is AnimateTransformCutsceneActionData animateTransform)
        {
            foreach (VisualEffectPropertyTrack track in animateTransform.Tracks)
            {
                if (!string.IsNullOrEmpty(track.Track.ScaleByParameter))
                {
                    yield return track.Track.ScaleByParameter;
                }
            }
        }
    }
}
