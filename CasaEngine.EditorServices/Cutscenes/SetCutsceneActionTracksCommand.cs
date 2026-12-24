using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Replaces the keyed tracks of an <c>AnimateTransform</c> action (ADR-0437) in one history entry. The tracks of a list are never
/// changed in place (<see cref="Effects.EffectTrackEditing"/>), so the old and the new lists are copies of the references. As for the
/// other properties, an edit clears the format errors of the field, which undoing restores.
/// </summary>
public sealed class SetCutsceneActionTracksCommand : IEditorCommand
{
    private const string TracksKey = "tracks";

    private readonly AnimateTransformCutsceneActionData _action;
    private readonly VisualEffectPropertyTrack[] _oldTracks;
    private readonly VisualEffectPropertyTrack[] _newTracks;
    private readonly KeyValuePair<string, string>[] _oldFormatErrors;

    public SetCutsceneActionTracksCommand(AnimateTransformCutsceneActionData action, IEnumerable<VisualEffectPropertyTrack> tracks, string description)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(tracks);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        _action = action;
        _oldTracks = action.Tracks.ToArray();
        _newTracks = tracks.ToArray();
        _oldFormatErrors = action.FormatErrors.Where(error => IsOfTheTracks(error.Key)).ToArray();
        Description = description;
    }

    public string Description { get; }

    /// <summary>True for the format error of the tracks as a whole (<c>tracks</c>) or of a part of them (<c>tracks.scale.keys[0].t</c>).</summary>
    public static bool IsOfTheTracks(string formatErrorKey)
    {
        ArgumentNullException.ThrowIfNull(formatErrorKey);
        return formatErrorKey == TracksKey || formatErrorKey.StartsWith(TracksKey + ".", StringComparison.Ordinal);
    }

    public void Execute()
    {
        Write(_newTracks);
        foreach (KeyValuePair<string, string> error in _oldFormatErrors)
        {
            _action.FormatErrors.Remove(error.Key);
        }
    }

    public void Undo()
    {
        Write(_oldTracks);
        foreach (KeyValuePair<string, string> error in _oldFormatErrors)
        {
            _action.FormatErrors[error.Key] = error.Value;
        }
    }

    private void Write(VisualEffectPropertyTrack[] tracks)
    {
        _action.Tracks.Clear();
        _action.Tracks.AddRange(tracks);
    }
}
