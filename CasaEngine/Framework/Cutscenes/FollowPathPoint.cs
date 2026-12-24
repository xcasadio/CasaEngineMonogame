using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>A point of a <see cref="FollowPathCutsceneActionData"/>: where the entity is, and when.</summary>
public sealed class FollowPathPoint
{
    /// <summary>
    /// Seconds since the start of the action at which the entity is on this point. Null when the file does not say, which the
    /// validator refuses; it is finite, not negative, and greater than the time of the point before it.
    /// </summary>
    public float? Time { get; set; }

    /// <summary>The position, in world coordinates. Null when the file does not say, which the validator refuses.</summary>
    public Vector3? Position { get; set; }

    /// <summary>
    /// The event raised through <see cref="CutsceneDirector.EventRaised"/> when the play clock reaches <see cref="Time"/>, or
    /// null for none. It is read and checked like an <c>Event</c> action.
    /// </summary>
    public EventCutsceneActionData Event { get; set; }

    /// <summary>What the loader found malformed in this point, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
