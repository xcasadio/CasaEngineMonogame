using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

public sealed partial class TriangleMeshCollisionField
{
    /// <summary>Number of recent moves kept for <see cref="DrawDebug"/>.</summary>
    public const int RecentMoveCapacity = 8;

    private const int CircleSegments = 16;

    public static readonly Color EnterableEdgeColor = Color.LimeGreen;
    public static readonly Color BlockingEdgeColor = Color.Red;
    public static readonly Color InactiveTriangleColor = Color.Gray;
    public static readonly Color RecentMoveColor = Color.Yellow;
    public static readonly Color LockedEntryColor = new(240, 220, 40);
    public static readonly Color CollisionDisabledTriangleColor = Color.Purple;
    public static readonly Color FallbackTriangleColor = Color.Cyan;

    private readonly RecentMove[] _recentMoves = new RecentMove[RecentMoveCapacity];
    private int _recentMoveCount;
    private int _recentMoveNext;

    private readonly struct RecentMove
    {
        public RecentMove(int triangle, Vector3 position, float radius)
        {
            Triangle = triangle;
            Position = position;
            Radius = radius;
        }

        public int Triangle { get; }
        public Vector3 Position { get; }
        public float Radius { get; }
    }

    /// <summary>Number of moves currently kept for <see cref="DrawDebug"/>, at most <see cref="RecentMoveCapacity"/>.</summary>
    public int RecentMoveCount => _recentMoveCount;

    /// <summary>Forgets the recent moves drawn by <see cref="DrawDebug"/>.</summary>
    public void ClearRecentMoves()
    {
        _recentMoveCount = 0;
        _recentMoveNext = 0;
    }

    /// <summary>
    /// Draws every edge once, green when both sides can be entered without an actor mask and red
    /// otherwise (border, too steep, inactive, collision of the group disabled, or masked); crosses the inactive triangles in grey
    /// and the triangles whose group has its collision disabled in purple (ADR-0327); stars the fallback triangles in cyan
    /// (ADR-0328); and,
    /// in yellow, the triangle and the radius of the last <see cref="RecentMoveCapacity"/> moves. A triangle whose entry is
    /// locked (<see cref="TriangleMeshLocator.SetEntryLocked"/>) gets a star from its centre to its corners, in a darker yellow.
    /// </summary>
    public void DrawDebug(IPhysicsDebugDrawer drawer)
    {
        ArgumentNullException.ThrowIfNull(drawer);

        for (var t = 0; t < Mesh.TriangleCount; t++)
        {
            ref readonly var triangle = ref Mesh.GetTriangle(t);
            var walkable = IsWalkableTriangle(t, 0);

            for (var k = 0; k < 3; k++)
            {
                var neighbour = triangle.GetNeighbour(k);

                if (neighbour != CollisionMeshTriangle.NoNeighbour && neighbour < t)
                {
                    continue;
                }

                var enterable = walkable && neighbour != CollisionMeshTriangle.NoNeighbour && IsWalkableTriangle(neighbour, 0);
                var from = Mesh.GetVertex(triangle.GetVertex(k));
                var to = Mesh.GetVertex(triangle.GetVertex((k + 1) % 3));
                drawer.DrawLine(ref from, ref to, enterable ? EnterableEdgeColor : BlockingEdgeColor);
            }

            var inactive = !IsTriangleEnabled(t);
            var locked = Locator.IsEntryLocked(t);
            var collisionDisabled = _groupCollisionDisabled[triangle.Group];
            var fallback = _triangleFallback[t];

            if (inactive || locked || collisionDisabled || fallback)
            {
                var centre = Centre(t);

                for (var k = 0; k < 3; k++)
                {
                    var corner = Mesh.GetVertex(triangle.GetVertex(k));

                    if (inactive)
                    {
                        drawer.DrawLine(ref centre, ref corner, InactiveTriangleColor);
                    }

                    if (locked)
                    {
                        drawer.DrawLine(ref centre, ref corner, LockedEntryColor);
                    }

                    if (collisionDisabled)
                    {
                        drawer.DrawLine(ref centre, ref corner, CollisionDisabledTriangleColor);
                    }

                    if (fallback)
                    {
                        drawer.DrawLine(ref centre, ref corner, FallbackTriangleColor);
                    }
                }
            }
        }

        for (var i = 0; i < _recentMoveCount; i++)
        {
            DrawRecentMove(drawer, _recentMoves[(_recentMoveNext - 1 - i + RecentMoveCapacity) % RecentMoveCapacity]);
        }
    }

    private void RecordMove(int triangle, in Vector3 position, float radius)
    {
        _recentMoves[_recentMoveNext] = new RecentMove(triangle, position, radius);
        _recentMoveNext = (_recentMoveNext + 1) % RecentMoveCapacity;
        _recentMoveCount = Math.Min(_recentMoveCount + 1, RecentMoveCapacity);
    }

    private Vector3 Centre(int t)
    {
        ref readonly var triangle = ref Mesh.GetTriangle(t);
        return (Mesh.GetVertex(triangle.GetVertex(0)) + Mesh.GetVertex(triangle.GetVertex(1)) + Mesh.GetVertex(triangle.GetVertex(2))) / 3f;
    }

    private void DrawRecentMove(IPhysicsDebugDrawer drawer, in RecentMove move)
    {
        ref readonly var triangle = ref Mesh.GetTriangle(move.Triangle);

        for (var k = 0; k < 3; k++)
        {
            var from = Mesh.GetVertex(triangle.GetVertex(k));
            var to = Mesh.GetVertex(triangle.GetVertex((k + 1) % 3));
            drawer.DrawLine(ref from, ref to, RecentMoveColor);
        }

        if (!(move.Radius > Mesh.Tolerance))
        {
            return;
        }

        var a = CollisionTriangleMesh.Component(move.Position, Mesh.AxisA);
        var b = CollisionTriangleMesh.Component(move.Position, Mesh.AxisB);
        var height = Mesh.HeightOf(move.Position);
        var previous = Mesh.ToWorld(a + move.Radius, b, height);

        for (var s = 1; s <= CircleSegments; s++)
        {
            var angle = MathF.Tau * s / CircleSegments;
            var next = Mesh.ToWorld(a + move.Radius * MathF.Cos(angle), b + move.Radius * MathF.Sin(angle), height);
            drawer.DrawLine(ref previous, ref next, RecentMoveColor);
            previous = next;
        }
    }
}
