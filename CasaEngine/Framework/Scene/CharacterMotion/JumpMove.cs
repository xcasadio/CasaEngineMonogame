using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.CharacterMotion;

/// <summary>
/// A jump from <see cref="Start"/> to <see cref="Target"/> that lasts <see cref="Duration"/> seconds, whatever the update rate
/// (ADR-0588): the position is linear from the start to the target, plus, along the up axis of the field, a parabola that is zero
/// at both ends and <see cref="Height"/> above the straight line at the middle. At the end the position is exactly
/// <see cref="Target"/> and the current triangle of the controller is <see cref="ArrivalTriangleId"/>; before that the triangle
/// is the one the character left. The field is not consulted along the arc: no wall stops a jump.
/// </summary>
public sealed class JumpMove : CharacterExternalMove
{
    // Part of a step by which the elapsed time may fall short of the duration, so that the sum of N steps ends at the N-th.
    private const float CompletionTolerance = 0.01f;

    private JumpMove(Vector3 start, Vector3 target, int arrivalTriangleId, float duration, float height)
    {
        Start = start;
        Target = target;
        ArrivalTriangleId = arrivalTriangleId;
        Duration = duration;
        Height = height;
    }

    /// <summary>A jump that lasts <paramref name="duration"/> seconds.</summary>
    /// <param name="start">Position of the root at the start of the jump.</param>
    /// <param name="target">Position of the root at the end of the jump, written as is at the end.</param>
    /// <param name="arrivalTriangleId">Index of the triangle of the field the character stands on at the end.</param>
    /// <param name="duration">Time the jump lasts, in seconds, finite and more than 0.</param>
    /// <param name="height">Height of the arc above the straight line at its middle, along the up axis, 0 or more.</param>
    public static JumpMove WithDuration(Vector3 start, Vector3 target, int arrivalTriangleId, float duration, float height)
    {
        RequireFinite(start, nameof(start));
        RequireFinite(target, nameof(target));
        if (!float.IsFinite(duration) || duration <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "The duration of a jump must be finite and more than 0.");
        }

        if (!float.IsFinite(height) || height < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "The height of a jump must be finite and 0 or more.");
        }

        return new JumpMove(start, target, arrivalTriangleId, duration, height);
    }

    public Vector3 Start { get; private set; }

    public Vector3 Target { get; private set; }

    public int ArrivalTriangleId { get; private set; }

    /// <summary>Time the jump lasts, in seconds.</summary>
    public float Duration { get; }

    public float Height { get; }

    /// <summary>Time spent in the jump so far, in seconds, from 0 to <see cref="Duration"/>.</summary>
    public float ElapsedTime { get; private set; }

    private protected override void Begin(CharacterControllerComponent controller, TriangleMeshCollisionField walkMesh, Vector3 position)
    {
        RequireTriangle(walkMesh, ArrivalTriangleId, "arrival of the jump");
    }

    internal override bool Shift(Vector3 offset, CharacterControllerComponent controller, TriangleMeshCollisionField walkMesh)
    {
        var target = Target + offset;
        if (!controller.TryFindWalkMeshTriangle(target, walkMesh, out var arrivalTriangleId))
        {
            return false;
        }

        Start += offset;
        Target = target;
        ArrivalTriangleId = arrivalTriangleId;
        return true;
    }

    internal override void Step(CharacterControllerComponent controller, TriangleMeshCollisionField walkMesh, float elapsedTime)
    {
        ElapsedTime += elapsedTime;
        if (ElapsedTime + elapsedTime * CompletionTolerance >= Duration)
        {
            ElapsedTime = Duration;
            controller.SetExternalPlacement(Target, ArrivalTriangleId);
            IsCompleted = true;
            return;
        }

        var t = ElapsedTime / Duration;
        var arc = 4f * Height * t * (1f - t);
        var up = walkMesh.Up;
        controller.SetExternalPlacement(Start + (Target - Start) * t + up * arc, controller.CurrentTriangleId);
    }
}
