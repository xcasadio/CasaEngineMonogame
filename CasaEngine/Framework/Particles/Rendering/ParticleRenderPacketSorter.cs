using System.Buffers;
using System.Runtime.InteropServices;
using CasaEngine.Framework.Particles;

namespace CasaEngine.Framework.Particles.Rendering;

public static class ParticleRenderPacketSorter
{
    public static void Sort(List<ParticleRenderPacket> packets)
    {
        ArgumentNullException.ThrowIfNull(packets);
        if (packets.Count < 2)
        {
            return;
        }

        SortKey[] keys = ArrayPool<SortKey>.Shared.Rent(packets.Count);
        try
        {
            Sort(packets, keys);
        }
        finally
        {
            ArrayPool<SortKey>.Shared.Return(keys);
        }
    }

    internal static void Sort(List<ParticleRenderPacket> packets, Span<SortKey> keys)
    {
        int count = packets.Count;
        if (count < 2)
        {
            return;
        }

        SortKeys(CollectionsMarshal.AsSpan(packets), 0, count, keys);

        // Apply each permutation cycle once, marking visited slots with their own index.
        for (int index = 0; index < count; index++)
        {
            int source = keys[index].PacketIndex;
            if (source == index)
            {
                continue;
            }

            ParticleRenderPacket first = packets[index];
            int destination = index;
            while (source != index)
            {
                packets[destination] = packets[source];
                keys[destination].PacketIndex = destination;
                destination = source;
                source = keys[destination].PacketIndex;
            }

            packets[destination] = first;
            keys[destination].PacketIndex = destination;
        }
    }

    /// <summary>
    /// Sorts <paramref name="count"/> packets from <paramref name="start"/> without moving them: <paramref name="keys"/> receives
    /// their places in the order they are drawn in.
    /// </summary>
    internal static void SortKeys(ReadOnlySpan<ParticleRenderPacket> packets, int start, int count, Span<SortKey> keys)
    {
        for (int index = 0; index < count; index++)
        {
            keys[index] = new SortKey(in packets[start + index], start + index);
        }

        // Keep the original insertion order: distance participates when either key requests it.
        for (int index = 1; index < count; index++)
        {
            SortKey key = keys[index];
            int sortedIndex = index - 1;
            while (sortedIndex >= 0 && Compare(keys[sortedIndex], key) > 0)
            {
                keys[sortedIndex + 1] = keys[sortedIndex];
                sortedIndex--;
            }

            keys[sortedIndex + 1] = key;
        }
    }

    public static int Compare(in ParticleRenderPacket left, in ParticleRenderPacket right)
        => Compare(new SortKey(in left, 0), new SortKey(in right, 0));

    private static int Compare(in SortKey left, in SortKey right)
    {
        int renderQueueComparison = left.RenderQueue.CompareTo(right.RenderQueue);
        if (renderQueueComparison != 0)
        {
            return renderQueueComparison;
        }

        int layerComparison = left.Layer.CompareTo(right.Layer);
        if (layerComparison != 0)
        {
            return layerComparison;
        }

        if (left.SortMode == ParticleSortMode.Distance || right.SortMode == ParticleSortMode.Distance)
        {
            return right.DistanceToCameraSquared.CompareTo(left.DistanceToCameraSquared);
        }

        return 0;
    }

    internal struct SortKey(in ParticleRenderPacket packet, int packetIndex)
    {
        public readonly int RenderQueue = packet.RenderQueue;
        public readonly int Layer = packet.Layer;
        public readonly ParticleSortMode SortMode = packet.SortMode;
        public readonly float DistanceToCameraSquared = packet.DistanceToCameraSquared;
        public int PacketIndex = packetIndex;
    }
}