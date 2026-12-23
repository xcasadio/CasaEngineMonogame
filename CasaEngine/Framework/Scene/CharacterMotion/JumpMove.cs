using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.CharacterMotion;

/// <summary>
/// A jump from <see cref="Start"/> to <see cref="Target"/> in exactly <see cref="StepCount"/> steps of the controller: the
/// position is linear from the start to the target, plus, along the up axis of the field, a parabola that is zero at both ends
/// and <see cref="Height"/> above the straight line at the middle. At the last step the position is exactly
/// <see cref="Target"/> and the current triangle of the controller is <see cref="ArrivalTriangleId"/>; before that the triangle
/// is the one the character left. The field is not consulted along the arc: no wall stops a jump.
/// </summary>
public sealed class JumpMove : CharacterExternalMove
{
    /// <param name="start">Position of the root at the start of the jump (the step 0 of the arc).</param>
    /// <param name="target">Position of the root at the end of the jump, written as is at the last step.</param>
    /// <param name="arrivalTriangleId">Index of the triangle of the field the character stands on at the end.</param>
    /// <param name="stepCount">Number of steps of the controller the jump lasts, at least 1.</param>
    /// <param name="height">Height of the arc above the straight line at its middle, along the up axis, 0 or more.</param>
    public JumpMove(Vector3 start, Vector3 target, int arrivalTriangleId, int stepCount, float height)
    {
        RequireFinite(start, nameof(start));
        RequireFinite(target, nameof(target));
        ArgumentOutOfRangeException.ThrowIfLessThan(stepCount, 1);
        if (!float.IsFinite(height) || height < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "The height of a jump must be finite and 0 or more.");
        }

        Start = start;
        Target = target;
        ArrivalTriangleId = arrivalTriangleId;
        StepCount = stepCount;
        Height = height;
    }

    public Vector3 Start { get; private set; }

    public Vector3 Target { get; private set; }

    public int ArrivalTriangleId { get; private set; }

    public int StepCount { get; }

    public float Height { get; }

    /// <summary>Number of steps done so far, from 0 to <see cref="StepCount"/>.</summary>
    public int StepsDone { get; private set; }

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
        StepsDone++;
        if (StepsDone >= StepCount)
        {
            controller.SetExternalPlacement(Target, ArrivalTriangleId);
            IsCompleted = true;
            return;
        }

        var t = StepsDone / (float)StepCount;
        var arc = 4f * Height * t * (1f - t);
        var up = walkMesh.Up;
        controller.SetExternalPlacement(Start + (Target - Start) * t + up * arc, controller.CurrentTriangleId);
    }
}
