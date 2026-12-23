using CasaEngine.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.Input;

/// <summary>How an <see cref="AxisDeadZone"/> measures the position of a stick.</summary>
public enum AxisDeadZoneShape
{
    /// <summary>The axis alone: its absolute value is rescaled, its sign kept.</summary>
    Axial,

    /// <summary>The whole stick: its length is rescaled, its direction kept, and the component of the axis returned.</summary>
    Radial,
}

/// <summary>
/// The continuous dead zone of a gamepad axis (ADR-0342): below <see cref="Lower"/> the value is 0, above
/// <see cref="Upper"/> it is 1, and in between it is rescaled from 0 to 1. It applies to the raw value of the axis, read
/// with no dead zone of MonoGame (<see cref="Engine.Input.GamePad.RawState"/>), before the inversion and the press
/// threshold of the entry. Immutable; every computation is pure and does not allocate.
/// </summary>
public sealed class AxisDeadZone
{
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="shape"/> is not defined, or the thresholds do not satisfy <c>0 &lt;= lower &lt; upper &lt;= 1</c>.
    /// </exception>
    public AxisDeadZone(AxisDeadZoneShape shape, float lower, float upper)
    {
        if (!Enum.IsDefined(shape))
        {
            throw new ArgumentOutOfRangeException(nameof(shape), shape, "The shape of an axis dead zone is Axial or Radial.");
        }

        if (!AreValidThresholds(lower, upper))
        {
            throw new ArgumentOutOfRangeException(nameof(lower), lower, $"An axis dead zone needs 0 <= lower < upper <= 1, but lower is {lower} and upper is {upper}.");
        }

        Shape = shape;
        Lower = lower;
        Upper = upper;
    }

    public AxisDeadZoneShape Shape { get; }

    /// <summary>The value below which the axis reads 0, from 0 (included) to <see cref="Upper"/> (excluded).</summary>
    public float Lower { get; }

    /// <summary>The value above which the axis reads 1, above <see cref="Lower"/> and at most 1.</summary>
    public float Upper { get; }

    /// <summary>True when <c>0 &lt;= lower &lt; upper &lt;= 1</c>; false for NaN.</summary>
    public static bool AreValidThresholds(float lower, float upper)
        => lower >= 0f && lower < upper && upper <= 1f;

    /// <summary>
    /// True when the dead zone can apply to <paramref name="axis"/> with <paramref name="shape"/>: a stick axis takes either
    /// shape, <see cref="AnalogAxis.Triggers"/> only <see cref="AxisDeadZoneShape.Axial"/>, a mouse axis none.
    /// </summary>
    public static bool Accepts(AnalogAxis axis, AxisDeadZoneShape shape)
        => axis switch
        {
            AnalogAxis.LeftStickX or AnalogAxis.LeftStickY or AnalogAxis.RightStickX or AnalogAxis.RightStickY => true,
            AnalogAxis.Triggers => shape == AxisDeadZoneShape.Axial,
            _ => false,
        };

    /// <summary>The magnitude rescaled: 0 up to <see cref="Lower"/>, 1 from <see cref="Upper"/>, linear in between.</summary>
    public float Rescale(float magnitude)
        => MathHelper.Clamp((magnitude - Lower) / (Upper - Lower), 0f, 1f);

    /// <summary>One axis on its own: <c>sign(v) * saturate((|v| - lower) / (upper - lower))</c>.</summary>
    public float ApplyAxial(float value)
        => value < 0f ? -Rescale(-value) : Rescale(value);

    /// <summary>
    /// A whole stick: its length is rescaled like <see cref="ApplyAxial"/>, its direction kept. Returns the X component, or
    /// the Y one when <paramref name="takeY"/>.
    /// </summary>
    public float ApplyRadial(Vector2 stick, bool takeY)
    {
        float length = stick.Length();
        if (!(length > 0f))
        {
            return 0f;
        }

        float scale = Rescale(length) / length;
        return (takeY ? stick.Y : stick.X) * scale;
    }

    /// <summary>
    /// The value of <paramref name="axis"/> in <paramref name="rawState"/> through this dead zone, from -1 to 1. A radial
    /// dead zone reads the whole stick of the axis; <see cref="AnalogAxis.Triggers"/> is the right trigger minus the left
    /// one, as an analog entry reads it. 0 for a mouse axis.
    /// </summary>
    public float Apply(AnalogAxis axis, in GamePadState rawState)
    {
        bool isRadial = Shape == AxisDeadZoneShape.Radial;
        return axis switch
        {
            AnalogAxis.LeftStickX => isRadial ? ApplyRadial(rawState.ThumbSticks.Left, false) : ApplyAxial(rawState.ThumbSticks.Left.X),
            AnalogAxis.LeftStickY => isRadial ? ApplyRadial(rawState.ThumbSticks.Left, true) : ApplyAxial(rawState.ThumbSticks.Left.Y),
            AnalogAxis.RightStickX => isRadial ? ApplyRadial(rawState.ThumbSticks.Right, false) : ApplyAxial(rawState.ThumbSticks.Right.X),
            AnalogAxis.RightStickY => isRadial ? ApplyRadial(rawState.ThumbSticks.Right, true) : ApplyAxial(rawState.ThumbSticks.Right.Y),
            AnalogAxis.Triggers => ApplyAxial(rawState.Triggers.Right - rawState.Triggers.Left),
            _ => 0f,
        };
    }
}
