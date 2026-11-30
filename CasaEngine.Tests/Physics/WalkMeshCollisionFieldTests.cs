using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

public sealed class WalkMeshCollisionFieldTests
{
    private const float Tolerance = 1e-4f;

    //  Square of side 2 split along its diagonal. Triangle id 10 is (0,0) (2,0) (2,2), id 11 is (0,0) (2,2) (0,2): both
    //  counter-clockwise seen from +Z. Edge 2 of id 10 and edge 0 of id 11 are the diagonal; the others are walls.
    private const string SquareTriangles =
        "[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10}," +
        "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]";

    private const string SquareTrianglesCw =
        "[{\"indices\":[0,2,1],\"neighbors\":[1,-1,-1],\"id\":10}," +
        "{\"indices\":[0,3,2],\"neighbors\":[-1,-1,0],\"id\":11}]";

    private static WalkMeshAsset Parse(string json) => WalkMeshAsset.Parse(json, "meshes/test.walkmesh");

    private static WalkMeshCollisionField FlatSquare()
        => new(Parse("{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[2,0,0],[2,2,0],[0,2,0]],\"triangles\":" + SquareTriangles + "}"));

    //  Same square, rising by 0.5 per unit along X: plane z = 0.5 x.
    private static WalkMeshCollisionField SlopedSquare()
        => new(Parse("{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[2,0,1],[2,2,1],[0,2,0]],\"triangles\":" + SquareTriangles + "}"));

    //  Two squares of two triangles each, one at z = 0 (ids 20, 21) and one at z = 3 (ids 30, 31), not connected.
    private static WalkMeshCollisionField StackedFloors()
        => new(Parse(
            "{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[2,0,0],[2,2,0],[0,2,0],[0,0,3],[2,0,3],[2,2,3],[0,2,3]]," +
            "\"triangles\":[" +
            "{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":20}," +
            "{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":21}," +
            "{\"indices\":[4,5,6],\"neighbors\":[-1,-1,3],\"id\":30}," +
            "{\"indices\":[4,6,7],\"neighbors\":[2,-1,-1],\"id\":31}]}"));

    private static void AssertSample(
        ICollisionField field, Vector3 position, float maxDrop, float height, int triangleId, Vector3? normal = null)
    {
        Assert.True(field.TrySampleGround(position, maxDrop, out var sample));
        Assert.True(sample.HasGround);
        Assert.True(sample.IsWalkable);
        Assert.Equal(height, sample.GroundHeight, Tolerance);
        Assert.Equal(triangleId, sample.TriangleId);
        Assert.Equal("walkmesh:" + triangleId, sample.SurfaceTag);
        if (normal.HasValue)
        {
            Assert.Equal(normal.Value.X, sample.Normal.X, Tolerance);
            Assert.Equal(normal.Value.Y, sample.Normal.Y, Tolerance);
            Assert.Equal(normal.Value.Z, sample.Normal.Z, Tolerance);
        }
    }

    [Fact]
    public void Sample_OnAFlatMesh_ReportsTheHeightTheNormalAndTheTriangle()
    {
        var field = FlatSquare();

        AssertSample(field, new Vector3(1.5f, 0.5f, 2f), 10f, 0f, 10, Vector3.UnitZ);
        AssertSample(field, new Vector3(0.5f, 1.5f, 2f), 10f, 0f, 11, Vector3.UnitZ);
    }

    [Fact]
    public void Sample_OnASlope_ReportsThePlaneHeightAndNormal()
    {
        var field = SlopedSquare();
        var expected = new Vector3(-0.5f, 0f, 1f);
        expected.Normalize();

        AssertSample(field, new Vector3(1f, 0.25f, 5f), 10f, 0.5f, 10, expected);
        AssertSample(field, new Vector3(1.5f, 1.75f, 5f), 10f, 0.75f, 11, expected);
    }

    [Fact]
    public void Sample_ReadsThePlaneAtTheValueOfTheAsset_NotAtTheVertexHeightOfTheCell()
    {
        //  Plane z = 0.5 x + 0.25 y through (0,0,0), (2,0,1), (0,2,0.5), (2,2,1.5).
        var field = new WalkMeshCollisionField(Parse(
            "{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[2,0,1],[2,2,1.5],[0,2,0.5]],\"triangles\":" + SquareTriangles + "}"));

        AssertSample(field, new Vector3(1.2f, 0.7f, 3f), 10f, 0.6f + 0.175f, 10);
    }

    [Fact]
    public void Sample_ABovePointOnAnEdge_IsInsideAndTheSmallestIdWins()
    {
        var field = FlatSquare();

        //  (1,1) is on the diagonal shared by ids 10 and 11, and both planes are at the same distance.
        AssertSample(field, new Vector3(1f, 1f, 0f), 1f, 0f, 10);
    }

    [Fact]
    public void Sample_OutsideTheSurface_HasNoGround()
    {
        var field = FlatSquare();

        Assert.False(field.TrySampleGround(new Vector3(-0.1f, 1f, 1f), 10f, out var sample));
        Assert.False(sample.HasGround);
        Assert.False(sample.IsWalkable);
        Assert.Equal(GroundSample.NoTriangle, sample.TriangleId);
        Assert.False(field.TrySampleGround(new Vector3(1f, 2.1f, 1f), 10f, out _));
        Assert.False(field.TrySampleGround(new Vector3(5f, 5f, 1f), 10f, out _));
    }

    [Fact]
    public void Sample_FollowsTheDropDistanceContract()
    {
        var field = FlatSquare();

        //  Exactly on the plane: ground. Below it: none. Above, within and beyond maxDropDistance.
        Assert.True(field.TrySampleGround(new Vector3(1.5f, 0.5f, 0f), 0f, out _));
        Assert.False(field.TrySampleGround(new Vector3(1.5f, 0.5f, -0.01f), 10f, out _));
        Assert.True(field.TrySampleGround(new Vector3(1.5f, 0.5f, 0.5f), 0.5f, out _));
        Assert.False(field.TrySampleGround(new Vector3(1.5f, 0.5f, 0.5f), 0.4f, out var beyond));
        Assert.False(beyond.HasGround);
    }

    [Fact]
    public void Sample_JustBelowTheUpperFloor_ReturnsTheLowerFloor()
    {
        var field = StackedFloors();

        AssertSample(field, new Vector3(1.5f, 0.5f, 2.99f), 10f, 0f, 20);
        AssertSample(field, new Vector3(1.5f, 0.5f, 3f), 10f, 3f, 30);
        AssertSample(field, new Vector3(1.5f, 0.5f, 4f), 10f, 3f, 30);
        Assert.False(field.TrySampleGround(new Vector3(1.5f, 0.5f, -1f), 10f, out _));
    }

    [Fact]
    public void Sample_FarAboveTheLowerFloor_BeyondMaxDropDistance_HasNoGround()
    {
        var field = StackedFloors();

        //  Below the upper floor, the lower one is 2.99 under the point: out of a 1.0 drop.
        Assert.False(field.TrySampleGround(new Vector3(1.5f, 0.5f, 2.99f), 1f, out var sample));
        Assert.False(sample.HasGround);
    }

    [Fact]
    public void Sample_OnCoincidentPlanes_TheSmallestIdWins()
    {
        var field = new WalkMeshCollisionField(Parse(
            "{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[2,0,0],[0,2,0],[0,0,0],[2,0,0],[0,2,0]],\"triangles\":[" +
            "{\"indices\":[0,1,2],\"neighbors\":[-1,-1,-1],\"id\":7}," +
            "{\"indices\":[3,4,5],\"neighbors\":[-1,-1,-1],\"id\":3}]}"));

        AssertSample(field, new Vector3(0.5f, 0.5f, 1f), 10f, 0f, 3);
    }

    [Fact]
    public void Sample_WithAClockwiseMesh_GivesTheSameResultAsTheCounterClockwiseOne()
    {
        var clockwise = new WalkMeshCollisionField(Parse(
            "{\"up_axis\":\"z\",\"winding\":\"cw\",\"vertices\":[[0,0,0],[2,0,1],[2,2,1],[0,2,0]],\"triangles\":" + SquareTrianglesCw + "}"));
        var expected = new Vector3(-0.5f, 0f, 1f);
        expected.Normalize();

        AssertSample(clockwise, new Vector3(1f, 0.25f, 5f), 10f, 0.5f, 10, expected);

        Assert.True(clockwise.Locator.TryWalk(10, new Vector3(1.5f, 0.5f, 0f), new Vector3(0.5f, 1.5f, 0f), out var result));
        Assert.Equal(11, result.TriangleId);
        Assert.Equal(0.25f, result.GroundHeight, Tolerance);

        Assert.False(clockwise.Locator.TryWalk(10, new Vector3(1.5f, 0.5f, 0f), new Vector3(3f, 0.5f, 0f), out result));
        Assert.Equal(10, result.TriangleId);
    }

    [Fact]
    public void Sample_WithYUp_UsesTheCyclicHorizontalAxesAndTheUpNormal()
    {
        //  Counter-clockwise seen from +Y in a right-handed frame: horizontal axes (Z, X).
        var field = new WalkMeshCollisionField(Parse(
            "{\"up_axis\":\"y\",\"vertices\":[[0,1,0],[0,1,2],[2,3,0]],\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,-1],\"id\":4}]}"));

        Assert.Equal(1, field.UpAxis);
        Assert.Equal(2, field.HorizontalAxisA);
        Assert.Equal(0, field.HorizontalAxisB);

        //  The plane is y = 1 + x. At (x 0.5, z 0.5): 1.5.
        var expected = new Vector3(-1f, 1f, 0f);
        expected.Normalize();
        AssertSample(field, new Vector3(0.5f, 4f, 0.5f), 10f, 1.5f, 4, expected);
    }

    [Fact]
    public void Walk_InsideTheSameTriangle_Arrives()
    {
        var field = SlopedSquare();

        Assert.True(field.Locator.TryWalk(10, new Vector3(1.5f, 0.5f, 0f), new Vector3(1.8f, 0.3f, 0f), out var result));
        Assert.True(result.Arrived);
        Assert.Equal(10, result.TriangleId);
        Assert.Equal(0.9f, result.GroundHeight, Tolerance);
        Assert.Equal(-1, result.WallEdge);
        Assert.Equal(0, result.WallSide);
    }

    [Fact]
    public void Walk_AcrossAnEdge_EndsInTheNeighborWithItsHeight()
    {
        var field = SlopedSquare();

        Assert.True(field.Locator.TryWalk(10, new Vector3(1.5f, 0.5f, 0f), new Vector3(0.5f, 1.5f, 0f), out var result));
        Assert.Equal(11, result.TriangleId);
        Assert.Equal(0.25f, result.GroundHeight, Tolerance);

        //  And back.
        Assert.True(field.Locator.TryWalk(11, new Vector3(0.5f, 1.5f, 0f), new Vector3(1.5f, 0.5f, 0f), out result));
        Assert.Equal(10, result.TriangleId);
    }

    [Fact]
    public void Walk_ToAPointOnTheSharedEdge_IsInsideWhereItStarted()
    {
        var field = FlatSquare();

        Assert.True(field.Locator.TryWalk(10, new Vector3(1.5f, 0.5f, 0f), new Vector3(1f, 1f, 0f), out var result));
        Assert.Equal(10, result.TriangleId);
    }

    [Fact]
    public void Walk_IntoAWallPerpendicularToTheDisplacement_ReportsSidePlusOne()
    {
        var field = FlatSquare();

        //  Edge 1 of id 10 runs from (2,0) to (2,2); the displacement (+1.5, 0) is exactly perpendicular to it.
        Assert.False(field.Locator.TryWalk(10, new Vector3(1.5f, 0.5f, 0f), new Vector3(3f, 0.5f, 0f), out var result));
        Assert.False(result.Arrived);
        Assert.Equal(10, result.TriangleId);
        Assert.Equal(1, result.WallEdge);
        Assert.Equal(1, result.WallSide);
    }

    [Fact]
    public void Walk_IntoAWall_ReportsTheSideOfTheDisplacementAlongTheEdge()
    {
        var field = FlatSquare();

        //  Edge 1 of id 11 runs from (2,2) to (0,2), direction (-1, 0). Going up and to the right opposes it...
        Assert.False(field.Locator.TryWalk(11, new Vector3(1f, 1.5f, 0f), new Vector3(1.5f, 3f, 0f), out var result));
        Assert.Equal(11, result.TriangleId);
        Assert.Equal(1, result.WallEdge);
        Assert.Equal(-1, result.WallSide);

        //  ...and going up and to the left follows it.
        Assert.False(field.Locator.TryWalk(11, new Vector3(1f, 1.5f, 0f), new Vector3(0.5f, 3f, 0f), out result));
        Assert.Equal(1, result.WallEdge);
        Assert.Equal(1, result.WallSide);
    }

    [Fact]
    public void Walk_AcrossATriangleThenIntoAWall_StopsInTheLastTriangle()
    {
        var field = FlatSquare();

        //  Starts in 10, crosses the diagonal into 11, then leaves through the wall x = 0.
        Assert.False(field.Locator.TryWalk(10, new Vector3(1.5f, 0.5f, 0f), new Vector3(-1f, 1.5f, 0f), out var result));
        Assert.Equal(11, result.TriangleId);
        Assert.Equal(2, result.WallEdge);
    }

    [Fact]
    public void Walk_IntoALockedTriangle_IsAWall_ButLeavingItIsNot()
    {
        var field = FlatSquare();
        var locator = field.Locator;
        Assert.False(locator.IsEntryLocked(11));

        locator.SetEntryLocked(11, true);
        Assert.True(locator.IsEntryLocked(11));
        Assert.False(locator.TryWalk(10, new Vector3(1.5f, 0.5f, 0f), new Vector3(0.5f, 1.5f, 0f), out var result));
        Assert.Equal(10, result.TriangleId);
        Assert.Equal(2, result.WallEdge);

        //  Leaving the locked triangle is free, and so is walking inside it.
        Assert.True(locator.TryWalk(11, new Vector3(0.5f, 1.5f, 0f), new Vector3(1.5f, 0.5f, 0f), out result));
        Assert.Equal(10, result.TriangleId);
        Assert.True(locator.TryWalk(11, new Vector3(0.5f, 1.5f, 0f), new Vector3(0.6f, 1.6f, 0f), out result));
        Assert.Equal(11, result.TriangleId);

        locator.SetEntryLocked(11, false);
        Assert.True(locator.TryWalk(10, new Vector3(1.5f, 0.5f, 0f), new Vector3(0.5f, 1.5f, 0f), out result));
        Assert.Equal(11, result.TriangleId);
    }

    [Fact]
    public void Locator_WithAnUnknownTriangleId_IsRejected()
    {
        var field = FlatSquare();

        Assert.Throws<ArgumentException>(() => field.Locator.SetEntryLocked(99, true));
        Assert.Throws<ArgumentException>(() => field.Locator.TryWalk(99, Vector3.Zero, Vector3.Zero, out _));
        Assert.Throws<ArgumentException>(() => field.GetPlaneHeight(99, Vector3.Zero));
        Assert.True(field.TryGetTriangleIndex(11, out var index));
        Assert.Equal(1, index);
        Assert.False(field.TryGetTriangleIndex(12, out _));
    }

    [Fact]
    public void Walk_OnALargeMesh_FindsTheRightTriangleThroughTheSearchGrid()
    {
        //  A 20 x 20 grid of unit squares, two triangles each, at z = x + 2 y. Ids are the triangle index + 100.
        const int cells = 20;
        var vertices = new List<string>();
        for (var y = 0; y <= cells; y++)
        {
            for (var x = 0; x <= cells; x++)
            {
                vertices.Add($"[{x},{y},{x + 2 * y}]");
            }
        }

        string Neighbor(int index) => index.ToString();
        var triangles = new List<string>();
        for (var y = 0; y < cells; y++)
        {
            for (var x = 0; x < cells; x++)
            {
                var v00 = y * (cells + 1) + x;
                var v10 = v00 + 1;
                var v01 = v00 + cells + 1;
                var v11 = v01 + 1;
                var lower = (y * cells + x) * 2;
                var upper = lower + 1;
                //  Lower: (x,y) (x+1,y) (x+1,y+1); edge 2 is the diagonal. Upper: (x,y) (x+1,y+1) (x,y+1); edge 0 is the diagonal.
                var lowerRight = x + 1 < cells ? Neighbor((y * cells + x + 1) * 2 + 1) : "-1";
                var lowerBottom = y > 0 ? Neighbor(((y - 1) * cells + x) * 2 + 1) : "-1";
                var upperTop = y + 1 < cells ? Neighbor(((y + 1) * cells + x) * 2) : "-1";
                var upperLeft = x > 0 ? Neighbor((y * cells + x - 1) * 2) : "-1";
                //  Lower edge 0 (v0-v1, bottom) is shared with the upper triangle of the cell below; edge 1 (right) with the
                //  upper triangle of the cell on the right.
                triangles.Add($"{{\"indices\":[{v00},{v10},{v11}],\"neighbors\":[{lowerBottom},{lowerRight},{upper}],\"id\":{lower + 100}}}");
                //  Upper edge 1 (v1-v2, top) is shared with the lower triangle of the cell above; edge 2 (left) with the lower
                //  triangle of the cell on the left.
                triangles.Add($"{{\"indices\":[{v00},{v11},{v01}],\"neighbors\":[{lower},{upperTop},{upperLeft}],\"id\":{upper + 100}}}");
            }
        }

        var field = new WalkMeshCollisionField(Parse(
            $"{{\"up_axis\":\"z\",\"vertices\":[{string.Join(",", vertices)}],\"triangles\":[{string.Join(",", triangles)}]}}"));

        //  Cell (13, 6), lower triangle (x > y inside the cell).
        AssertSample(field, new Vector3(13.7f, 6.2f, 100f), 200f, 13.7f + 2 * 6.2f, (6 * cells + 13) * 2 + 100);
        AssertSample(field, new Vector3(13.2f, 6.7f, 100f), 200f, 13.2f + 2 * 6.7f, (6 * cells + 13) * 2 + 1 + 100);

        //  A walk from the lower-left corner of the mesh to the far corner crosses many triangles.
        Assert.True(field.Locator.TryWalk(100, new Vector3(0.7f, 0.2f, 0f), new Vector3(19.7f, 18.2f, 0f), out var result));
        Assert.Equal((18 * cells + 19) * 2 + 100, result.TriangleId);
        Assert.Equal(19.7f + 2 * 18.2f, result.GroundHeight, 1e-3f);
    }

    [Fact]
    public void SamplingAndWalking_DoNotAllocate()
    {
        var field = StackedFloors();
        var locator = field.Locator;
        var from = new Vector3(0.5f, 1.5f, 0f);
        var to = new Vector3(1.5f, 0.5f, 0f);
        var sink = 0f;

        //  Warm up so that the code is compiled before the measure.
        field.TrySampleGround(new Vector3(1f, 0.5f, 2.99f), 10f, out _);
        locator.TryWalk(21, from, to, out _);

        var before = AllocationWindow.Start();
        for (var i = 0; i < 1000; i++)
        {
            field.TrySampleGround(new Vector3(1f, 0.5f, 2.99f), 10f, out var sample);
            sink += sample.GroundHeight;
            locator.TryWalk(21, from, to, out var result);
            sink += result.GroundHeight;
            locator.TryWalk(20, to, new Vector3(5f, 0.5f, 0f), out result);
            sink += result.WallSide;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(sink >= 0f);
    }

    [Fact]
    public void GroundSample_WithoutAWalkMesh_ReportsNoTriangle()
    {
        var grid = new HeightGridCollisionField(Vector3.Zero, 1f, 2, 2, [0f, 0f, 0f, 0f]);

        Assert.True(grid.TrySampleGround(new Vector3(0.5f, 1f, 0.5f), 2f, out var sample));
        Assert.Equal(GroundSample.NoTriangle, sample.TriangleId);
        Assert.Equal(-1, new GroundSample(0f, Vector3.Up, true, null).TriangleId);
        Assert.Equal(-1, default(GroundSample).TriangleId);
        Assert.Equal(0, new GroundSample(0f, Vector3.Up, true, null, 0).TriangleId);
        Assert.Equal(int.MaxValue, new GroundSample(0f, Vector3.Up, true, null, int.MaxValue).TriangleId);
    }

    [Fact]
    public void Field_ForwardsTheMaskedSampleToTheUnmaskedOne()
    {
        ICollisionField field = FlatSquare();

        Assert.True(field.TrySampleGround(new Vector3(1.5f, 0.5f, 1f), 2f, 0xFFu, out var sample));
        Assert.Equal(10, sample.TriangleId);
    }

    [Fact]
    public void ZeroLengthSegment_IsRefusedAtLoad()
    {
        var exception = Assert.Throws<InvalidDataException>(() => Parse(
            "{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[2,0,0],[2,2,0],[0,2,0]],\"triangles\":" + SquareTriangles +
            ",\"segments\":[{\"start\":[1,1,0],\"end\":[1,1,0],\"id\":1}]}"));
        Assert.Contains("segment 0", exception.Message);
        Assert.Contains("length of zero", exception.Message);
    }
}
