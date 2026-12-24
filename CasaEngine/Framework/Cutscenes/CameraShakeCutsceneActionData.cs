using CasaEngine.Framework.Scene.CameraShakes;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Shakes the view of the camera of an entity (ADR-0417 D3) for <see cref="Seconds"/> of the play clock. The transform of the
/// camera is not written, so the shake goes on top of a track, of a shot or of the game, and the view comes back exactly. Several
/// shakes add up. The end of the play, whatever its cause, removes its shakes. The law is that of
/// <see cref="CameraShakeSettings"/>.
/// </summary>
public sealed class CameraShakeCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.CameraShake;

    /// <summary>The entity that has the perspective camera, a name or a <c>$role</c>.</summary>
    public string EntityName { get; set; }

    /// <summary>Seconds of the play clock the shake lasts, above 0.</summary>
    public float Seconds { get; set; }

    /// <summary>The largest offset on each axis of the camera (right, up, back), in metres.</summary>
    public Vector3 PositionAmplitude { get; set; }

    /// <summary>The largest turn about each axis of the camera (pitch, yaw, roll), in degrees.</summary>
    public Vector3 RotationAmplitudeDegrees { get; set; }

    /// <summary>Cycles per second, above 0.</summary>
    public float Frequency { get; set; }

    /// <summary>The movement that is repeated; a noise by default.</summary>
    public CameraShakeWaveform Waveform { get; set; }

    /// <summary>Chooses the noise.</summary>
    public int Seed { get; set; }

    /// <summary>Seconds the shake takes to reach its full strength.</summary>
    public float FadeInSeconds { get; set; }

    /// <summary>The strength is halved every that many seconds. Null, which the file may leave out, does not damp.</summary>
    public float? HalfLifeSeconds { get; set; }

    /// <summary>The last seconds of the shake, over which its strength goes down to 0.</summary>
    public float FadeOutSeconds { get; set; }

    /// <summary>True (default): the sequence waits for the end of the shake. False: it goes on at once.</summary>
    public bool Wait { get; set; } = true;

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();

    /// <summary>The settings of the shake to start.</summary>
    public CameraShakeSettings ToSettings() => new()
    {
        Seconds = Seconds,
        PositionAmplitude = PositionAmplitude,
        RotationAmplitudeDegrees = RotationAmplitudeDegrees,
        Frequency = Frequency,
        Waveform = Waveform,
        Seed = Seed,
        FadeInSeconds = FadeInSeconds,
        HalfLifeSeconds = HalfLifeSeconds,
        FadeOutSeconds = FadeOutSeconds,
    };
}
