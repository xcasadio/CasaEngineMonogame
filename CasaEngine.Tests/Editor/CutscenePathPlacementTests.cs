#nullable enable
using CasaEngine.Editor.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0638: where a point clicked in a cutscene preview goes.</summary>
public sealed class CutscenePathPlacementTests
{
    private static readonly Ray Down = new(new Vector3(2f, 3f, 10f), new Vector3(0f, 0f, -1f));

    // A box from 0.5 under the origin of its entity to 1.5 over it, the origin being at (100, 100, 100).
    private static readonly BoundingBox Box = new(new Vector3(99f, 99f, 99.5f), new Vector3(101f, 101f, 101.5f));

    private static readonly Vector3 Origin = new(100f, 100f, 100f);

    private static bool Place(Ray ray, float? surface, BoundingBox? bounds, out Vector3 point, bool inPlane = false)
        => EditorDropPlacement.OnGround(in ray, inPlane, 0.4f, surface, Vector3.UnitZ, 10f, Origin, bounds, out point);

    [Fact]
    public void OnASurface_TheEntityStandsByTheBottomOfItsBox()
    {
        Assert.True(Place(Down, 8f, Box, out Vector3 point));

        Assert.Equal(new Vector3(2f, 3f, 2.5f), point);
    }

    [Fact]
    public void WithoutSurface_TheEntityStandsOnTheGrid_AndWithoutEntityThePointIsTheOneOfTheSurface()
    {
        Assert.True(Place(Down, null, Box, out Vector3 standing));
        Assert.True(Place(Down, 8f, null, out Vector3 surface));

        Assert.Equal(new Vector3(2f, 3f, 0.5f), standing);
        Assert.Equal(new Vector3(2f, 3f, 2f), surface);
    }

    [Fact]
    public void WithNeitherSurfaceNorGridInReach_NothingIsPlaced()
    {
        var up = new Ray(Down.Position, Vector3.UnitZ);

        Assert.False(Place(up, null, Box, out _));
    }

    [Fact]
    public void InAFront2dView_ThePointKeepsTheDepth()
    {
        Assert.True(Place(Down, null, Box, out Vector3 point, inPlane: true));

        Assert.Equal(new Vector3(2f, 3f, 0.4f), point);
    }
}
