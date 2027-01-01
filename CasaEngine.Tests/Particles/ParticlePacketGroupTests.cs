using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The order of the particle effects of a view, each sorted as one object (ADR-0590), without a graphics card.</summary>
public sealed class ParticlePacketGroupTests
{
    [Fact]
    public void Compare_OrdersByDrawOrder_ThenBackToFront_ThenBySubmission()
    {
        ParticlePacketGroup[] groups =
        [
            Group(0, drawOrder: 0, depth: -3f),
            Group(1, drawOrder: 1, depth: -9f),
            Group(2, drawOrder: 0, depth: -8f),
            Group(3, drawOrder: -1, depth: -1f),
            Group(4, drawOrder: 0, depth: -3f),
        ];
        Array.Sort(groups, ParticlePacketGroup.Compare);
        Assert.Equal([3, 2, 0, 4, 1], groups.Select(group => group.Start));
    }

    [Fact]
    public void Compare_PutsACentreThatIsNotFiniteFirst_AmongItsDrawOrder()
    {
        ParticlePacketGroup[] groups =
        [
            Group(0, drawOrder: 0, depth: -3f),
            Group(1, drawOrder: 0, depth: float.NaN),
            Group(2, drawOrder: -1, depth: 5f),
            Group(3, drawOrder: 0, depth: float.NaN),
            Group(4, drawOrder: 0, depth: -90f),
        ];
        Array.Sort(groups, ParticlePacketGroup.Compare);
        Assert.Equal([2, 1, 3, 4, 0], groups.Select(group => group.Start));
    }

    // The middle of the box, not the mean of the positions: the crowd at one end does not pull it.
    [Fact]
    public void GetCenter_IsTheMiddleOfTheBoxOfThePositions()
    {
        Assert.Equal(new Vector3(2f, -1f, 5f), ParticlePacketGroup.GetCenter([At(2f, -1f, 5f)]));
        Assert.Equal(new Vector3(5f, 0f, -2f), ParticlePacketGroup.GetCenter([At(0f, 4f, 0f), At(0f, 4f, 0f), At(0f, -4f, 0f), At(10f, 0f, -4f)]));
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void GetCenter_IsNotFinite_WhenOnePositionIsNot_WhateverItsPlace(float value)
    {
        for (int place = 0; place < 3; place++)
        {
            ParticleRenderPacket[] packets = [At(0f, 0f, 1f), At(0f, 0f, 2f), At(0f, 0f, 3f)];
            packets[place].Position.Z = value;
            Assert.False(float.IsFinite(ParticlePacketGroup.GetCenter(packets).Z), $"place {place}");
        }
    }

    [Fact]
    public void SortKeys_OrdersTheRangeOnly_AndMovesNoPacket()
    {
        ParticleRenderPacket[] packets = [Packet(0, 1f), Packet(1, 4f), Packet(2, 9f), Packet(3, 6f), Packet(4, 99f)];
        var keys = new ParticleRenderPacketSorter.SortKey[3];
        ParticleRenderPacketSorter.SortKeys(packets, 1, 3, keys);
        Assert.Equal([2, 3, 1], keys.Select(key => key.PacketIndex));
        Assert.Equal([0, 1, 2, 3, 4], packets.Select(packet => packet.ParticleIndex));
    }

    private static ParticlePacketGroup Group(int start, int drawOrder, float depth) => new() { Start = start, Count = 1, DrawOrder = drawOrder, ViewDepth = depth };

    private static ParticleRenderPacket At(float x, float y, float z) => new() { Position = new Vector3(x, y, z) };

    private static ParticleRenderPacket Packet(int index, float distance)
        => new() { ParticleIndex = index, SortMode = ParticleSortMode.Distance, DistanceToCameraSquared = distance };
}
