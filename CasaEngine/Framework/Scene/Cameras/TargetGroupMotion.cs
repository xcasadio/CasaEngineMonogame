using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Cameras;

/// <summary>
/// A pose of a camera around a point: what it looks at, how far it stands, its two angles in radians (the conventions of
/// <c>OrbitCameraComponent</c>) and its vertical field of view in radians.
/// </summary>
internal readonly record struct OrbitPose(Vector3 Target, float Distance, float Yaw, float Pitch, float FieldOfView);

/// <summary>The motion of a camera that frames a group: damping in seconds and blend of two poses. Allocates nothing.</summary>
internal static class TargetGroupMotion
{
    /// <summary>
    /// The two weights of a damped step. The usual step, <c>gap * 0.5^(dt / halfLife)</c>, takes the goal as still during the
    /// step, so its result depends on the frame rate as soon as the goal moves. Here the goal goes in a straight line from its
    /// previous value to its new one during the step, and the equation of the damping is solved exactly for it: the value at a
    /// given time is the same at every frame rate while the goal moves at a constant speed.
    /// </summary>
    /// <param name="keptGap">Weight of the gap between the value and the new goal.</param>
    /// <param name="goalMove">Weight of the move of the goal, from its new value back to its previous one.</param>
    private static void ComputeWeights(float seconds, float halfLife, out float keptGap, out float goalMove)
    {
        if (halfLife <= 0f)
        {
            keptGap = 0f;
            goalMove = 0f;
            return;
        }

        double exponent = Math.Log(2d) * seconds / halfLife;
        double remaining = Math.Exp(-exponent);
        keptGap = (float)remaining;
        goalMove = exponent < 1e-9d ? 0f : (float)((1d - remaining) / exponent - remaining);
    }

    /// <summary>
    /// Moves <paramref name="value"/> towards a goal that went from <paramref name="previousGoal"/> to <paramref name="goal"/>
    /// during <paramref name="seconds"/>: half of a gap to a still goal remains after <paramref name="halfLife"/> seconds. A
    /// half-life of zero lands on the goal. A step of no time changes nothing.
    /// </summary>
    public static float Damp(float value, float previousGoal, float goal, float seconds, float halfLife)
    {
        if (seconds <= 0f)
        {
            return value;
        }

        ComputeWeights(seconds, halfLife, out float keptGap, out float goalMove);
        return goal + (previousGoal - goal) * goalMove + (value - goal) * keptGap;
    }

    /// <inheritdoc cref="Damp(float, float, float, float, float)"/>
    public static Vector3 Damp(Vector3 value, Vector3 previousGoal, Vector3 goal, float seconds, float halfLife)
    {
        if (seconds <= 0f)
        {
            return value;
        }

        ComputeWeights(seconds, halfLife, out float keptGap, out float goalMove);
        return goal + (previousGoal - goal) * goalMove + (value - goal) * keptGap;
    }

    /// <summary>
    /// The turn from one yaw to another, the nearest to <paramref name="previousTurn"/>. With a previous turn of 0 it is the
    /// shortest way; given the turn of the last update, it keeps its side when the goal goes past half a turn.
    /// </summary>
    public static float FollowTurn(float previousTurn, float fromYaw, float toYaw)
        => previousTurn + MathHelper.WrapAngle(toYaw - fromYaw - previousTurn);

    /// <summary>
    /// The pose shown <paramref name="elapsed"/> seconds after the start of a blend of <paramref name="duration"/> seconds, slow
    /// at the start and at the end. Exactly <paramref name="from"/> at the start and exactly <paramref name="to"/> at the end.
    /// The yaw turns by <paramref name="yawTurn"/>, which leads from one yaw to the other (<see cref="FollowTurn"/>).
    /// </summary>
    public static OrbitPose Blend(in OrbitPose from, in OrbitPose to, float yawTurn, double elapsed, float duration)
    {
        if (elapsed >= duration)
        {
            return to;
        }

        float weight = CameraShotBlend.EaseWeight((float)(elapsed / duration));
        return new OrbitPose(
            from.Target + (to.Target - from.Target) * weight,
            from.Distance + (to.Distance - from.Distance) * weight,
            from.Yaw + yawTurn * weight,
            from.Pitch + (to.Pitch - from.Pitch) * weight,
            from.FieldOfView + (to.FieldOfView - from.FieldOfView) * weight);
    }
}
