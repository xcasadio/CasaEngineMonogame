using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>The transition law of one point (eye or focus) of a camera shot.</summary>
public enum CameraShotCurve
{
    /// <summary>The point takes its new value at once.</summary>
    Cut,

    /// <summary>Straight line over a duration.</summary>
    Linear,

    /// <summary>Half cosine over a duration: slow at the start and at the end.</summary>
    Ease,

    /// <summary>Exponential approach defined by a half-life: the remaining gap is halved every half-life.</summary>
    Damp,
}

/// <summary>
/// Stateless laws of the camera shots: the value of a point along a transition, and the look-at orientation of a camera.
/// Allocates nothing.
/// </summary>
public static class CameraShotBlend
{
    /// <summary>The default distance under which a damped point lands exactly on its target.</summary>
    public const float DefaultTolerance = 0.001f;

    /// <summary>The weight of the half-cosine law at <paramref name="t"/> (clamped to 0..1): exactly 0 at 0 and exactly 1 at 1.</summary>
    public static float EaseWeight(float t)
    {
        if (t <= 0f)
        {
            return 0f;
        }

        if (t >= 1f)
        {
            return 1f;
        }

        return 0.5f - 0.5f * MathF.Cos(MathF.PI * t);
    }

    /// <summary>
    /// The value of a point on a timed law (<see cref="CameraShotCurve.Cut"/>, <see cref="CameraShotCurve.Linear"/> or
    /// <see cref="CameraShotCurve.Ease"/>) after <paramref name="elapsed"/> seconds, from <paramref name="start"/> to
    /// <paramref name="target"/>. <paramref name="finished"/> is true, and the result exactly the target, when the cut applies
    /// or the elapsed time reaches <paramref name="seconds"/> (a duration of 0 or less ends at once). A damped curve is not
    /// timed: use <see cref="Damp"/>; here it is treated as a cut.
    /// </summary>
    public static Vector3 Timed(CameraShotCurve curve, Vector3 start, Vector3 target, float elapsed, float seconds, out bool finished)
    {
        if (curve is CameraShotCurve.Cut or CameraShotCurve.Damp || seconds <= 0f || elapsed >= seconds)
        {
            finished = true;
            return target;
        }

        finished = false;
        float t = elapsed <= 0f ? 0f : elapsed / seconds;
        float weight = curve == CameraShotCurve.Ease ? EaseWeight(t) : t;
        return start + (target - start) * weight;
    }

    /// <summary>
    /// One damped step: the gap between <paramref name="current"/> and <paramref name="target"/> is multiplied by
    /// <c>0.5^(dt / halfLife)</c>, so a step of one half-life halves it exactly. The target moves between calls, so the state is
    /// the current value. When the new gap is under <paramref name="tolerance"/> the result is exactly the target and
    /// <paramref name="finished"/> is true. A half-life of 0 or less lands on the target at once.
    /// </summary>
    public static Vector3 Damp(Vector3 current, Vector3 target, float dt, float halfLife, float tolerance, out bool finished)
    {
        Vector3 gap = current - target;
        float remaining = halfLife <= 0f ? 0f : MathF.Pow(0.5f, MathF.Max(dt, 0f) / halfLife);
        Vector3 next = gap * remaining;
        if (next.LengthSquared() <= tolerance * tolerance)
        {
            finished = true;
            return target;
        }

        finished = false;
        return target + next;
    }

    /// <summary>
    /// The orientation of a camera at <paramref name="eye"/> looking at <paramref name="target"/> with <paramref name="up"/> for
    /// up and no roll, in the same convention as <c>PerspectiveCameraComponent.SetPositionAndTarget</c>. Returns false, with
    /// <paramref name="orientation"/> set to <see cref="Quaternion.Identity"/>, when the target is at the eye or straight above
    /// or below it along <paramref name="up"/> (the caller keeps the previous orientation, P6).
    /// </summary>
    public static bool TryLookAt(Vector3 eye, Vector3 target, Vector3 up, out Quaternion orientation)
    {
        orientation = Quaternion.Identity;
        Vector3 direction = target - eye;
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || !float.IsFinite(direction.Z)
            || direction.LengthSquared() < 1e-12f
            || !float.IsFinite(up.X) || !float.IsFinite(up.Y) || !float.IsFinite(up.Z) || up.LengthSquared() < 1e-12f)
        {
            return false;
        }

        direction.Normalize();
        up.Normalize();
        if (MathF.Abs(Vector3.Dot(direction, up)) > 0.99999f)
        {
            return false;
        }

        Matrix world = Matrix.Invert(Matrix.CreateLookAt(eye, target, up));
        orientation = Quaternion.CreateFromRotationMatrix(world);
        return true;
    }
}
