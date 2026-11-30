using System.Globalization;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>
/// Per-triangle data of a <see cref="WalkMeshCollisionField"/>, in the field's own axes: <c>a</c> and <c>b</c> are the two
/// horizontal axes and <c>u</c> the up axis (see <see cref="WalkMeshCollisionField.HorizontalAxisA"/>).
/// </summary>
internal readonly struct WalkMeshTriangleData
{
    public WalkMeshTriangleData(
        float a0, float b0, float a1, float b1, float a2, float b2, float u0, float slopeA, float slopeB,
        Vector3 normal, int neighbor0, int neighbor1, int neighbor2, int id)
    {
        A0 = a0;
        B0 = b0;
        A1 = a1;
        B1 = b1;
        A2 = a2;
        B2 = b2;
        U0 = u0;
        SlopeA = slopeA;
        SlopeB = slopeB;
        Normal = normal;
        Neighbor0 = neighbor0;
        Neighbor1 = neighbor1;
        Neighbor2 = neighbor2;
        Id = id;
    }

    public float A0 { get; }
    public float B0 { get; }
    public float A1 { get; }
    public float B1 { get; }
    public float A2 { get; }
    public float B2 { get; }

    /// <summary>Up coordinate of the first vertex: the plane of the triangle passes through (A0, B0, U0).</summary>
    public float U0 { get; }

    /// <summary>Change of the plane height per unit along <c>a</c>.</summary>
    public float SlopeA { get; }

    /// <summary>Change of the plane height per unit along <c>b</c>.</summary>
    public float SlopeB { get; }

    /// <summary>Unit normal of the plane, in world axes, on the positive side of the up axis.</summary>
    public Vector3 Normal { get; }

    public int Neighbor0 { get; }
    public int Neighbor1 { get; }
    public int Neighbor2 { get; }
    public int Id { get; }

    public float VertexA(int corner) => corner switch { 0 => A0, 1 => A1, _ => A2 };

    public float VertexB(int corner) => corner switch { 0 => B0, 1 => B1, _ => B2 };

    public int Neighbor(int edge) => edge switch { 0 => Neighbor0, 1 => Neighbor1, _ => Neighbor2 };

    /// <summary>Height of the plane of the triangle above the horizontal point (<paramref name="a"/>, <paramref name="b"/>).</summary>
    public float HeightAt(float a, float b) => U0 + SlopeA * (a - A0) + SlopeB * (b - B0);
}

/// <summary>
/// <see cref="ICollisionField"/> backed by the triangles of a <see cref="WalkMeshAsset"/>: the ground under a point is the
/// plane of the triangle that holds the point horizontally, and its normal is the normal of that plane.
/// </summary>
/// <remarks>
/// <para>Axes: the up axis is the one declared by the asset. The two horizontal axes <c>a</c> and <c>b</c> are the axes that
/// follow it in the cyclic order X, Y, Z (up X: Y and Z; up Y: Z and X; up Z: X and Y), so that (a, b, up) is a right-handed
/// frame and a counter-clockwise triangle is counter-clockwise in the (a, b) plane.</para>
/// <para>Sampling follows the contract of <see cref="ICollisionField"/>: only the triangles whose plane is at the height of the
/// point or below it, within <c>maxDropDistance</c>, count; among them the nearest plane wins, then the smallest triangle id.
/// A search grid of triangle boxes, built once, keeps the sampling O(1) on average and allocation-free. A point on an edge of
/// a triangle is inside it. The sample reports <see cref="GroundSample.TriangleId"/> and the surface tag
/// <c>walkmesh:&lt;id&gt;</c>, and is always walkable: walls are the edges without neighbor, handled by
/// <see cref="WalkMeshLocator"/>.</para>
/// <para>The field itself is stateless. The state that follows a walker from triangle to triangle, and the entry locks, live in
/// <see cref="Locator"/>.</para>
/// </remarks>
public sealed class WalkMeshCollisionField : ICollisionField
{
    private const int MaxCellsPerAxis = 1024;

    private static readonly Color DebugEdgeColor = new(60, 170, 60);
    private static readonly Color DebugWallColor = new(230, 50, 50);
    private static readonly Color DebugLockedColor = new(240, 220, 40);

    private readonly WalkMeshTriangleData[] _triangles;
    private readonly string[] _surfaceTags;
    private readonly int[] _sortedIds;
    private readonly int[] _sortedIndices;
    private readonly float _windingSign;
    private readonly float _minA;
    private readonly float _minB;
    private readonly float _maxA;
    private readonly float _maxB;
    private readonly float _cellSize;
    private readonly int _cellsA;
    private readonly int _cellsB;
    private readonly int[] _cellStart;
    private readonly int[] _cellTriangles;

    public WalkMeshCollisionField(WalkMeshAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        Asset = asset;
        UpAxis = (int)asset.UpAxis;
        HorizontalAxisA = (UpAxis + 1) % 3;
        HorizontalAxisB = (UpAxis + 2) % 3;
        _windingSign = asset.Winding == WalkMeshWinding.Ccw ? 1f : -1f;

        var vertices = asset.Vertices;
        var source = asset.Triangles;
        var count = source.Length;
        _triangles = new WalkMeshTriangleData[count];
        _surfaceTags = new string[count];
        _sortedIds = new int[count];
        _sortedIndices = new int[count];

        _minA = float.MaxValue;
        _minB = float.MaxValue;
        _maxA = float.MinValue;
        _maxB = float.MinValue;

        for (var i = 0; i < count; i++)
        {
            var triangle = source[i];
            var v0 = vertices[triangle.Vertex0];
            var v1 = vertices[triangle.Vertex1];
            var v2 = vertices[triangle.Vertex2];
            double a0 = Component(v0, HorizontalAxisA), b0 = Component(v0, HorizontalAxisB), u0 = Component(v0, UpAxis);
            double a1 = Component(v1, HorizontalAxisA), b1 = Component(v1, HorizontalAxisB), u1 = Component(v1, UpAxis);
            double a2 = Component(v2, HorizontalAxisA), b2 = Component(v2, HorizontalAxisB), u2 = Component(v2, UpAxis);

            //  Geometric normal (v1 - v0) x (v2 - v0) in the right-handed (a, b, up) frame.
            double ea1 = a1 - a0, eb1 = b1 - b0, eu1 = u1 - u0;
            double ea2 = a2 - a0, eb2 = b2 - b0, eu2 = u2 - u0;
            var na = eb1 * eu2 - eu1 * eb2;
            var nb = eu1 * ea2 - ea1 * eu2;
            var nu = ea1 * eb2 - eb1 * ea2;
            var length = Math.Sqrt(na * na + nb * nb + nu * nu);
            var flip = nu < 0.0 ? -1.0 : 1.0;
            na *= flip / length;
            nb *= flip / length;
            nu *= flip / length;

            var normal = Vector3.Zero;
            SetComponent(ref normal, HorizontalAxisA, (float)na);
            SetComponent(ref normal, HorizontalAxisB, (float)nb);
            SetComponent(ref normal, UpAxis, (float)nu);

            _triangles[i] = new WalkMeshTriangleData(
                (float)a0, (float)b0, (float)a1, (float)b1, (float)a2, (float)b2,
                (float)u0, (float)(-na / nu), (float)(-nb / nu), normal,
                triangle.Neighbor0, triangle.Neighbor1, triangle.Neighbor2, triangle.Id);
            _surfaceTags[i] = "walkmesh:" + triangle.Id.ToString(CultureInfo.InvariantCulture);
            _sortedIds[i] = triangle.Id;
            _sortedIndices[i] = i;

            _minA = MathF.Min(_minA, MathF.Min((float)a0, MathF.Min((float)a1, (float)a2)));
            _minB = MathF.Min(_minB, MathF.Min((float)b0, MathF.Min((float)b1, (float)b2)));
            _maxA = MathF.Max(_maxA, MathF.Max((float)a0, MathF.Max((float)a1, (float)a2)));
            _maxB = MathF.Max(_maxB, MathF.Max((float)b0, MathF.Max((float)b1, (float)b2)));
        }

        Array.Sort(_sortedIds, _sortedIndices);

        double extentA = (double)_maxA - _minA;
        double extentB = (double)_maxB - _minB;
        var largest = Math.Max(extentA, extentB);
        var cell = extentA > 0.0 && extentB > 0.0 ? Math.Sqrt(extentA * extentB / count) : largest / count;
        cell = Math.Max(cell, largest / MaxCellsPerAxis);
        _cellSize = (float)cell;
        _cellsA = Math.Max(1, (int)Math.Floor(extentA / _cellSize) + 1);
        _cellsB = Math.Max(1, (int)Math.Floor(extentB / _cellSize) + 1);

        //  Two passes over the triangle boxes: count per cell, then fill (compressed rows).
        var cellCount = _cellsA * _cellsB;
        _cellStart = new int[cellCount + 1];
        _cellTriangles = [];
        int[] cursor = [];
        for (var pass = 0; pass < 2; pass++)
        {
            for (var i = 0; i < count; i++)
            {
                ref readonly var t = ref _triangles[i];
                var fromA = CellIndex(MathF.Min(t.A0, MathF.Min(t.A1, t.A2)), _minA, _cellsA);
                var toA = CellIndex(MathF.Max(t.A0, MathF.Max(t.A1, t.A2)), _minA, _cellsA);
                var fromB = CellIndex(MathF.Min(t.B0, MathF.Min(t.B1, t.B2)), _minB, _cellsB);
                var toB = CellIndex(MathF.Max(t.B0, MathF.Max(t.B1, t.B2)), _minB, _cellsB);
                for (var cb = fromB; cb <= toB; cb++)
                {
                    for (var ca = fromA; ca <= toA; ca++)
                    {
                        var cellIndex = cb * _cellsA + ca;
                        if (pass == 0)
                        {
                            _cellStart[cellIndex + 1]++;
                        }
                        else
                        {
                            _cellTriangles[cursor[cellIndex]++] = i;
                        }
                    }
                }
            }

            if (pass == 0)
            {
                for (var c = 0; c < cellCount; c++)
                {
                    _cellStart[c + 1] += _cellStart[c];
                }

                _cellTriangles = new int[_cellStart[cellCount]];
                cursor = new int[cellCount];
                Array.Copy(_cellStart, cursor, cellCount);
            }
        }

        Locator = new WalkMeshLocator(this);
    }

    /// <summary>The asset this field was built from.</summary>
    public WalkMeshAsset Asset { get; }

    /// <summary>Index (0 = X, 1 = Y, 2 = Z) of the vertical axis.</summary>
    public int UpAxis { get; }

    /// <summary>Index of the first horizontal axis: the one after <see cref="UpAxis"/> in the cyclic order X, Y, Z.</summary>
    public int HorizontalAxisA { get; }

    /// <summary>Index of the second horizontal axis.</summary>
    public int HorizontalAxisB { get; }

    /// <summary>Number of triangles.</summary>
    public int TriangleCount => _triangles.Length;

    /// <summary>
    /// Sense of a walk heading (see <see cref="GetHeadingDirection"/>): +1 on a counter-clockwise walk mesh, where a heading grows
    /// clockwise seen from +up, and -1 on a clockwise one, where it grows counter-clockwise. A clockwise mesh is the mirror
    /// image of a counter-clockwise one, so the behaviour of a walker on it is the exact mirror image too.
    /// </summary>
    public float HeadingSign => _windingSign;

    /// <summary>
    /// Components, along <see cref="HorizontalAxisA"/> and <see cref="HorizontalAxisB"/>, of the unit direction of the walk
    /// heading <paramref name="heading"/> (radians, zero along <c>a</c>): <c>a = cos h</c>, <c>b = -sin h</c> on a counter-clockwise
    /// mesh and <c>b = sin h</c> on a clockwise one (see <see cref="HeadingSign"/>).
    /// </summary>
    public void GetHeadingDirection(float heading, out float a, out float b)
    {
        a = MathF.Cos(heading);
        b = -_windingSign * MathF.Sin(heading);
    }

    /// <summary>The walk heading, in radians, of the horizontal direction (<paramref name="a"/>, <paramref name="b"/>); the inverse of <see cref="GetHeadingDirection"/>.</summary>
    public float GetHeadingOfDirection(float a, float b) => MathF.Atan2(-_windingSign * b, a);

    /// <summary>The state that follows a walker from triangle to triangle, and the entry locks of this walk mesh.</summary>
    public WalkMeshLocator Locator { get; }

    internal ReadOnlySpan<WalkMeshTriangleData> Triangles => _triangles;

    /// <summary>Gets the index, in the triangle array of the asset, of the triangle with the given id.</summary>
    public bool TryGetTriangleIndex(int triangleId, out int triangleIndex)
    {
        var position = Array.BinarySearch(_sortedIds, triangleId);
        if (position < 0)
        {
            triangleIndex = -1;
            return false;
        }

        triangleIndex = _sortedIndices[position];
        return true;
    }

    /// <summary>
    /// Height of the plane of the triangle <paramref name="triangleId"/> above the horizontal position of
    /// <paramref name="worldPosition"/>, extended beyond the triangle if the point is outside it.
    /// </summary>
    public float GetPlaneHeight(int triangleId, in Vector3 worldPosition)
    {
        if (!TryGetTriangleIndex(triangleId, out var index))
        {
            throw new ArgumentException($"Walk mesh '{Asset.Name}' has no triangle with id {triangleId}.", nameof(triangleId));
        }

        return _triangles[index].HeightAt(Component(worldPosition, HorizontalAxisA), Component(worldPosition, HorizontalAxisB));
    }

    /// <summary>Unit normal of the plane of the triangle <paramref name="triangleId"/>, on the positive side of the up axis.</summary>
    public Vector3 GetTriangleNormal(int triangleId) => _triangles[RequireIndex(triangleId)].Normal;

    /// <summary>Surface tag (<c>walkmesh:&lt;id&gt;</c>) of the triangle <paramref name="triangleId"/>, the one a ground sample reports.</summary>
    public string GetSurfaceTag(int triangleId) => _surfaceTags[RequireIndex(triangleId)];

    private int RequireIndex(int triangleId)
    {
        if (!TryGetTriangleIndex(triangleId, out var index))
        {
            throw new ArgumentException($"Walk mesh '{Asset.Name}' has no triangle with id {triangleId}.", nameof(triangleId));
        }

        return index;
    }

    /// <summary>
    /// Draws the walk mesh with <paramref name="drawer"/>: the edges that join two triangles in green (drawn once), the edges
    /// of a wall in red, and a triangle whose entry is locked with a yellow star from its centre to its corners.
    /// No allocation.
    /// </summary>
    public void DrawDebug(IPhysicsDebugDrawer drawer)
    {
        var vertices = Asset.Vertices;
        var triangles = Asset.Triangles;
        for (var i = 0; i < triangles.Length; i++)
        {
            var triangle = triangles[i];
            for (var edge = 0; edge < 3; edge++)
            {
                var neighbor = triangle.GetNeighbor(edge);
                if (neighbor != WalkMeshTriangle.NoNeighbor && neighbor < i)
                {
                    continue;
                }

                var from = vertices[triangle.GetVertex(edge)];
                var to = vertices[triangle.GetVertex((edge + 1) % 3)];
                drawer.DrawLine(ref from, ref to, neighbor == WalkMeshTriangle.NoNeighbor ? DebugWallColor : DebugEdgeColor);
            }

            if (Locator.IsEntryLocked(triangle.Id))
            {
                var centre = (vertices[triangle.Vertex0] + vertices[triangle.Vertex1] + vertices[triangle.Vertex2]) / 3f;
                for (var corner = 0; corner < 3; corner++)
                {
                    var to = vertices[triangle.GetVertex(corner)];
                    drawer.DrawLine(ref centre, ref to, DebugLockedColor);
                }
            }
        }
    }

    /// <inheritdoc />
    public bool TrySampleGround(in Vector3 worldPosition, float maxDropDistance, out GroundSample sample)
    {
        sample = default;

        var pa = Component(worldPosition, HorizontalAxisA);
        var pb = Component(worldPosition, HorizontalAxisB);
        if (pa < _minA || pa > _maxA || pb < _minB || pb > _maxB)
        {
            return false;
        }

        var pu = Component(worldPosition, UpAxis);
        var cellIndex = CellIndex(pb, _minB, _cellsB) * _cellsA + CellIndex(pa, _minA, _cellsA);

        var best = -1;
        var bestDelta = 0f;
        var bestId = 0;
        for (var slot = _cellStart[cellIndex]; slot < _cellStart[cellIndex + 1]; slot++)
        {
            var index = _cellTriangles[slot];
            ref readonly var t = ref _triangles[index];
            if (!Contains(in t, pa, pb))
            {
                continue;
            }

            var delta = pu - t.HeightAt(pa, pb);
            if (delta < 0f || delta > maxDropDistance)
            {
                continue;
            }

            if (best < 0 || delta < bestDelta || (delta == bestDelta && t.Id < bestId))
            {
                best = index;
                bestDelta = delta;
                bestId = t.Id;
            }
        }

        if (best < 0)
        {
            return false;
        }

        ref readonly var found = ref _triangles[best];
        sample = new GroundSample(pu - bestDelta, found.Normal, true, _surfaceTags[best], found.Id);
        return true;
    }

    /// <summary>
    /// Side of the horizontal point (<paramref name="a"/>, <paramref name="b"/>) relative to the edge <paramref name="edge"/>
    /// of the triangle: positive inside (the side of the declared winding), zero on the edge, negative outside.
    /// </summary>
    internal float EdgeSide(in WalkMeshTriangleData triangle, int edge, float a, float b)
    {
        var next = edge == 2 ? 0 : edge + 1;
        var fromA = triangle.VertexA(edge);
        var fromB = triangle.VertexB(edge);
        var cross = (triangle.VertexA(next) - fromA) * (b - fromB) - (triangle.VertexB(next) - fromB) * (a - fromA);
        return cross * _windingSign;
    }

    private bool Contains(in WalkMeshTriangleData triangle, float a, float b)
        => EdgeSide(in triangle, 0, a, b) >= 0f && EdgeSide(in triangle, 1, a, b) >= 0f && EdgeSide(in triangle, 2, a, b) >= 0f;

    private int CellIndex(float coordinate, float min, int cells)
    {
        var cell = (int)MathF.Floor((coordinate - min) / _cellSize);
        return cell < 0 ? 0 : cell >= cells ? cells - 1 : cell;
    }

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
            case 0:
                v.X = value;
                break;
            case 1:
                v.Y = value;
                break;
            default:
                v.Z = value;
                break;
        }
    }
}
