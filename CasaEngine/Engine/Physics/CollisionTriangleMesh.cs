using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>
/// Immutable, validated mesh of triangles laid over a horizontal plane, with the neighbour across
/// each edge, and the trigger segments and named points a game attaches to it. It is the shared data of a
/// triangle mesh collision field: several fields may use the same mesh, each with its own mutable state.
/// </summary>
/// <remarks>
/// <para>
/// The mesh declares its up axis, one of ±X, ±Y or ±Z (ADR-0165). The height of a position is its
/// dot product with <see cref="Up"/>; the two other axes, in X-then-Y-then-Z order, are the
/// horizontal coordinates (a, b).
/// </para>
/// <para>
/// Building rejects, with an <see cref="ArgumentException"/> naming the triangle: an index out of
/// range, a triangle whose horizontal projection is degenerate (thinner than <see cref="Tolerance"/>),
/// a neighbour that does not list the triangle back or does not share the edge horizontally, a segment or a
/// point with a negative or repeated identifier, and a segment whose two ends are the same point. Both windings
/// are accepted. Triangles may overlap horizontally: the floors of a mesh may be stacked (ADR-0282), the ground
/// under a point is then the nearest triangle below it.
/// </para>
/// <para>
/// The identifier of a triangle is its index.
/// </para>
/// </remarks>
public sealed class CollisionTriangleMesh
{
    /// <summary>Default absolute tolerance, in world units.</summary>
    public const float DefaultTolerance = 1e-4f;

    private readonly Vector3[] _vertices;
    private readonly CollisionMeshTriangle[] _triangles;
    private readonly CollisionMeshSegment[] _segments;
    private readonly CollisionMeshPoint[] _points;
    private double _signedAreaSum;
    private readonly int _upAxis;
    private readonly int _axisA;
    private readonly int _axisB;
    private readonly float _upSign;

    // Horizontal coordinates and height of every vertex.
    internal readonly float[] VertexA;
    internal readonly float[] VertexB;
    internal readonly float[] VertexHeight;

    // Per triangle: height plane h = h(v0) + SlopeA * (a - a(v0)) + SlopeB * (b - b(v0)), and the
    // horizontal bounds.
    internal readonly float[] SlopeA;
    internal readonly float[] SlopeB;
    internal readonly float[] MinA;
    internal readonly float[] MinB;
    internal readonly float[] MaxA;
    internal readonly float[] MaxB;
    private readonly Vector3[] _normals;

    // Per edge (3 * triangle + edge): unit inward normal (EdgeNormalA, EdgeNormalB) and offset, so
    // that EdgeNormalA * a + EdgeNormalB * b - EdgeOffset is the signed horizontal distance from the
    // edge line, positive inside the triangle.
    internal readonly float[] EdgeNormalA;
    internal readonly float[] EdgeNormalB;
    internal readonly float[] EdgeOffset;

    // Per triangle: +1 when its horizontal projection is counter-clockwise in the (a, b) plane, -1 when clockwise.
    internal readonly float[] Orientation;

    /// <param name="vertices">Vertex positions, in world space.</param>
    /// <param name="triangles">Triangles; at least one.</param>
    /// <param name="up">Up axis, exactly one of ±UnitX, ±UnitY or ±UnitZ; null means <see cref="Vector3.Up"/>.</param>
    /// <param name="tolerance">Absolute tolerance used by the validation, in world units; strictly positive.</param>
    /// <param name="segments">Trigger segments, or null for none.</param>
    /// <param name="points">Named points, or null for none.</param>
    public CollisionTriangleMesh(
        IReadOnlyList<Vector3> vertices,
        IReadOnlyList<CollisionMeshTriangle> triangles,
        Vector3? up = null,
        float tolerance = DefaultTolerance,
        IReadOnlyList<CollisionMeshSegment> segments = null,
        IReadOnlyList<CollisionMeshPoint> points = null)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(triangles);

        if (!(tolerance > 0f) || float.IsInfinity(tolerance))
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), tolerance, "The tolerance of a collision mesh must be strictly positive and finite.");
        }

        if (triangles.Count == 0)
        {
            throw new ArgumentException("A collision mesh needs at least one triangle.", nameof(triangles));
        }

        Up = up ?? Vector3.Up;
        _upAxis = AxisIndexOf(Up);
        _upSign = Component(Up, _upAxis);
        (_axisA, _axisB) = _upAxis switch
        {
            0 => (1, 2),
            1 => (0, 2),
            _ => (0, 1),
        };
        Tolerance = tolerance;

        var vertexCount = vertices.Count;
        _vertices = new Vector3[vertexCount];
        VertexA = new float[vertexCount];
        VertexB = new float[vertexCount];
        VertexHeight = new float[vertexCount];

        for (var i = 0; i < vertexCount; i++)
        {
            var v = vertices[i];

            if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z))
            {
                throw new ArgumentException($"Vertex {i} of a collision mesh is not finite: {v}.", nameof(vertices));
            }

            _vertices[i] = v;
            VertexA[i] = Component(v, _axisA);
            VertexB[i] = Component(v, _axisB);
            VertexHeight[i] = Component(v, _upAxis) * _upSign;
        }

        var triangleCount = triangles.Count;
        _triangles = new CollisionMeshTriangle[triangleCount];
        var groupCount = 0;

        for (var t = 0; t < triangleCount; t++)
        {
            var triangle = triangles[t];
            ValidateIndices(t, triangle, vertexCount, triangleCount);
            _triangles[t] = triangle;
            groupCount = Math.Max(groupCount, triangle.Group + 1);
        }

        GroupCount = groupCount;
        SlopeA = new float[triangleCount];
        SlopeB = new float[triangleCount];
        MinA = new float[triangleCount];
        MinB = new float[triangleCount];
        MaxA = new float[triangleCount];
        MaxB = new float[triangleCount];
        _normals = new Vector3[triangleCount];
        EdgeNormalA = new float[triangleCount * 3];
        EdgeNormalB = new float[triangleCount * 3];
        EdgeOffset = new float[triangleCount * 3];
        Orientation = new float[triangleCount];

        var boundsMin = new Vector2(float.MaxValue);
        var boundsMax = new Vector2(float.MinValue);

        for (var t = 0; t < triangleCount; t++)
        {
            BuildTriangle(t);
            boundsMin = Vector2.Min(boundsMin, new Vector2(MinA[t], MinB[t]));
            boundsMax = Vector2.Max(boundsMax, new Vector2(MaxA[t], MaxB[t]));
        }

        HorizontalMin = boundsMin;
        HorizontalMax = boundsMax;

        for (var t = 0; t < triangleCount; t++)
        {
            ValidateNeighbours(t);
        }

        _segments = CopySegments(segments);
        _points = CopyPoints(points);
        Grid = new CollisionTriangleMeshGrid(this);
    }

    /// <summary>Up axis of the mesh.</summary>
    public Vector3 Up { get; }

    /// <summary>Absolute tolerance used by the validation, in world units.</summary>
    public float Tolerance { get; }

    public int VertexCount => _vertices.Length;

    public int TriangleCount => _triangles.Length;

    /// <summary>The trigger segments of the mesh, in the order given; none when absent.</summary>
    public ReadOnlySpan<CollisionMeshSegment> Segments => _segments;

    /// <summary>The named points of the mesh, in the order given; none when absent.</summary>
    public ReadOnlySpan<CollisionMeshPoint> Points => _points;

    /// <summary>Number of groups: the highest group index of a triangle plus one.</summary>
    public int GroupCount { get; }

    /// <summary>Lowest horizontal coordinates (a, b) of the mesh.</summary>
    public Vector2 HorizontalMin { get; }

    /// <summary>Highest horizontal coordinates (a, b) of the mesh.</summary>
    public Vector2 HorizontalMax { get; }

    internal int UpAxis => _upAxis;

    /// <summary>
    /// Sum of the signed horizontal areas of the triangles, in the (a, b) plane: positive when most of the surface is
    /// counter-clockwise there, negative when clockwise. Used to give a mesh its walk heading sense (ADR-0282).
    /// </summary>
    internal double SignedAreaSum => _signedAreaSum;

    internal CollisionTriangleMeshGrid Grid { get; }

    /// <summary>
    /// Index of the triangle under the horizontal coordinates of <paramref name="worldPosition"/>,
    /// edges included within <see cref="Tolerance"/>, or -1. On a shared edge or vertex the lowest
    /// index wins (ADR-0165). Allocation-free.
    /// </summary>
    public int FindTriangle(in Vector3 worldPosition)
        => FindTriangle(Component(worldPosition, _axisA), Component(worldPosition, _axisB));

    /// <summary>
    /// The ground under the horizontal point (<paramref name="a"/>, <paramref name="b"/>) for a position at
    /// <paramref name="height"/> along <see cref="Up"/> (ADR-0282): among the triangles that hold the point, the one whose plane
    /// is the nearest at or below the position within <see cref="Tolerance"/> and at most <paramref name="maxDropDistance"/>
    /// below it; on a tie the lowest index. A triangle whose group is set in <paramref name="disabledGroups"/> (ADR-0327) is
    /// skipped; null skips none. -1 when there is none. Allocation-free.
    /// </summary>
    internal int FindGround(float a, float b, float height, float maxDropDistance, bool[] disabledGroups = null)
    {
        var best = -1;
        var bestDelta = 0f;

        foreach (var t in Grid.GetCell(a, b))
        {
            if (IsGroupDisabled(t, disabledGroups)
                || a < MinA[t] - Tolerance || a > MaxA[t] + Tolerance
                || b < MinB[t] - Tolerance || b > MaxB[t] + Tolerance
                || !ContainsHorizontal(t, a, b, Tolerance))
            {
                continue;
            }

            var delta = height - GetHeight(t, a, b);

            if (delta < -Tolerance || delta > maxDropDistance)
            {
                continue;
            }

            // Cells list their triangles in increasing order: a strict comparison keeps the lowest index on a tie.
            if (best < 0 || delta < bestDelta)
            {
                best = t;
                bestDelta = delta;
            }
        }

        return best;
    }

    /// <summary>
    /// The floor nearest to <paramref name="height"/>, above or below it, under the horizontal point (<paramref name="a"/>,
    /// <paramref name="b"/>) (ADR-0326): among the triangles that hold the point (the test of <see cref="FindGround"/>), with
    /// delta = height - plane, the ones where -<paramref name="maxAbove"/> &lt;= delta &lt;= <paramref name="maxBelow"/>; the
    /// smallest |delta| wins, then on a tie the triangle below (delta &gt;= 0), then the lowest index. -1 when there is none or
    /// when the height is not a number. A triangle whose group is set in <paramref name="disabledGroups"/> (ADR-0327) is
    /// skipped; null skips none. A triangle set in <paramref name="fallbackTriangles"/> and touched on its edge (see
    /// <see cref="IsTouchedOnEdge"/>, ADR-0328) is returned only when no other triangle qualifies; null marks none. The edges
    /// that count are the ones of <paramref name="fallbackEdges"/> (bits of <see cref="CollisionTriangleEdges"/>, ADR-0332);
    /// null counts all three. With <paramref name="tieBreak"/> set to <see cref="NearestGroundTieBreak.TriangleOrder"/>, a tie
    /// of |delta| goes to the first ordinary triangle, or to the last fallback triangle when only those remain (ADR-0332).
    /// Allocation-free.
    /// </summary>
    internal int FindNearestGround(
        float a,
        float b,
        float height,
        float maxAbove,
        float maxBelow,
        bool[] disabledGroups = null,
        bool[] fallbackTriangles = null,
        byte[] fallbackEdges = null,
        NearestGroundTieBreak tieBreak = NearestGroundTieBreak.BelowThenLowestIndex)
    {
        var byOrder = tieBreak == NearestGroundTieBreak.TriangleOrder;
        var best = -1;
        var bestDelta = 0f;
        var bestDistance = 0f;
        var fallback = -1;
        var fallbackDelta = 0f;
        var fallbackDistance = 0f;

        foreach (var t in Grid.GetCell(a, b))
        {
            if (IsGroupDisabled(t, disabledGroups)
                || a < MinA[t] - Tolerance || a > MaxA[t] + Tolerance
                || b < MinB[t] - Tolerance || b > MaxB[t] + Tolerance
                || !ContainsHorizontal(t, a, b, Tolerance))
            {
                continue;
            }

            var delta = height - GetHeight(t, a, b);

            // Written so that a delta that is not a number is refused.
            if (!(delta >= -maxAbove && delta <= maxBelow))
            {
                continue;
            }

            var distance = MathF.Abs(delta);

            if (fallbackTriangles != null && fallbackTriangles[t]
                && IsTouchedOnEdge(t, a, b, fallbackEdges == null ? CollisionTriangleEdges.All : (CollisionTriangleEdges)fallbackEdges[t]))
            {
                // Cells list their triangles in increasing order: "<=" keeps the last one on a tie.
                if (byOrder
                    ? fallback < 0 || distance <= fallbackDistance
                    : IsNearer(fallback, distance, delta, fallbackDistance, fallbackDelta))
                {
                    fallback = t;
                    fallbackDelta = delta;
                    fallbackDistance = distance;
                }

                continue;
            }

            if (byOrder
                ? best < 0 || distance < bestDistance
                : IsNearer(best, distance, delta, bestDistance, bestDelta))
            {
                best = t;
                bestDelta = delta;
                bestDistance = distance;
            }
        }

        return best >= 0 ? best : fallback;
    }

    // Cells list their triangles in increasing order: strict comparisons keep the lowest index on a full tie.
    private static bool IsNearer(int best, float distance, float delta, float bestDistance, float bestDelta)
        => best < 0 || distance < bestDistance || (distance == bestDistance && delta >= 0f && bestDelta < 0f);

    /// <summary>
    /// Whether a triangle that holds the horizontal point (a, b) touches it on its edge (ADR-0328): the smallest of its three
    /// signed edge distances is at most <see cref="Tolerance"/>. Above it, the point is inside the triangle.
    /// </summary>
    internal bool IsTouchedOnEdge(int triangle, float a, float b)
        => IsTouchedOnEdge(triangle, a, b, CollisionTriangleEdges.All);

    /// <summary>
    /// Whether a triangle that holds the horizontal point (a, b) touches it on one of <paramref name="edges"/> (ADR-0332): the
    /// signed distance to one of those edges is at most <see cref="Tolerance"/>. With all three edges, the rule of ADR-0328.
    /// </summary>
    internal bool IsTouchedOnEdge(int triangle, float a, float b, CollisionTriangleEdges edges)
    {
        var e = triangle * 3;
        return ((edges & CollisionTriangleEdges.Edge0) != 0 && EdgeDistance(e, a, b) <= Tolerance)
            || ((edges & CollisionTriangleEdges.Edge1) != 0 && EdgeDistance(e + 1, a, b) <= Tolerance)
            || ((edges & CollisionTriangleEdges.Edge2) != 0 && EdgeDistance(e + 2, a, b) <= Tolerance);
    }

    /// <summary>
    /// Whether the group of a triangle is set in <paramref name="disabledGroups"/>, the collision state of the groups of a
    /// field (ADR-0327); false when it is null.
    /// </summary>
    internal bool IsGroupDisabled(int triangle, bool[] disabledGroups)
        => disabledGroups != null && disabledGroups[_triangles[triangle].Group];

    internal int FindTriangle(float a, float b, bool[] disabledGroups = null)
    {
        // Cells list their triangles in increasing order: the first match is the lowest index.
        foreach (var t in Grid.GetCell(a, b))
        {
            if (!IsGroupDisabled(t, disabledGroups)
                && a >= MinA[t] - Tolerance && a <= MaxA[t] + Tolerance
                && b >= MinB[t] - Tolerance && b <= MaxB[t] + Tolerance
                && ContainsHorizontal(t, a, b, Tolerance))
            {
                return t;
            }
        }

        return -1;
    }

    internal int AxisA => _axisA;

    internal int AxisB => _axisB;

    public Vector3 GetVertex(int index) => _vertices[index];

    public ref readonly CollisionMeshTriangle GetTriangle(int index) => ref _triangles[index];

    /// <summary>Unit normal of a triangle, in world space, pointing to the side of <see cref="Up"/>.</summary>
    public Vector3 GetNormal(int triangle) => _normals[triangle];

    /// <summary>Cosine of the angle between the normal of a triangle and <see cref="Up"/>.</summary>
    public float GetSlopeCosine(int triangle)
        => 1f / MathF.Sqrt(1f + SlopeA[triangle] * SlopeA[triangle] + SlopeB[triangle] * SlopeB[triangle]);

    /// <summary>Height of the plane of a triangle at the horizontal coordinates of <paramref name="worldPosition"/>.</summary>
    public float GetHeight(int triangle, in Vector3 worldPosition)
        => GetHeight(triangle, Component(worldPosition, _axisA), Component(worldPosition, _axisB));

    /// <summary>Height of a position along <see cref="Up"/>.</summary>
    public float HeightOf(in Vector3 worldPosition) => Component(worldPosition, _upAxis) * _upSign;

    /// <summary>Horizontal coordinates (a, b) of a position.</summary>
    public Vector2 ToHorizontal(in Vector3 worldPosition)
        => new(Component(worldPosition, _axisA), Component(worldPosition, _axisB));

    /// <summary>World position of horizontal coordinates (a, b) at a height.</summary>
    public Vector3 ToWorld(float a, float b, float height)
    {
        var result = Vector3.Zero;
        SetComponent(ref result, _axisA, a);
        SetComponent(ref result, _axisB, b);
        SetComponent(ref result, _upAxis, height * _upSign);
        return result;
    }

    /// <summary>
    /// Whether the horizontal point (a, b) lies in a triangle, its edges included, within
    /// <paramref name="tolerance"/>.
    /// </summary>
    public bool ContainsHorizontal(int triangle, float a, float b, float tolerance)
    {
        var e = triangle * 3;
        return EdgeDistance(e, a, b) >= -tolerance
            && EdgeDistance(e + 1, a, b) >= -tolerance
            && EdgeDistance(e + 2, a, b) >= -tolerance;
    }

    internal float GetHeight(int triangle, float a, float b)
    {
        var v0 = _triangles[triangle].Vertex0;
        return VertexHeight[v0] + SlopeA[triangle] * (a - VertexA[v0]) + SlopeB[triangle] * (b - VertexB[v0]);
    }

    /// <summary>Signed horizontal distance from edge line <paramref name="edgeSlot"/> (3 * triangle + edge), positive inside.</summary>
    internal float EdgeDistance(int edgeSlot, float a, float b)
        => EdgeNormalA[edgeSlot] * a + EdgeNormalB[edgeSlot] * b - EdgeOffset[edgeSlot];

    internal static float Component(in Vector3 v, int axis) => axis switch
    {
        0 => v.X,
        1 => v.Y,
        _ => v.Z,
    };

    private static void SetComponent(ref Vector3 v, int axis, float value)
    {
        switch (axis)
        {
            case 0: v.X = value; break;
            case 1: v.Y = value; break;
            default: v.Z = value; break;
        }
    }

    internal static int AxisIndexOf(Vector3 up)
    {
        if (up == Vector3.UnitX || up == -Vector3.UnitX)
        {
            return 0;
        }

        if (up == Vector3.UnitY || up == -Vector3.UnitY)
        {
            return 1;
        }

        if (up == Vector3.UnitZ || up == -Vector3.UnitZ)
        {
            return 2;
        }

        throw new ArgumentException($"The up axis of a collision mesh must be exactly one of +/-UnitX, +/-UnitY or +/-UnitZ, got {up}.", nameof(up));
    }

    private static void ValidateIndices(int t, in CollisionMeshTriangle triangle, int vertexCount, int triangleCount)
    {
        for (var k = 0; k < 3; k++)
        {
            var v = triangle.GetVertex(k);

            if (v < 0 || v >= vertexCount)
            {
                throw new ArgumentException($"Triangle {t} of a collision mesh refers to vertex {v}, out of [0, {vertexCount}).", "triangles");
            }

            var n = triangle.GetNeighbour(k);

            if (n != CollisionMeshTriangle.NoNeighbour && (n < 0 || n >= triangleCount))
            {
                throw new ArgumentException($"Triangle {t} of a collision mesh has neighbour {n} on edge {k}, out of [0, {triangleCount}).", "triangles");
            }

            if (n == t)
            {
                throw new ArgumentException($"Triangle {t} of a collision mesh is its own neighbour on edge {k}.", "triangles");
            }
        }

        if (triangle.Vertex0 == triangle.Vertex1 || triangle.Vertex1 == triangle.Vertex2 || triangle.Vertex2 == triangle.Vertex0)
        {
            throw new ArgumentException($"Triangle {t} of a collision mesh repeats a vertex.", "triangles");
        }

        if (triangle.Group < 0)
        {
            throw new ArgumentException($"Triangle {t} of a collision mesh has a negative group {triangle.Group}.", "triangles");
        }

        var n0 = triangle.Neighbour0;
        var n1 = triangle.Neighbour1;
        var n2 = triangle.Neighbour2;

        if ((n0 >= 0 && (n0 == n1 || n0 == n2)) || (n1 >= 0 && n1 == n2))
        {
            throw new ArgumentException($"Triangle {t} of a collision mesh lists the same neighbour on two edges.", "triangles");
        }
    }

    private void BuildTriangle(int t)
    {
        ref readonly var triangle = ref _triangles[t];
        var i0 = triangle.Vertex0;
        var i1 = triangle.Vertex1;
        var i2 = triangle.Vertex2;
        var a0 = VertexA[i0];
        var b0 = VertexB[i0];
        var da1 = VertexA[i1] - a0;
        var db1 = VertexB[i1] - b0;
        var da2 = VertexA[i2] - a0;
        var db2 = VertexB[i2] - b0;
        var dh1 = VertexHeight[i1] - VertexHeight[i0];
        var dh2 = VertexHeight[i2] - VertexHeight[i0];
        var doubleArea = da1 * db2 - da2 * db1;
        var orientation = doubleArea >= 0f ? 1f : -1f;
        Orientation[t] = orientation;
        _signedAreaSum += doubleArea;

        for (var k = 0; k < 3; k++)
        {
            var from = triangle.GetVertex(k);
            var to = triangle.GetVertex((k + 1) % 3);
            var opposite = triangle.GetVertex((k + 2) % 3);
            var ea = VertexA[to] - VertexA[from];
            var eb = VertexB[to] - VertexB[from];
            var length = MathF.Sqrt(ea * ea + eb * eb);
            var slot = t * 3 + k;

            if (!(length > Tolerance))
            {
                throw new ArgumentException($"Triangle {t} of a collision mesh is degenerate: horizontal edge {k} is shorter than the tolerance {Tolerance}.", "triangles");
            }

            // Left normal of the edge, flipped for a clockwise triangle so that it points inside.
            var na = -eb / length * orientation;
            var nb = ea / length * orientation;
            EdgeNormalA[slot] = na;
            EdgeNormalB[slot] = nb;
            EdgeOffset[slot] = na * VertexA[from] + nb * VertexB[from];

            if (!(EdgeDistance(slot, VertexA[opposite], VertexB[opposite]) > Tolerance))
            {
                throw new ArgumentException($"Triangle {t} of a collision mesh is degenerate: its horizontal projection is thinner than the tolerance {Tolerance}.", "triangles");
            }
        }

        SlopeA[t] = (dh1 * db2 - dh2 * db1) / doubleArea;
        SlopeB[t] = (da1 * dh2 - da2 * dh1) / doubleArea;

        var normal = Vector3.Zero;
        SetComponent(ref normal, _axisA, -SlopeA[t]);
        SetComponent(ref normal, _axisB, -SlopeB[t]);
        normal += Up;
        _normals[t] = Vector3.Normalize(normal);

        MinA[t] = MathF.Min(VertexA[i0], MathF.Min(VertexA[i1], VertexA[i2]));
        MaxA[t] = MathF.Max(VertexA[i0], MathF.Max(VertexA[i1], VertexA[i2]));
        MinB[t] = MathF.Min(VertexB[i0], MathF.Min(VertexB[i1], VertexB[i2]));
        MaxB[t] = MathF.Max(VertexB[i0], MathF.Max(VertexB[i1], VertexB[i2]));
    }

    private void ValidateNeighbours(int t)
    {
        ref readonly var triangle = ref _triangles[t];

        for (var k = 0; k < 3; k++)
        {
            var u = triangle.GetNeighbour(k);

            if (u == CollisionMeshTriangle.NoNeighbour)
            {
                continue;
            }

            ref readonly var other = ref _triangles[u];
            var backEdge = -1;

            for (var j = 0; j < 3; j++)
            {
                if (other.GetNeighbour(j) == t)
                {
                    backEdge = j;
                    break;
                }
            }

            if (backEdge < 0)
            {
                throw new ArgumentException($"Triangle {t} of a collision mesh lists triangle {u} as neighbour on edge {k}, but triangle {u} does not list it back.", "triangles");
            }

            var p0 = triangle.GetVertex(k);
            var p1 = triangle.GetVertex((k + 1) % 3);
            var q0 = other.GetVertex(backEdge);
            var q1 = other.GetVertex((backEdge + 1) % 3);

            var sameOrder = SameHorizontal(p0, q0) && SameHorizontal(p1, q1);
            var reversed = SameHorizontal(p0, q1) && SameHorizontal(p1, q0);

            if (!sameOrder && !reversed)
            {
                throw new ArgumentException($"Triangles {t} (edge {k}) and {u} (edge {backEdge}) of a collision mesh are listed as neighbours but do not share that edge horizontally.", "triangles");
            }
        }
    }

    private bool SameHorizontal(int v, int w)
        => MathF.Abs(VertexA[v] - VertexA[w]) <= Tolerance && MathF.Abs(VertexB[v] - VertexB[w]) <= Tolerance;

    private static CollisionMeshSegment[] CopySegments(IReadOnlyList<CollisionMeshSegment> segments)
    {
        if (segments == null || segments.Count == 0)
        {
            return [];
        }

        var copy = new CollisionMeshSegment[segments.Count];
        var ids = new HashSet<int>();

        for (var i = 0; i < copy.Length; i++)
        {
            var segment = segments[i] ?? throw new ArgumentException($"Segment {i} of a collision mesh is null.", nameof(segments));

            if (segment.Id < 0)
            {
                throw new ArgumentException($"Segment {i} of a collision mesh has a negative id {segment.Id}.", nameof(segments));
            }

            if (!ids.Add(segment.Id))
            {
                throw new ArgumentException($"Segment {i} of a collision mesh repeats the id {segment.Id}.", nameof(segments));
            }

            if (!IsFinite(segment.Start) || !IsFinite(segment.End))
            {
                throw new ArgumentException($"Segment {i} of a collision mesh has an end that is not finite.", nameof(segments));
            }

            if (segment.Start == segment.End)
            {
                throw new ArgumentException($"Segment {i} of a collision mesh has a length of zero.", nameof(segments));
            }

            copy[i] = segment;
        }

        return copy;
    }

    private static CollisionMeshPoint[] CopyPoints(IReadOnlyList<CollisionMeshPoint> points)
    {
        if (points == null || points.Count == 0)
        {
            return [];
        }

        var copy = new CollisionMeshPoint[points.Count];
        var ids = new HashSet<int>();

        for (var i = 0; i < copy.Length; i++)
        {
            var point = points[i] ?? throw new ArgumentException($"Point {i} of a collision mesh is null.", nameof(points));

            if (point.Id < 0)
            {
                throw new ArgumentException($"Point {i} of a collision mesh has a negative id {point.Id}.", nameof(points));
            }

            if (!ids.Add(point.Id))
            {
                throw new ArgumentException($"Point {i} of a collision mesh repeats the id {point.Id}.", nameof(points));
            }

            if (!IsFinite(point.Position))
            {
                throw new ArgumentException($"Point {i} of a collision mesh has a position that is not finite.", nameof(points));
            }

            copy[i] = point;
        }

        return copy;
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
