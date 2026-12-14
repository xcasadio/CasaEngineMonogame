namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Starts the camera track of a named entity's CameraTrackComponent from its first picture and waits until the track has
/// ended (ADR-0266). The entity must carry a CameraTrackComponent. When the sequence stops before the end, the track is
/// stopped and the camera keeps the pose it has. With <see cref="FollowName"/> each key's position becomes an offset, in world
/// axes, added to the current position of the followed entity's root or of <see cref="Bone"/> (ADR-0320). With
/// <see cref="TrackName"/> the camera plays that catalogued track instead of its own (ADR-0326).
/// </summary>
public sealed class PlayCameraTrackCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.PlayCameraTrack;

    /// <summary>The entity's name. Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>
    /// The catalogued <c>cameratrack</c> the camera plays for this play, by name or by id, instead of the track of its
    /// CameraTrackComponent (ADR-0326). Null plays the track of the component.
    /// </summary>
    public string TrackName { get; set; }

    /// <summary>
    /// The entity the camera follows while the track plays, by name or by <c>$role</c> (ADR-0302), or null to play the track as it is.
    /// The camera must not be that entity (ADR-0320).
    /// </summary>
    public string FollowName { get; set; }

    /// <summary>
    /// A bone of the followed entity: the camera follows the origin of that joint instead of the entity's root. Null follows the root.
    /// The bone is looked up in the mesh PlayClip would use, as for PlaySound (ADR-0317, ADR-0320). Needs <see cref="FollowName"/>.
    /// </summary>
    public string Bone { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
