namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Makes an entity follow a <c>.transformtrack</c> asset (ADR-0478): its keys of position, rotation and scale, in seconds. Only
/// the channels of the track are written. The values are the local pose of the root of the entity, or with
/// <see cref="RelativeToName"/> a pose in the frame of another entity, read at each update. Another track started on the same
/// entity replaces this one. A stopped play leaves the entity where it is.
/// </summary>
public sealed class PlayTransformTrackCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.PlayTransformTrack;

    /// <summary>The entity's name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The track, by the id or the name of a catalogued <c>.transformtrack</c>. Null when the file does not say, which the validator refuses.</summary>
    public string TrackName { get; set; }

    /// <summary>
    /// The entity, or <c>$role</c>, whose position and rotation the position and rotation of the track are relative to. Its scale
    /// is ignored. Empty (default) for the local pose of the entity.
    /// </summary>
    public string RelativeToName { get; set; }

    /// <summary>
    /// What the action waits for (default <see cref="PlayClipWait.End"/>). With <see cref="PlayClipWait.None"/> the track goes on
    /// with the play, and stops with it.
    /// </summary>
    public PlayClipWait Wait { get; set; } = PlayClipWait.End;

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
