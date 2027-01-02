namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Moves an entity along a list of points, each reached at its own time in seconds of the play clock since the start of the
/// action. The entity is resolved when the action starts, by name or by <c>$role</c>. Between two points the position is
/// linear; before the time of the first point the entity is on the first point, after the time of the last one on the last
/// point, and the final position is exact. A point can raise an event through <see cref="CutsceneDirector.EventRaised"/>
/// when the play clock reaches its time. The action holds its sequence until <see cref="Seconds"/>, or the time of the last
/// point when it is not given.
/// </summary>
public sealed class FollowPathCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.FollowPath;

    /// <summary>The entity that moves: its name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The points of the path, in the order of their times. The validator refuses an empty list.</summary>
    public List<FollowPathPoint> Points { get; } = new();

    /// <summary>
    /// Seconds of the play clock the action lasts; null (default) lasts until the time of the last point. When given it is at
    /// least that time, which the validator checks.
    /// </summary>
    public float? Seconds { get; set; }

    /// <summary>How the entity turns along the path; null reads as <see cref="FollowPathOrientation.None"/>.</summary>
    public FollowPathOrientation? Orient { get; set; }

    /// <summary>
    /// With <see cref="FollowPathOrientation.Path"/>, degrees added to the turn about the vertical axis, counter-clockwise seen
    /// from above (right-hand rule), as for <c>FaceEntity</c>. Null reads as 0.
    /// </summary>
    public float? YawOffsetDegrees { get; set; }

    /// <summary>The shape of the trajectory between the points; <see cref="FollowPathShape.Linear"/> (default) is not written.</summary>
    public FollowPathShape Shape { get; set; }

    /// <summary>The ends of the path that start or finish at rest; <see cref="FollowPathEase.None"/> (default) is not written.</summary>
    public FollowPathEase Ease { get; set; }

    /// <summary>
    /// With <see cref="FollowPathOrientation.Path"/>, the seconds over which the entity turns from one direction to the next,
    /// centred on the change; 0 (default, not written) follows the direction of the trajectory at every instant. Finite and not
    /// negative, which the validator checks.
    /// </summary>
    public float TurnSeconds { get; set; }

    /// <summary>
    /// What the loader found malformed, by JSON key: a key left out stays null and is not listed here.
    /// The validator reports these.
    /// </summary>
    public Dictionary<string, string> FormatErrors { get; } = new();

    /// <summary>The duration of the action: <see cref="Seconds"/>, or the time of the last point, or 0 without points.</summary>
    public float GetDurationSeconds()
    {
        if (Seconds is { } seconds)
        {
            return seconds;
        }

        return Points.Count > 0 ? Points[Points.Count - 1].Time.GetValueOrDefault() : 0f;
    }
}

/// <summary>How a <see cref="FollowPathCutsceneActionData"/> turns the entity it moves.</summary>
public enum FollowPathOrientation
{
    /// <summary>The orientation is not touched.</summary>
    None,

    /// <summary>The entity faces the horizontal direction of the segment it is on, plus the yaw offset.</summary>
    Path,
}

/// <summary>The shape of the trajectory of a <see cref="FollowPathCutsceneActionData"/> (ADR-0638).</summary>
public enum FollowPathShape
{
    /// <summary>A straight line from each point to the next.</summary>
    Linear,

    /// <summary>A curve through all the points, with no angle between two segments.</summary>
    Smooth,
}

/// <summary>The ends of a <see cref="FollowPathCutsceneActionData"/> where the speed starts or finishes at zero (ADR-0638).</summary>
public enum FollowPathEase
{
    None,

    /// <summary>The path starts at rest.</summary>
    In,

    /// <summary>The path finishes at rest.</summary>
    Out,

    /// <summary>The path starts and finishes at rest.</summary>
    InOut,
}
