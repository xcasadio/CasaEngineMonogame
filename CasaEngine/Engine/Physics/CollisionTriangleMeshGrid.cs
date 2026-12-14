namespace CasaEngine.Engine.Physics;

/// <summary>
/// Uniform grid over the horizontal bounds of a <see cref="CollisionTriangleMesh"/>: each cell lists
/// the triangles whose horizontal bounds, grown by the tolerance, touch it. Built once with the mesh;
/// a query allocates nothing.
/// </summary>
internal sealed class CollisionTriangleMeshGrid
{
    private const int MaxCellsPerAxis = 1024;

    private readonly float _originA;
    private readonly float _originB;
    private readonly float _inverseCellSize;
    private readonly int _width;
    private readonly int _depth;
    private readonly int[] _cellStart;
    private readonly int[] _cellTriangles;

    public CollisionTriangleMeshGrid(CollisionTriangleMesh mesh)
    {
        var tolerance = mesh.Tolerance;
        var min = mesh.HorizontalMin;
        var max = mesh.HorizontalMax;
        var extentA = MathF.Max(max.X - min.X, tolerance) + 2f * tolerance;
        var extentB = MathF.Max(max.Y - min.Y, tolerance) + 2f * tolerance;
        var triangleCount = mesh.TriangleCount;

        // About one triangle per cell on average.
        var cellSize = MathF.Sqrt(extentA * extentB / triangleCount);
        cellSize = MathF.Max(cellSize, MathF.Max(extentA, extentB) / (MaxCellsPerAxis - 1));
        CellSize = cellSize;

        _originA = min.X - tolerance;
        _originB = min.Y - tolerance;
        _inverseCellSize = 1f / cellSize;
        _width = Math.Clamp((int)MathF.Ceiling(extentA * _inverseCellSize), 1, MaxCellsPerAxis);
        _depth = Math.Clamp((int)MathF.Ceiling(extentB * _inverseCellSize), 1, MaxCellsPerAxis);

        var cellCount = _width * _depth;
        _cellStart = new int[cellCount + 1];

        for (var pass = 0; pass < 2; pass++)
        {
            var cursor = pass == 1 ? (int[])_cellStart.Clone() : null;

            for (var t = 0; t < triangleCount; t++)
            {
                var a0 = CellA(mesh.MinA[t] - tolerance);
                var a1 = CellA(mesh.MaxA[t] + tolerance);
                var b0 = CellB(mesh.MinB[t] - tolerance);
                var b1 = CellB(mesh.MaxB[t] + tolerance);

                for (var b = b0; b <= b1; b++)
                {
                    for (var a = a0; a <= a1; a++)
                    {
                        var cell = b * _width + a;

                        if (pass == 0)
                        {
                            _cellStart[cell + 1]++;
                        }
                        else
                        {
                            _cellTriangles[cursor[cell]++] = t;
                        }
                    }
                }
            }

            if (pass == 0)
            {
                for (var cell = 0; cell < cellCount; cell++)
                {
                    _cellStart[cell + 1] += _cellStart[cell];
                }

                _cellTriangles = new int[_cellStart[cellCount]];
            }
        }
    }

    public float CellSize { get; }

    /// <summary>Triangles listed in the cell containing (a, b), in increasing index order; empty outside the grid.</summary>
    public ReadOnlySpan<int> GetCell(float a, float b)
    {
        var fa = (a - _originA) * _inverseCellSize;
        var fb = (b - _originB) * _inverseCellSize;

        if (!(fa >= 0f) || !(fb >= 0f) || fa >= _width || fb >= _depth)
        {
            return ReadOnlySpan<int>.Empty;
        }

        var cell = (int)fb * _width + (int)fa;
        return new ReadOnlySpan<int>(_cellTriangles, _cellStart[cell], _cellStart[cell + 1] - _cellStart[cell]);
    }

    private int CellA(float a) => Math.Clamp((int)MathF.Floor((a - _originA) * _inverseCellSize), 0, _width - 1);

    private int CellB(float b) => Math.Clamp((int)MathF.Floor((b - _originB) * _inverseCellSize), 0, _depth - 1);
}
