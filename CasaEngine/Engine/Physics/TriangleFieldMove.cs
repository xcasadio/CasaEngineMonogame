using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>Outcome of a <see cref="ITriangleFieldMover.Move"/> query.</summary>
public enum TriangleFieldMoveStatus
{
    /// <summary>The start is off the field: nothing moved.</summary>
    NotOnField = 0,

    /// <summary>No horizontal displacement was asked for.</summary>
    Still = 1,

    /// <summary>The target was reached.</summary>
    Moved = 2,

    /// <summary>A blocking edge was met: the mover moved, but not to the target.</summary>
    Slid = 3,

    /// <summary>A blocking edge was met before any progress.</summary>
    Blocked = 4,

    /// <summary>The mover reached its target, or did not ask to move, but was pushed out of blocking edges closer than its radius.</summary>
    Pushed = 5,
}

/// <summary>A horizontal move on a triangle field, from <see cref="Start"/> towards <see cref="Target"/>.</summary>
public readonly struct TriangleFieldMoveRequest
{
    public TriangleFieldMoveRequest(Vector3 start, Vector3 target, int startTriangle = -1, float radius = 0f, byte blockingMask = 0)
    {
        Start = start;
        Target = target;
        StartTriangle = startTriangle;
        Radius = radius;
        BlockingMask = blockingMask;
    }

    /// <summary>Where the mover stands.</summary>
    public Vector3 Start { get; }

    /// <summary>Where the mover wants to go; only its horizontal coordinates are used for the move.</summary>
    public Vector3 Target { get; }

    /// <summary>Triangle returned by the previous query of this mover, or -1 when unknown.</summary>
    public int StartTriangle { get; }

    /// <summary>Radius of the mover; 0 for a point.</summary>
    public float Radius { get; }

    /// <summary>Blocking mask of the actor class of the mover (ADR-0165).</summary>
    public byte BlockingMask { get; }
}

/// <summary>Result of a <see cref="ITriangleFieldMover.Move"/> query.</summary>
public readonly struct TriangleFieldMoveResult
{
    public TriangleFieldMoveResult(TriangleFieldMoveStatus status, Vector3 position, int triangleIndex, float groundHeight, Vector3 normal, string surfaceTag)
    {
        Status = status;
        Position = position;
        TriangleIndex = triangleIndex;
        GroundHeight = groundHeight;
        Normal = normal;
        SurfaceTag = surfaceTag;
    }

    public TriangleFieldMoveStatus Status { get; }

    /// <summary>
    /// Where the mover ends: the horizontal coordinates of the move, and the height of
    /// <see cref="TriangleFieldMoveRequest.Target"/> along the up axis (the mover does not snap to the
    /// ground; <see cref="GroundHeight"/> says where the ground is).
    /// </summary>
    public Vector3 Position { get; }

    /// <summary>Triangle under <see cref="Position"/>; -1 when <see cref="Status"/> is <see cref="TriangleFieldMoveStatus.NotOnField"/>.</summary>
    public int TriangleIndex { get; }

    /// <summary>Height of the triangle plane under <see cref="Position"/>, along the up axis.</summary>
    public float GroundHeight { get; }

    public Vector3 Normal { get; }

    public string SurfaceTag { get; }
}
