using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.CharacterMotion;

/// <summary>Which component of the move intent drives a <see cref="LadderMove"/>.</summary>
public enum LadderIntentAxis
{
    /// <summary>Forward and backward: the second component of the intent (<see cref="Vector2.Y"/>), positive forward.</summary>
    ForwardBackward,

    /// <summary>Left and right: the first component of the intent (<see cref="Vector2.X"/>).</summary>
    LeftRight,
}

/// <summary>The end of a <see cref="LadderMove"/> a character reached.</summary>
public enum LadderEnd
{
    None,
    From,
    To,
}

/// <summary>
/// A climb along the segment from <see cref="From"/> to <see cref="To"/>. At each step the position moves along the segment by
/// the chosen component of the move intent (<see cref="LadderIntentAxis"/>; positive toward <see cref="To"/>, negative back toward
/// <see cref="From"/>) times <see cref="Speed"/> (units per second) times the duration of the step, so it advances and goes back
/// with the intent and stands still without it. When it reaches an end, the position is exactly that end, the current triangle
/// of the controller is the triangle of that end and the move is completed (<see cref="ReachedEnd"/> says which). The character
/// starts from the projection of its position on the segment. In between, the current triangle does not change.
/// </summary>
public sealed class LadderMove : CharacterExternalMove
{
    /// <param name="from">First end, the start of the parameter (0).</param>
    /// <param name="fromTriangleId">Index of the triangle of the field at <paramref name="from"/>.</param>
    /// <param name="to">Second end, the end of the parameter (1).</param>
    /// <param name="toTriangleId">Index of the triangle of the field at <paramref name="to"/>.</param>
    /// <param name="intentAxis">Component of the move intent that climbs.</param>
    /// <param name="speed">Climbing speed at full intent, in units per second, above 0.</param>
    public LadderMove(Vector3 from, int fromTriangleId, Vector3 to, int toTriangleId, LadderIntentAxis intentAxis, float speed)
    {
        RequireFinite(from, nameof(from));
        RequireFinite(to, nameof(to));
        if (!float.IsFinite(speed) || speed <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(speed), speed, "The speed of a ladder must be finite and above 0.");
        }

        Length = Vector3.Distance(from, to);
        if (Length <= 0f)
        {
            throw new ArgumentException("The two ends of a ladder must be different.", nameof(to));
        }

        From = from;
        FromTriangleId = fromTriangleId;
        To = to;
        ToTriangleId = toTriangleId;
        IntentAxis = intentAxis;
        Speed = speed;
    }

    public Vector3 From { get; private set; }

    public int FromTriangleId { get; private set; }

    public Vector3 To { get; private set; }

    public int ToTriangleId { get; private set; }

    public LadderIntentAxis IntentAxis { get; }

    public float Speed { get; }

    /// <summary>Distance between the two ends.</summary>
    public float Length { get; }

    /// <summary>Position along the segment, 0 at <see cref="From"/> and 1 at <see cref="To"/>.</summary>
    public float Parameter { get; private set; }

    /// <summary>The end reached when the move is completed, <see cref="LadderEnd.None"/> before.</summary>
    public LadderEnd ReachedEnd { get; private set; }

    private protected override void Begin(CharacterControllerComponent controller, TriangleMeshCollisionField walkMesh, Vector3 position)
    {
        RequireTriangle(walkMesh, FromTriangleId, "first end of the ladder");
        RequireTriangle(walkMesh, ToTriangleId, "second end of the ladder");
        var axis = To - From;
        Parameter = MathHelper.Clamp(Vector3.Dot(position - From, axis) / (Length * Length), 0f, 1f);
    }

    internal override bool Shift(Vector3 offset, CharacterControllerComponent controller, TriangleMeshCollisionField walkMesh)
    {
        var from = From + offset;
        var to = To + offset;
        if (!controller.TryFindWalkMeshTriangle(from, walkMesh, out var fromTriangleId)
            || !controller.TryFindWalkMeshTriangle(to, walkMesh, out var toTriangleId))
        {
            return false;
        }

        From = from;
        To = to;
        FromTriangleId = fromTriangleId;
        ToTriangleId = toTriangleId;
        return true;
    }

    internal override void Step(CharacterControllerComponent controller, TriangleMeshCollisionField walkMesh, float elapsedTime)
    {
        var intent = controller.MoveIntent;
        var signed = IntentAxis == LadderIntentAxis.ForwardBackward ? intent.Y : intent.X;
        var parameter = Parameter + signed * Speed * elapsedTime / Length;
        if (signed > 0f && parameter >= 1f)
        {
            Parameter = 1f;
            ReachedEnd = LadderEnd.To;
            IsCompleted = true;
            controller.SetExternalPlacement(To, ToTriangleId);
        }
        else if (signed < 0f && parameter <= 0f)
        {
            Parameter = 0f;
            ReachedEnd = LadderEnd.From;
            IsCompleted = true;
            controller.SetExternalPlacement(From, FromTriangleId);
        }
        else
        {
            Parameter = Math.Clamp(parameter, 0f, 1f);
            controller.SetExternalPlacement(From + (To - From) * Parameter, controller.CurrentTriangleId);
        }
    }
}
