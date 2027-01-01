using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The tracks of an <c>AnimateTransform</c> as the viewport handles edit them (ADR-0638). A track is never changed in place, so
/// a copy of the list is a snapshot of it. As <see cref="SetCutsceneActionTracksCommand"/>, an edit clears the format errors of
/// the tracks, which <see cref="Restore"/> brings back.
/// </summary>
public sealed class AnimateTransformTracksState : IViewportHandleState
{
    private readonly AnimateTransformCutsceneActionData _action;
    private readonly VisualEffectPropertyTrack[] _tracks;
    private readonly KeyValuePair<string, string>[] _formatErrors;

    private AnimateTransformTracksState(AnimateTransformCutsceneActionData action)
    {
        _action = action;
        _tracks = action.Tracks.ToArray();
        _formatErrors = action.FormatErrors.Where(error => SetCutsceneActionTracksCommand.IsOfTheTracks(error.Key)).ToArray();
    }

    public static AnimateTransformTracksState Capture(AnimateTransformCutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return new AnimateTransformTracksState(action);
    }

    /// <summary>Writes the tracks of an edit into the action.</summary>
    public static void Write(AnimateTransformCutsceneActionData action, IReadOnlyList<VisualEffectPropertyTrack> tracks)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(tracks);

        var copy = tracks.ToArray();
        action.Tracks.Clear();
        action.Tracks.AddRange(copy);
        foreach (string key in action.FormatErrors.Keys.Where(SetCutsceneActionTracksCommand.IsOfTheTracks).ToArray())
        {
            action.FormatErrors.Remove(key);
        }
    }

    public bool ContentEquals(IViewportHandleState other)
    {
        if (other is not AnimateTransformTracksState state || !ReferenceEquals(state._action, _action) || state._tracks.Length != _tracks.Length)
        {
            return false;
        }

        for (int index = 0; index < _tracks.Length; index++)
        {
            if (!AreSame(_tracks[index], state._tracks[index]))
            {
                return false;
            }
        }

        return true;
    }

    public void Restore()
    {
        Write(_action, _tracks);
        foreach (KeyValuePair<string, string> error in _formatErrors)
        {
            _action.FormatErrors[error.Key] = error.Value;
        }
    }

    // An edit of a value replaces the track: a value put back gives another track that holds the same keys.
    private static bool AreSame(VisualEffectPropertyTrack first, VisualEffectPropertyTrack second)
    {
        if (ReferenceEquals(first.Track, second.Track))
        {
            return first.Property == second.Property;
        }

        if (first.Property != second.Property || first.Track.KeyCount != second.Track.KeyCount)
        {
            return false;
        }

        for (int index = 0; index < first.Track.KeyCount; index++)
        {
            var a = first.Track.Keys[index];
            var b = second.Track.Keys[index];
            if (a.Time != b.Time || a.Value != b.Value || a.Interpolation != b.Interpolation)
            {
                return false;
            }
        }

        return true;
    }
}
