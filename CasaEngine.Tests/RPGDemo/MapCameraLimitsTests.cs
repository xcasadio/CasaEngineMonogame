using CasaEngine.RPGDemo.Scripts;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.RPGDemo;

public sealed class MapCameraLimitsTests
{
    // The map of RPGDemo: 30 x 11 tiles of 32, its top at y = 700.
    private static readonly BoundingBox Map = new(new Vector3(0, 348, 0), new Vector3(960, 700, 0));

    [Fact]
    public void AMapLargerThanTheView_KeepsTheViewInsideItsEdges()
    {
        Rectangle limits = MapCameraLimits.Compute(Map, 400, 200);

        Assert.Equal(new Rectangle(200, 448, 560, 152), limits);
    }

    [Fact]
    public void AMapSmallerThanTheView_IsCentred()
    {
        Rectangle limits = MapCameraLimits.Compute(Map, 1024, 768);

        Assert.Equal(new Rectangle(480, 524, 1, 1), limits);
    }

    [Fact]
    public void EachAxis_IsBoundedOnItsOwn()
    {
        Rectangle limits = MapCameraLimits.Compute(Map, 916, 549);

        Assert.Equal(new Rectangle(458, 524, 44, 1), limits);
    }
}
