using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// The axes a path is bent in (ADR-0411): the direction from the first anchor to the second, the side to the right when one looks at
/// the arrival, and the up square to both. Unit vectors.
/// </summary>
internal readonly record struct EffectPathFrame(Vector3 Forward, Vector3 Side, Vector3 Up);

/// <summary>
/// The law of the path of an effect element between two anchors (ADR-0411). Pure functions of the two positions, of the progress and
/// of the age, so the same step always gives the same place. They allocate nothing.
/// </summary>
internal static class EffectPath
{
    // A direction shorter than this, once squared (metres), gives no axis.
    private const float DegenerateLengthSquared = 1e-10f;

    /// <summary>The share of an arc at a progress: 1 half way, 0 at both ends.</summary>
    public static float Bell(float progress) => 4f * progress * (1f - progress);

    /// <summary>The time a path takes at a constant speed, in seconds.</summary>
    public static double Duration(Vector3 from, Vector3 to, float speed) => Vector3.Distance(from, to) / (double)speed;

    /// <summary>The value of an oscillation, -1 to 1, at an age in seconds.</summary>
    public static float Oscillation(double age, float frequencyHz, float phaseDegrees)
        => (float)Math.Sin(2.0 * Math.PI * age * frequencyHz + phaseDegrees * Math.PI / 180.0);

    /// <summary>
    /// The axes of the path from <paramref name="from"/> to <paramref name="to"/>. False, and nothing to use, when the two points are
    /// the same or one is right above the other: the caller keeps the axes it had.
    /// </summary>
    /// <param name="up">The up of the world, a unit vector.</param>
    public static bool TryGetFrame(Vector3 from, Vector3 to, Vector3 up, out EffectPathFrame frame)
    {
        frame = default;
        Vector3 forward = to - from;
        if (!IsUsable(forward))
        {
            return false;
        }

        forward.Normalize();
        Vector3 side = Vector3.Cross(forward, up);
        if (!IsUsable(side))
        {
            return false;
        }

        side.Normalize();
        frame = new EffectPathFrame(forward, side, Vector3.Cross(side, forward));
        return true;
    }

    /// <summary>
    /// The axes of a path that has none yet: those of the world, its forward being <see cref="Vector3.Forward"/>, or +Y in a world whose up
    /// is along Z.
    /// </summary>
    public static EffectPathFrame WorldFrame(Vector3 up)
        => TryGetFrame(Vector3.Zero, Vector3.Forward, up, out EffectPathFrame frame) || TryGetFrame(Vector3.Zero, Vector3.Up, up, out frame)
            ? frame
            : new EffectPathFrame(Vector3.Forward, Vector3.Right, Vector3.Up);

    /// <summary>
    /// The place at a progress: on the line, exactly on an anchor at 0 and at 1, plus the arc and the wave, side in X and up in Y, in metres.
    /// </summary>
    public static Vector3 Position(Vector3 from, Vector3 to, float progress, in EffectPathFrame frame, Vector2 arc, Vector2 wave)
    {
        float bell = Bell(progress);
        Vector3 onLine = from * (1f - progress) + to * progress;
        return onLine + frame.Side * (arc.X * bell + wave.X) + frame.Up * (arc.Y * bell + wave.Y);
    }

    /// <summary>The direction of the path at a progress, not normalized: the line and the arc, without the wave.</summary>
    public static Vector3 Tangent(Vector3 from, Vector3 to, float progress, in EffectPathFrame frame, Vector2 arc)
        => to - from + (frame.Side * arc.X + frame.Up * arc.Y) * (4f - 8f * progress);

    /// <summary>
    /// The rotation that puts the forward of a model (−Z) along <paramref name="tangent"/>, its top as close as possible to
    /// <paramref name="up"/>. False when the tangent has no direction: the caller keeps the rotation it had.
    /// </summary>
    public static bool TryGetOrientation(Vector3 tangent, Vector3 up, in EffectPathFrame frame, out Quaternion orientation)
    {
        if (!IsUsable(tangent))
        {
            orientation = Quaternion.Identity;
            return false;
        }

        orientation = CameraFacing.FromAxes(up, -tangent, frame.Side);
        return true;
    }

    // A NaN compares false.
    private static bool IsUsable(Vector3 direction)
        => direction.LengthSquared() > DegenerateLengthSquared && float.IsFinite(direction.LengthSquared());
}
