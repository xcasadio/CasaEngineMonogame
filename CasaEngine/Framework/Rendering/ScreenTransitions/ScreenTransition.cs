using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.ScreenTransitions;

/// <summary>
/// A transition over the whole view, interface included, described by data (ADR-0456): a <see cref="BlockTransition"/>, a
/// <see cref="LineShakeTransition"/>, a <see cref="LineStretchTransition"/> or a <see cref="WindowTransition"/>. It holds no time: <see cref="ScreenTransitionService"/> shows it at a moment the game gives.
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

    /// <summary>Checks the values that depend on each other; <see cref="ScreenTransitionService.Show"/> calls it for each new transition.</summary>
    /// <exception cref="ArgumentException">A part of the transition would last longer than the transition, or a value has no effect.</exception>
    internal virtual void Validate()
    {
    }

    private protected static float NotNegative(float value, string name) => float.IsFinite(value) && value >= 0f
        ? value
        : throw new ArgumentOutOfRangeException(name, value, "A delay is zero or a positive number of seconds.");

    private protected void RequireRoomFor(float seconds, string what)
    {
        // The lengths are sums of decimal numbers: a hair too long is not an error.
        if (seconds > Seconds + 0.001f)
        {
            throw new ArgumentException($"{what} takes {seconds} s, but the transition lasts {Seconds} s.");
        }
    }
}

/// <summary>
/// The kept image is cut into equal blocks that leave one after the other and uncover the backdrop. At the end, only the backdrop is left.
/// </summary>
public sealed record BlockTransition : ScreenTransition
{
    private readonly int _columns;
    private readonly int _rows;
    private readonly float _startDelaySeconds;
    private readonly float _columnSpreadSeconds;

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

    /// <summary>How long the whole image stays before the first block leaves.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or is not a number.</exception>
    public float StartDelaySeconds
    {
        get => _startDelaySeconds;
        init => _startDelaySeconds = NotNegative(value, nameof(StartDelaySeconds));
    }

    /// <summary>For <see cref="BlockOrder.AlternatingColumns"/>: how much later the column at the centre starts than the columns at the sides.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative or is not a number.</exception>
    public float ColumnSpreadSeconds
    {
        get => _columnSpreadSeconds;
        init => _columnSpreadSeconds = NotNegative(value, nameof(ColumnSpreadSeconds));
    }

    /// <summary>
    /// The time between the departures of the first and of the last block, from the <see cref="Order"/> alone. For <see cref="BlockOrder.AlternatingColumns"/>, those of one column.
    /// </summary>
    public float StartSpreadSeconds { get; init; }

    /// <summary>A random delay of each block, from 0 to this value, added to the order.</summary>
    public float StartJitterSeconds { get; init; }

    /// <summary>How long the marks that a moving block leaves behind take to fade into the backdrop; 0 for no mark.</summary>
    public float TrailSeconds { get; init; }

    /// <inheritdoc/>
    public override bool NeedsImage => true;

    /// <inheritdoc/>
    internal override void Validate()
    {
        if (ColumnSpreadSeconds > 0f && Order != BlockOrder.AlternatingColumns)
        {
            throw new ArgumentException($"{nameof(ColumnSpreadSeconds)} belongs to {nameof(BlockOrder)}.{nameof(BlockOrder.AlternatingColumns)}, not to {Order}.");
        }

        // A flight that runs over is only cut at the end, as it always was; a delay or a shrinking that does not fit is a mistake.
        if (StartDelaySeconds > 0f || Order == BlockOrder.AlternatingColumns || Motion is ShrinkMotion)
        {
            var last = StartDelaySeconds + ColumnSpreadSeconds + StartSpreadSeconds + StartJitterSeconds;
            RequireRoomFor(last + (Motion is ShrinkMotion shrink ? shrink.Seconds : 0f), "The departure of the last block");
        }
    }
}

/// <summary>Which blocks of a <see cref="BlockTransition"/> leave first.</summary>
public enum BlockOrder
{
    /// <summary>From the centre of the view to its corners, faster and faster: the delay follows the square of the distance.</summary>
    CentreFirst,

    /// <summary>From the corners of the view to its centre, at a steady pace.</summary>
    EdgesFirst,

    /// <summary>
    /// Column by column, from both sides of the view to its centre. In a column the blocks leave one after the other: from the bottom up in the first one, from the top down in the next one, and so on.
    /// </summary>
    AlternatingColumns,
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

/// <summary>The block stays in its place and shrinks to its own centre until nothing is left: its edges are cut, its picture keeps its scale.</summary>
public sealed record ShrinkMotion : BlockMotion
{
    private readonly float _seconds;

    /// <summary>How long a block takes to disappear.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive number.</exception>
    public required float Seconds
    {
        get => _seconds;
        init => _seconds = float.IsFinite(value) && value > 0f
            ? value
            : throw new ArgumentOutOfRangeException(nameof(Seconds), value, "A block shrinks in a positive number of seconds.");
    }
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

/// <summary>
/// The kept image is stretched downwards: a front climbs from the bottom of the view to its top at a steady pace, and everything under it repeats the line of the front. At the end, the first line fills the view.
/// </summary>
public sealed record LineStretchTransition : ScreenTransition
{
    private readonly int _lines;
    private readonly float? _stretchSeconds;

    /// <summary>The number of lines in the height of the view: the steps of the front.</summary>
    public required int Lines
    {
        get => _lines;
        init => _lines = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(Lines), value, "The image has one line at least.");
    }

    /// <summary>How long the front takes to reach the top; null for the length of the transition.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive number.</exception>
    public float? StretchSeconds
    {
        get => _stretchSeconds;
        init => _stretchSeconds = value is null || (float.IsFinite(value.Value) && value > 0f)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(StretchSeconds), value, "The front climbs in a positive number of seconds.");
    }

    /// <inheritdoc/>
    public override bool NeedsImage => true;

    /// <inheritdoc/>
    internal override void Validate() => RequireRoomFor(StretchSeconds ?? Seconds, "The climb of the front");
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
