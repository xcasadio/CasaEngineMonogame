using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Physics.TriangleMeshTestData;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// The merged triangle field (ADR-0282): sampling with stacked floors, the heading walk of its locator and the entry locks.
/// Triangle identifiers are indices.
/// </summary>
public sealed class TriangleMeshCollisionFieldWalkTests
{
    private const float Tolerance = 1e-4f;

    private static TriangleMeshCollisionField Field(CollisionTriangleMesh mesh) => new(mesh);

    private static void AssertSample(
        ICollisionField field, Vector3 position, float maxDrop, float height, int triangle, Vector3? normal = null)
    {
        Assert.True(field.TrySampleGround(position, maxDrop, out var sample));
        Assert.True(sample.HasGround);
        Assert.True(sample.IsWalkable);
        Assert.Equal(height, sample.GroundHeight, Tolerance);
        Assert.Equal(triangle, sample.TriangleId);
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
        var field = Field(FlatSquare());

        AssertSample(field, new Vector3(1.5f, 0.5f, 2f), 10f, 0f, 0, Vector3.UnitZ);
        AssertSample(field, new Vector3(0.5f, 1.5f, 2f), 10f, 0f, 1, Vector3.UnitZ);
    }

    [Fact]
    public void Sample_OnASlope_ReportsThePlaneHeightAndNormal()
    {
        var field = Field(SlopedSquare());
        var expected = new Vector3(-0.5f, 0f, 1f);
        expected.Normalize();

        AssertSample(field, new Vector3(1f, 0.25f, 5f), 10f, 0.5f, 0, expected);
        AssertSample(field, new Vector3(1.5f, 1.75f, 5f), 10f, 0.75f, 1, expected);
    }

    [Fact]
    public void Sample_ReadsThePlaneAtTheValueOfTheMesh_NotAtTheVertexHeightOfTheCell()
    {
        //  Plane z = 0.5 x + 0.25 y through (0,0,0), (2,0,1), (0,2,0.5), (2,2,1.5).
        var field = Field(BuildZUp([new(0, 0, 0), new(2, 0, 1), new(2, 2, 1.5f), new(0, 2, 0.5f)], SquareTriangles));

        AssertSample(field, new Vector3(1.2f, 0.7f, 3f), 10f, 0.6f + 0.175f, 0);
    }

    [Fact]
    public void Sample_ABovePointOnAnEdge_IsInsideAndTheLowestIndexWins()
    {
        var field = Field(FlatSquare());

        //  (1,1) is on the diagonal shared by triangles 0 and 1, and both planes are at the same distance.
        AssertSample(field, new Vector3(1f, 1f, 0f), 1f, 0f, 0);
    }

    [Fact]
    public void Sample_OutsideTheSurface_HasNoGround()
    {
        var field = Field(FlatSquare());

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
        var field = Field(FlatSquare());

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
        var field = Field(StackedFloors());

        AssertSample(field, new Vector3(1.5f, 0.5f, 2.99f), 10f, 0f, 0);
        AssertSample(field, new Vector3(1.5f, 0.5f, 3f), 10f, 3f, 2);
        AssertSample(field, new Vector3(1.5f, 0.5f, 4f), 10f, 3f, 2);
        Assert.False(field.TrySampleGround(new Vector3(1.5f, 0.5f, -1f), 10f, out _));
    }

    [Fact]
    public void Sample_FarAboveTheLowerFloor_BeyondMaxDropDistance_HasNoGround()
    {
        var field = Field(StackedFloors());

        //  Below the upper floor, the lower one is 2.99 under the point: out of a 1.0 drop.
        Assert.False(field.TrySampleGround(new Vector3(1.5f, 0.5f, 2.99f), 1f, out var sample));
        Assert.False(sample.HasGround);
    }

    [Fact]
    public void Sample_OnCoincidentPlanes_TheLowestIndexWins()
    {
        var field = Field(BuildZUp(
            [new(0, 0, 0), new(2, 0, 0), new(0, 2, 0), new(0, 0, 0), new(2, 0, 0), new(0, 2, 0)],
            [[0, 1, 2, -1, -1, -1], [3, 4, 5, -1, -1, -1]]));

        AssertSample(field, new Vector3(0.5f, 0.5f, 1f), 10f, 0f, 0);
    }

    [Fact]
    public void Sample_WithAClockwiseMesh_GivesTheSameResultAsTheCounterClockwiseOne()
    {
        var clockwise = Field(BuildZUp([new(0, 0, 0), new(2, 0, 1), new(2, 2, 1), new(0, 2, 0)], SquareTrianglesClockwise));
        var expected = new Vector3(-0.5f, 0f, 1f);
        expected.Normalize();

        AssertSample(clockwise, new Vector3(1f, 0.25f, 5f), 10f, 0.5f, 0, expected);

        Assert.True(clockwise.Locator.TryWalk(0, new Vector3(1.5f, 0.5f, 0f), new Vector3(0.5f, 1.5f, 0f), out var result));
        Assert.Equal(1, result.TriangleId);
        Assert.Equal(0.25f, result.GroundHeight, Tolerance);

        Assert.False(clockwise.Locator.TryWalk(0, new Vector3(1.5f, 0.5f, 0f), new Vector3(3f, 0.5f, 0f), out result));
        Assert.Equal(0, result.TriangleId);
    }

    [Fact]
    public void Sample_WithYUp_UsesTheUpNormal_AndTheHeadingAxesFollowTheUpAxisInTheCycle()
    {
        //  Counter-clockwise seen from +Y in a right-handed frame: heading axes (Z, X), horizontal axes of the mesh (X, Z).
        var field = Field(Build(Vector3.UnitY, [new(0, 1, 0), new(0, 1, 2), new(2, 3, 0)], [[0, 1, 2, -1, -1, -1]]));

        Assert.Equal(1, field.UpAxis);
        Assert.Equal(2, field.HeadingAxisA);
        Assert.Equal(0, field.HeadingAxisB);

        //  The plane is y = 1 + x. At (x 0.5, z 0.5): 1.5.
        var expected = new Vector3(-1f, 1f, 0f);
        expected.Normalize();
        AssertSample(field, new Vector3(0.5f, 4f, 0.5f), 10f, 1.5f, 0, expected);
    }

    [Fact]
    public void TheHeadingSignFollowsTheWindingOfTheMesh_AndTheDirectionRoundTrips()
    {
        var counterClockwise = Field(FlatSquare());
        var clockwise = Field(BuildZUp([new(0, 0, 0), new(2, 0, 0), new(2, 2, 0), new(0, 2, 0)], SquareTrianglesClockwise));

        Assert.Equal(1f, counterClockwise.HeadingSign);
        Assert.Equal(-1f, clockwise.HeadingSign);

        counterClockwise.GetHeadingDirection(MathF.PI / 2f, out var a, out var b);
        Assert.Equal(0f, a, Tolerance);
        Assert.Equal(-1f, b, Tolerance);
        clockwise.GetHeadingDirection(MathF.PI / 2f, out a, out b);
        Assert.Equal(0f, a, Tolerance);
        Assert.Equal(1f, b, Tolerance);

        foreach (var field in new[] { counterClockwise, clockwise })
        {
            field.GetHeadingDirection(0.7f, out a, out b);
            Assert.Equal(0.7f, field.GetHeadingOfDirection(a, b), Tolerance);
        }
    }

    [Fact]
    public void Walk_InsideTheSameTriangle_Arrives()
    {
        var field = Field(SlopedSquare());

        Assert.True(field.Locator.TryWalk(0, new Vector3(1.5f, 0.5f, 0f), new Vector3(1.8f, 0.3f, 0f), out var result));
        Assert.True(result.Arrived);
        Assert.Equal(0, result.TriangleId);
        Assert.Equal(0.9f, result.GroundHeight, Tolerance);
        Assert.Equal(-1, result.WallEdge);
        Assert.Equal(0, result.WallSide);
    }

    [Fact]
    public void Walk_AcrossAnEdge_EndsInTheNeighbourWithItsHeight()
    {
        var field = Field(SlopedSquare());

        Assert.True(field.Locator.TryWalk(0, new Vector3(1.5f, 0.5f, 0f), new Vector3(0.5f, 1.5f, 0f), out var result));
        Assert.Equal(1, result.TriangleId);
        Assert.Equal(0.25f, result.GroundHeight, Tolerance);

        //  And back.
        Assert.True(field.Locator.TryWalk(1, new Vector3(0.5f, 1.5f, 0f), new Vector3(1.5f, 0.5f, 0f), out result));
        Assert.Equal(0, result.TriangleId);
    }

    [Fact]
    public void Walk_ToAPointOnTheSharedEdge_IsInsideWhereItStarted()
    {
        var field = Field(FlatSquare());

        Assert.True(field.Locator.TryWalk(0, new Vector3(1.5f, 0.5f, 0f), new Vector3(1f, 1f, 0f), out var result));
        Assert.Equal(0, result.TriangleId);
    }

    [Fact]
    public void Walk_IntoAWallPerpendicularToTheDisplacement_ReportsSidePlusOne()
    {
        var field = Field(FlatSquare());

        //  Edge 1 of triangle 0 runs from (2,0) to (2,2); the displacement (+1.5, 0) is exactly perpendicular to it.
        Assert.False(field.Locator.TryWalk(0, new Vector3(1.5f, 0.5f, 0f), new Vector3(3f, 0.5f, 0f), out var result));
        Assert.False(result.Arrived);
        Assert.Equal(0, result.TriangleId);
        Assert.Equal(1, result.WallEdge);
        Assert.Equal(1, result.WallSide);
    }

    [Fact]
    public void Walk_IntoAWall_ReportsTheSideOfTheDisplacementAlongTheEdge()
    {
        var field = Field(FlatSquare());

        //  Edge 1 of triangle 1 runs from (2,2) to (0,2), direction (-1, 0). Going up and to the right opposes it...
        Assert.False(field.Locator.TryWalk(1, new Vector3(1f, 1.5f, 0f), new Vector3(1.5f, 3f, 0f), out var result));
        Assert.Equal(1, result.TriangleId);
        Assert.Equal(1, result.WallEdge);
        Assert.Equal(-1, result.WallSide);

        //  ...and going up and to the left follows it.
        Assert.False(field.Locator.TryWalk(1, new Vector3(1f, 1.5f, 0f), new Vector3(0.5f, 3f, 0f), out result));
        Assert.Equal(1, result.WallEdge);
        Assert.Equal(1, result.WallSide);
    }

    [Fact]
    public void Walk_AcrossATriangleThenIntoAWall_StopsInTheLastTriangle()
    {
        var field = Field(FlatSquare());

        //  Starts in 0, crosses the diagonal into 1, then leaves through the wall x = 0.
        Assert.False(field.Locator.TryWalk(0, new Vector3(1.5f, 0.5f, 0f), new Vector3(-1f, 1.5f, 0f), out var result));
        Assert.Equal(1, result.TriangleId);
        Assert.Equal(2, result.WallEdge);
    }

    [Fact]
    public void Walk_IntoALockedTriangle_IsAWall_ButLeavingItIsNot()
    {
        var field = Field(FlatSquare());
        var locator = field.Locator;
        Assert.False(locator.IsEntryLocked(1));

        locator.SetEntryLocked(1, true);
        Assert.True(locator.IsEntryLocked(1));
        Assert.False(locator.TryWalk(0, new Vector3(1.5f, 0.5f, 0f), new Vector3(0.5f, 1.5f, 0f), out var result));
        Assert.Equal(0, result.TriangleId);
        Assert.Equal(2, result.WallEdge);

        //  Leaving the locked triangle is free, and so is walking inside it.
        Assert.True(locator.TryWalk(1, new Vector3(0.5f, 1.5f, 0f), new Vector3(1.5f, 0.5f, 0f), out result));
        Assert.Equal(0, result.TriangleId);
        Assert.True(locator.TryWalk(1, new Vector3(0.5f, 1.5f, 0f), new Vector3(0.6f, 1.6f, 0f), out result));
        Assert.Equal(1, result.TriangleId);

        locator.SetEntryLocked(1, false);
        Assert.True(locator.TryWalk(0, new Vector3(1.5f, 0.5f, 0f), new Vector3(0.5f, 1.5f, 0f), out result));
        Assert.Equal(1, result.TriangleId);
    }

    [Fact]
    public void TheEntryLockIsNotTheActivation_AndTheStateRestoreKeepsBoth()
    {
        var field = Field(FlatSquare());
        field.Locator.SetEntryLocked(1, true);
        field.SetTriangleActive(0, false);

        //  A lock does not make a triangle unwalkable for a ground sample; an inactive triangle does.
        Assert.True(field.TrySampleGround(new Vector3(0.5f, 1.5f, 1f), 2f, out var locked));
        Assert.True(locked.IsWalkable);
        Assert.True(field.TrySampleGround(new Vector3(1.5f, 0.5f, 1f), 2f, out var inactive));
        Assert.False(inactive.IsWalkable);

        //  An inactive triangle is not a wall of the heading walk.
        Assert.True(field.Locator.TryWalk(1, new Vector3(0.5f, 1.5f, 0f), new Vector3(1.5f, 0.5f, 0f), out var result));
        Assert.Equal(0, result.TriangleId);

        var state = field.CaptureState();
        field.ResetState();
        Assert.False(field.Locator.IsEntryLocked(1));
        Assert.True(field.IsTriangleActive(0));

        field.RestoreState(state);
        Assert.True(field.Locator.IsEntryLocked(1));
        Assert.False(field.IsTriangleActive(0));
    }

    [Fact]
    public void Locator_WithAnUnknownTriangle_IsRejected()
    {
        var field = Field(FlatSquare());

        Assert.ThrowsAny<ArgumentException>(() => field.Locator.SetEntryLocked(99, true));
        Assert.ThrowsAny<ArgumentException>(() => field.Locator.IsEntryLocked(-1));
        Assert.ThrowsAny<ArgumentException>(() => field.Locator.TryWalk(99, Vector3.Zero, Vector3.Zero, out _));
    }

    [Fact]
    public void Walk_OnALargeMesh_FindsTheRightTriangleThroughTheSearchGrid()
    {
        //  A 20 x 20 grid of unit squares, two triangles each, at z = x + 2 y.
        const int cells = 20;
        var vertices = new List<Vector3>();
        for (var y = 0; y <= cells; y++)
        {
            for (var x = 0; x <= cells; x++)
            {
                vertices.Add(new Vector3(x, y, x + 2 * y));
            }
        }

        var triangles = new List<int[]>();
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
                var lowerRight = x + 1 < cells ? (y * cells + x + 1) * 2 + 1 : -1;
                var lowerBottom = y > 0 ? ((y - 1) * cells + x) * 2 + 1 : -1;
                var upperTop = y + 1 < cells ? ((y + 1) * cells + x) * 2 : -1;
                var upperLeft = x > 0 ? (y * cells + x - 1) * 2 : -1;
                //  Lower edge 0 (v0-v1, bottom) is shared with the upper triangle of the cell below; edge 1 (right) with the
                //  upper triangle of the cell on the right.
                triangles.Add([v00, v10, v11, lowerBottom, lowerRight, upper]);
                //  Upper edge 1 (v1-v2, top) is shared with the lower triangle of the cell above; edge 2 (left) with the lower
                //  triangle of the cell on the left.
                triangles.Add([v00, v11, v01, lower, upperTop, upperLeft]);
            }
        }

        //  The slope of the surface is 66 degrees, steeper than the default walkable slope: only the ground it reports is asked for here.
        var field = Field(BuildZUp(vertices.ToArray(), triangles.ToArray()));
        field.MaxWalkableSlope = 90f;

        //  Cell (13, 6), lower triangle (x > y inside the cell).
        AssertSample(field, new Vector3(13.7f, 6.2f, 100f), 200f, 13.7f + 2 * 6.2f, (6 * cells + 13) * 2);
        AssertSample(field, new Vector3(13.2f, 6.7f, 100f), 200f, 13.2f + 2 * 6.7f, (6 * cells + 13) * 2 + 1);

        //  A walk from the lower-left corner of the mesh to the far corner crosses many triangles.
        Assert.True(field.Locator.TryWalk(0, new Vector3(0.7f, 0.2f, 0f), new Vector3(19.7f, 18.2f, 0f), out var result));
        Assert.Equal((18 * cells + 19) * 2, result.TriangleId);
        Assert.Equal(19.7f + 2 * 18.2f, result.GroundHeight, 1e-3f);
    }

    [Fact]
    public void SamplingAndWalking_DoNotAllocate()
    {
        var field = Field(StackedFloors());
        var locator = field.Locator;
        var from = new Vector3(0.5f, 1.5f, 0f);
        var to = new Vector3(1.5f, 0.5f, 0f);
        var sink = 0f;

        //  Warm up so that the code is compiled before the measure.
        field.TrySampleGround(new Vector3(1f, 0.5f, 2.99f), 10f, out _);
        locator.TryWalk(1, from, to, out _);

        var before = AllocationWindow.Start();
        for (var i = 0; i < 1000; i++)
        {
            field.TrySampleGround(new Vector3(1f, 0.5f, 2.99f), 10f, out var sample);
            sink += sample.GroundHeight;
            locator.TryWalk(1, from, to, out var result);
            sink += result.GroundHeight;
            locator.TryWalk(0, to, new Vector3(5f, 0.5f, 0f), out result);
            sink += result.WallSide;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(sink >= 0f);
    }

    [Fact]
    public void GroundSample_WithoutATriangleField_ReportsNoTriangle()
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
        ICollisionField field = Field(FlatSquare());

        Assert.True(field.TrySampleGround(new Vector3(1.5f, 0.5f, 1f), 2f, 0xFFu, out var sample));
        Assert.Equal(0, sample.TriangleId);
    }

    [Fact]
    public void Locate_OnStackedFloors_FollowsTheHeightOfThePosition()
    {
        ITriangleFieldMover field = Field(StackedFloors());

        Assert.Equal(0, field.Locate(new Vector3(1.5f, 0.5f, 1f), -1));
        Assert.Equal(2, field.Locate(new Vector3(1.5f, 0.5f, 3.5f), -1));
        //  A hint in the lower floor stays in it when the position is at that floor.
        Assert.Equal(0, field.Locate(new Vector3(1.5f, 0.5f, 0.2f), 0));
        //  Under every floor: the lowest index that holds the point.
        Assert.Equal(0, field.Locate(new Vector3(1.5f, 0.5f, -5f), -1));
        Assert.Equal(-1, field.Locate(new Vector3(5f, 5f, 0f), -1));
    }
}
