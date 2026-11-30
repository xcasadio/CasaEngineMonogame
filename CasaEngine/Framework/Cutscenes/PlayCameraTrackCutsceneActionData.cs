namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Starts the camera track of a named entity's CameraTrackComponent from its first picture and waits until the track has
/// ended (ADR-0163). The entity must carry a CameraTrackComponent. When the sequence stops before the end, the track is
/// stopped and the camera keeps the pose it has.
/// </summary>
public sealed class PlayCameraTrackCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.PlayCameraTrack;

    /// <summary>The entity's name. Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
