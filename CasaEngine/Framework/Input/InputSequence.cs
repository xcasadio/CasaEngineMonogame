namespace CasaEngine.Framework.Input;

/// <summary>What the player has to do in an <see cref="InputSequenceStep"/>.</summary>
public enum InputSequenceStepKind
{
    /// <summary>Press an action once.</summary>
    Press,

    /// <summary>Press an action several times in a given time.</summary>
    RepeatedPress,

    /// <summary>Turn the four direction actions by a given angle in a given time.</summary>
    Rotation,
}

/// <summary>The sense of a rotation of the directions: clockwise goes up, right, down, left.</summary>
public enum InputRotationSense
{
    Clockwise,
    CounterClockwise,
}

/// <summary>
/// One step of an <see cref="InputSequence"/>. Times are in seconds. A null value is a value the file does not give; the
/// rules on what a step needs are those of <see cref="InputSequenceValidator"/>.
/// </summary>
public sealed record InputSequenceStep
{
    public InputSequenceStepKind Kind { get; init; }

    /// <summary>The name of the action to press. Null for a rotation.</summary>
    public string Action { get; init; }

    /// <summary>The longest time since the step before. Null for the first step.</summary>
    public float? Within { get; init; }

    /// <summary>The number of presses of a repeated press.</summary>
    public int? Count { get; init; }

    /// <summary>The longest time from the first to the last press of a repeated press, or of the turns of a rotation.</summary>
    public float? Duration { get; init; }

    public InputRotationSense Sense { get; init; }

    /// <summary>The smallest angle of a rotation, a multiple of 45.</summary>
    public int? Degrees { get; init; }

    public static InputSequenceStep Press(string action, float? within = null)
        => new() { Kind = InputSequenceStepKind.Press, Action = action, Within = within };

    public static InputSequenceStep Repeat(string action, int count, float duration)
        => new() { Kind = InputSequenceStepKind.RepeatedPress, Action = action, Count = count, Duration = duration };

    public static InputSequenceStep Rotate(InputRotationSense sense, int degrees, float duration)
        => new() { Kind = InputSequenceStepKind.Rotation, Sense = sense, Degrees = degrees, Duration = duration };
}

/// <summary>
/// A named list of steps a player does in order: a double tap, directions then a button, a rotation, repeated presses. It is
/// declared in a <see cref="ButtonsMapping"/> and read like an action. Its steps name actions, not keys, so it follows the
/// buttons the player chose. Immutable: to change one, replace it in <see cref="ButtonsMapping.Sequences"/>.
/// </summary>
public sealed record InputSequence(string Name, IReadOnlyList<InputSequenceStep> Steps);

/// <summary>The actions of the four directions, which rotations read.</summary>
public sealed record InputDirections(string Up, string Down, string Left, string Right);
