using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// How one point (eye or focus) of a camera shot goes from its current value to its new value: a curve and its parameters.
/// Which fields count depends on <see cref="Curve"/>: <see cref="Seconds"/> for linear and ease, <see cref="HalfLifeSeconds"/>
/// and <see cref="Tolerance"/> for damp.
/// </summary>
public sealed class CameraShotTransitionData
{
    /// <summary>The transition law. <see cref="CameraShotCurve.Cut"/> (default) takes the new value at once.</summary>
    public CameraShotCurve Curve { get; set; } = CameraShotCurve.Cut;

    /// <summary>Seconds of the clock the linear and ease laws last. Zero or more.</summary>
    public float Seconds { get; set; }

    /// <summary>Seconds in which the damped law halves the remaining gap. Greater than zero for damp.</summary>
    public float HalfLifeSeconds { get; set; }

    /// <summary>The gap under which a damped point lands exactly on its target.</summary>
    public float Tolerance { get; set; } = CameraShotBlend.DefaultTolerance;
}

/// <summary>
/// One point of a camera shot (the eye or the focus): an anchor and a transition. The anchor has exactly one source:
/// <see cref="Position"/> (fixed), <see cref="Target"/> (an entity or a <c>$role</c>, optionally a <see cref="Bone"/> of it) or
/// <see cref="Targets"/> (the centre of the roots of several entities), plus an <see cref="Offset"/> in world axes. The
/// play parameters named by <see cref="OffsetScaleParameters"/>, <see cref="OffsetTurnParameter"/> and
/// <see cref="OffsetAddParameters"/> adjust the offset for the entities the game binds to the roles, in that order: multiply
/// axis by axis, turn about the world up axis, add.
/// </summary>
public sealed class CameraShotPointData
{
    /// <summary>A fixed position of the world, or null when the anchor follows entities.</summary>
    public Vector3? Position { get; set; }

    /// <summary>The entity the anchor reads, by name or <c>$role</c>, or null.</summary>
    public string Target { get; set; }

    /// <summary>A bone of <see cref="Target"/>: the anchor reads the origin of that joint instead of the root. Needs <see cref="Target"/>.</summary>
    public string Bone { get; set; }

    /// <summary>The entities whose root positions are averaged, by name or <c>$role</c>. Empty when not used.</summary>
    public List<string> Targets { get; } = new();

    /// <summary>The offset added to the source, in world axes and meters. Zero by default.</summary>
    public Vector3 Offset { get; set; }

    /// <summary>True (default) reads the source at every step; false reads it once when the shot starts.</summary>
    public bool Follow { get; set; } = true;

    /// <summary>Three play parameter names (x, y, z) that multiply the offset axis by axis. Empty when not used.</summary>
    public List<string> OffsetScaleParameters { get; } = new();

    /// <summary>One play parameter name: degrees that turn the offset about the world up axis. Null when not used.</summary>
    public string OffsetTurnParameter { get; set; }

    /// <summary>Three play parameter names (x, y, z) that are added to the offset. Empty when not used.</summary>
    public List<string> OffsetAddParameters { get; } = new();

    /// <summary>The transition from the current value of the point to the new one.</summary>
    public CameraShotTransitionData Transition { get; } = new();

    /// <summary>What the loader found malformed in this point, by key of the point, with the message. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}

/// <summary>
/// Poses the eye and the focus (the point looked at) of the camera of a named entity (ADR-0328). Each of <see cref="Eye"/>
/// and <see cref="Focus"/> is optional: a point that is absent keeps its live value. At least one must be present.
/// </summary>
public sealed class CameraShotCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.CameraShot;

    /// <summary>The camera entity's name or <c>$role</c>. Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The eye (camera position), or null to keep it.</summary>
    public CameraShotPointData Eye { get; set; }

    /// <summary>The focus (point looked at), or null to keep it.</summary>
    public CameraShotPointData Focus { get; set; }

    /// <summary>True (default): the action ends when the longest transition ends. False: it ends at once.</summary>
    public bool Wait { get; set; } = true;

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
