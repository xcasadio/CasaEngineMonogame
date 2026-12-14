namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Starts the camera track of a named entity's CameraTrackComponent from its first picture and returns at once
/// (ADR-0266). No end of the cutscene (stop, replacement, failure) touches the track: it runs to its end, or until the
/// component is stopped or the world is cleared. The entity must carry a CameraTrackComponent. With
/// <see cref="TrackName"/> the camera plays that catalogued track instead of its own (ADR-0326); the component holds it until
/// its next play, its stop, or the end of the component.
/// </summary>
public sealed class StartCameraTrackCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.StartCameraTrack;

    /// <summary>The entity's name. Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>
    /// The catalogued <c>cameratrack</c> the camera plays, by name or by id, instead of the track of its CameraTrackComponent
    /// (ADR-0326). Null plays the track of the component.
    /// </summary>
    public string TrackName { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
