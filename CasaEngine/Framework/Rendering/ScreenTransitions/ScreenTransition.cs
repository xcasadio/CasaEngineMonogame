using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.ScreenTransitions;

/// <summary>
/// A transition over the whole view, interface included, described by data (ADR-0405): a <see cref="BlockTransition"/>, a
/// <see cref="LineShakeTransition"/> or a <see cref="WindowTransition"/>. It holds no time: <see cref="ScreenTransitionService"/> shows it at a moment the game gives.
/// </summary>
public abstract record ScreenTransition
{
    private readonly float _seconds;

    private protected ScreenTransition()
    {
    }

    /// <summary>The length of the transition. From there on, its last state stays shown until the game clears it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive number.</exception>
    public required float Seconds
    {
        get => _seconds;
        init => _seconds = float.IsFinite(value) && value > 0f
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Seconds), value, "The length of a transition is a positive number of seconds.");
    }

    /// <summary>The opaque colour behind the pieces of the image, or outside the window, at the start.</summary>
    public Color BackdropFrom { get; init; } = Color.Black;

    /// <summary>The same colour after <see cref="BackdropSeconds"/>.</summary>
    public Color BackdropTo { get; init; } = Color.Black;

    /// <summary>How long the backdrop takes from one colour to the other; null for the length of the transition.</summary>
    public float? BackdropSeconds { get; init; }

    /// <summary>
    /// True when the transition is drawn from the image kept by <see cref="FrozenFrames.FrozenFrameService"/>; the screen effect veil then colours the transition. False when it frames the live view: the veil then colours the view only.
    /// </summary>
    public abstract bool NeedsImage { get; }

    /// <summary>The colour of the backdrop at a moment of the transition.</summary>
    public Color GetBackdrop(float elapsedSeconds)
    {
        var color = Color.Lerp(BackdropFrom, BackdropTo, Math.Clamp(elapsedSeconds / (BackdropSeconds ?? Seconds), 0f, 1f));
        color.A = byte.MaxValue;
        return color;
    }

    /// <summary>The part of the transition that has passed, from 0 to 1.</summary>
    public float GetProgress(float elapsedSeconds) => Math.Clamp(elapsedSeconds / Seconds, 0f, 1f);
}

/// <summary>
/// The kept image is cut into equal blocks that leave one after the other and uncover the backdrop. At the end, only the backdrop is left.
/// </summary>
public sealed record BlockTransition : ScreenTransition
{
    private readonly int _columns;
    private readonly int _rows;

    /// <summary>The number of blocks in a row of the view.</summary>
    public required int Columns
    {
        get => _columns;
        init => _columns = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(Columns), value, "The image is cut into one column at least.");
    }

    /// <summary>The number of blocks in a column of the view.</summary>
    public required int Rows
    {
        get => _rows;
        init => _rows = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(Rows), value, "The image is cut into one row at least.");
    }

    /// <summary>How each block leaves.</summary>
    public required BlockMotion Motion { get; init; }

    /// <summary>Which blocks leave first.</summary>
    public BlockOrder Order { get; init; }

    /// <summary>The time between the departures of the first and of the last block, from the <see cref="Order"/> alone.</summary>
    public float StartSpreadSeconds { get; init; }

    /// <summary>A random delay of each block, from 0 to this value, added to the order.</summary>
    public float StartJitterSeconds { get; init; }

    /// <summary>How long the marks that a moving block leaves behind take to fade into the backdrop; 0 for no mark.</summary>
    public float TrailSeconds { get; init; }

    /// <inheritdoc/>
    public override bool NeedsImage => true;
}

/// <summary>Which blocks of a <see cref="BlockTransition"/> leave first.</summary>
public enum BlockOrder
{
    /// <summary>From the centre of the view to its corners, faster and faster: the delay follows the square of the distance.</summary>
    CentreFirst,

    /// <summary>From the corners of the view to its centre, at a steady pace.</summary>
    EdgesFirst,
}

/// <summary>How a block of a <see cref="BlockTransition"/> leaves the view.</summary>
public abstract record BlockMotion
{
    private protected BlockMotion()
    {
    }
}

/// <summary>The block flies to one point of the view. It shrinks to nothing on the way: its edges are cut, its picture keeps its scale.</summary>
public sealed record GatherMotion : BlockMotion
{
    /// <summary>The point, from (0, 0) at the top left of the view to (1, 1) at the bottom right.</summary>
    public Vector2 Target { get; init; } = new(0.5f, 0.5f);

    /// <summary>The time of the flight is drawn between these two values for each block.</summary>
    public required float MinSeconds { get; init; }

    /// <inheritdoc cref="MinSeconds"/>
    public required float MaxSeconds { get; init; }

    /// <summary>How far a block may stray on its way: 0 for a straight line, 1 when it bends towards any point of the view.</summary>
    public float Scatter { get; init; }
}

/// <summary>The block jumps up a little, then falls out of the view. It keeps its size.</summary>
public sealed record FallMotion : BlockMotion
{
    /// <summary>The acceleration of the fall, in heights of the view per second per second.</summary>
    public required float Gravity { get; init; }

    /// <summary>The speed of the jump is drawn between these two values for each block, in heights of the view per second.</summary>
    public float MinJumpSpeed { get; init; }

    /// <inheritdoc cref="MinJumpSpeed"/>
    public float MaxJumpSpeed { get; init; }

    /// <summary>The sideways speed of each block is drawn between minus and plus this value, in widths of the view per second.</summary>
    public float MaxSideSpeed { get; init; }
}

/// <summary>
/// The lines of the kept image shake sideways, more and more. The image itself stays under them, so a shifted line leaves no gap.
/// </summary>
public sealed record LineShakeTransition : ScreenTransition
{
    private readonly int _lines;

    /// <summary>The number of lines in the height of the view.</summary>
    public required int Lines
    {
        get => _lines;
        init => _lines = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(Lines), value, "The image has one line at least.");
    }

    /// <summary>The widest shift at the end of the transition, as a part of the width of the view. It grows from 0.</summary>
    public required float MaxShift { get; init; }

    /// <summary>How many times per second each line takes a new shift.</summary>
    public required float ShakesPerSecond { get; init; }

    /// <inheritdoc/>
    public override bool NeedsImage => true;
}

/// <summary>The live view is seen through a rectangle that keeps the proportions and the centre of the view; the backdrop hides the rest.</summary>
public sealed record WindowTransition : ScreenTransition
{
    /// <summary>The size of the rectangle at the start, from 0 (nothing is seen) to 1 (the whole view).</summary>
    public required float FromSize { get; init; }

    /// <summary>Its size at the end.</summary>
    public required float ToSize { get; init; }

    /// <inheritdoc/>
    public override bool NeedsImage => false;
}
