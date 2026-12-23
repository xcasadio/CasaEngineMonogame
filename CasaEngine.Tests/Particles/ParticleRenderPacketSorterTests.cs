using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using Xunit;

namespace CasaEngine.Tests.Particles;

public class ParticleRenderPacketSorterTests
{
    [Fact]
    public void Sort_OrdersByRenderQueueThenLayer()
    {
        var packets = new List<ParticleRenderPacket>
        {
            CreatePacket(3, renderQueue: 3000, layer: 2, distance: 1.0f, ParticleSortMode.None),
            CreatePacket(1, renderQueue: 2000, layer: 2, distance: 1.0f, ParticleSortMode.None),
            CreatePacket(2, renderQueue: 3000, layer: 1, distance: 1.0f, ParticleSortMode.None),
        };

        ParticleRenderPacketSorter.Sort(packets);

        Assert.Equal(1, packets[0].ParticleIndex);
        Assert.Equal(2, packets[1].ParticleIndex);
        Assert.Equal(3, packets[2].ParticleIndex);
    }

    [Fact]
    public void Sort_OrdersDistanceBackToFrontInsideQueueAndLayer()
    {
        var packets = new List<ParticleRenderPacket>
        {
            CreatePacket(1, renderQueue: 3000, layer: 0, distance: 4.0f, ParticleSortMode.Distance),
            CreatePacket(2, renderQueue: 3000, layer: 0, distance: 16.0f, ParticleSortMode.Distance),
            CreatePacket(3, renderQueue: 3000, layer: 0, distance: 9.0f, ParticleSortMode.Distance),
        };

        ParticleRenderPacketSorter.Sort(packets);

        Assert.Equal(2, packets[0].ParticleIndex);
        Assert.Equal(3, packets[1].ParticleIndex);
        Assert.Equal(1, packets[2].ParticleIndex);
    }

    [Fact]
    public void Sort_PreservesInputOrderForEquivalentKeys()
    {
        var packets = new List<ParticleRenderPacket>
        {
            CreatePacket(1, renderQueue: 3000, layer: 0, distance: 4.0f, ParticleSortMode.None),
            CreatePacket(2, renderQueue: 3000, layer: 0, distance: 16.0f, ParticleSortMode.None),
            CreatePacket(3, renderQueue: 3000, layer: 0, distance: 9.0f, ParticleSortMode.None),
        };

        ParticleRenderPacketSorter.Sort(packets);

        Assert.Equal(1, packets[0].ParticleIndex);
        Assert.Equal(2, packets[1].ParticleIndex);
        Assert.Equal(3, packets[2].ParticleIndex);
    }

    [Fact]
    public void Sort_PreservesInsertionOrderWhenDistanceAndUnsortedPacketsShareALayer()
    {
        var packets = new List<ParticleRenderPacket>
        {
            CreatePacket(0, 3000, 0, 1f, ParticleSortMode.None),
            CreatePacket(1, 3000, 0, 9f, ParticleSortMode.None),
            CreatePacket(2, 3000, 0, 4f, ParticleSortMode.Distance),
            CreatePacket(3, 3000, 0, 16f, ParticleSortMode.Distance),
            CreatePacket(4, 3000, 0, 4f, ParticleSortMode.Distance),
            CreatePacket(5, 2000, 0, 0f, ParticleSortMode.None),
        };
        var original = packets.ToArray();

        ParticleRenderPacketSorter.Sort(packets);

        Assert.Equal(new[] { original[5], original[3], original[0], original[1], original[2], original[4] }, packets);
    }

    private static ParticleRenderPacket CreatePacket(int particleIndex, int renderQueue, int layer, float distance, ParticleSortMode sortMode)
        => new()
        {
            ParticleIndex = particleIndex,
            RenderQueue = renderQueue,
            Layer = layer,
            DistanceToCameraSquared = distance,
            SortMode = sortMode,
        };
}