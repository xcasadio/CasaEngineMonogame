using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Rendering;

/// <summary>
/// The packets sorted as one object among the translucent ones of a view (ADR-0590): those of a particle system, of a trail, of a
/// beam, or of one public call to the renderer.
/// </summary>
internal struct ParticlePacketGroup
{
    /// <summary>The first packet of the group, in the order of the submission.</summary>
    public int Start;

    public int Count;

    public int DrawOrder;

    /// <summary>The middle of the box of the positions of the packets; not finite when one of them is not.</summary>
    public Vector3 Center;

    /// <summary>The depth of <see cref="Center"/> in the view, smaller when farther; NaN when it is not finite. Computed for each view.</summary>
    public float ViewDepth;

    /// <summary>The first quad of the group in the vertices of the view. Computed for each view.</summary>
    public int FirstQuad;

    /// <summary>The first packet of the group among the sorted ones of the view. Computed for each view.</summary>
    public int FirstSorted;

    /// <summary>
    /// The smaller draw order first, then the farther in the view, then the submission: the order of the translucent sprites and
    /// meshes (ADR-0571). A group whose centre is not finite comes first among those of its draw order.
    /// </summary>
    public static int Compare(ParticlePacketGroup left, ParticlePacketGroup right)
    {
        int order = left.DrawOrder.CompareTo(right.DrawOrder);
        if (order == 0)
        {
            order = left.ViewDepth.CompareTo(right.ViewDepth);
        }

        return order != 0 ? order : left.Start.CompareTo(right.Start);
    }

    /// <summary>The middle of the box of the positions; a position that is not finite makes it not finite.</summary>
    public static Vector3 GetCenter(ReadOnlySpan<ParticleRenderPacket> packets)
    {
        Vector3 min = packets[0].Position;
        Vector3 max = min;
        for (int index = 1; index < packets.Length; index++)
        {
            // MathF keeps a NaN whatever its side, unlike the minimum of a vector.
            ref readonly Vector3 position = ref packets[index].Position;
            min = new Vector3(MathF.Min(min.X, position.X), MathF.Min(min.Y, position.Y), MathF.Min(min.Z, position.Z));
            max = new Vector3(MathF.Max(max.X, position.X), MathF.Max(max.Y, position.Y), MathF.Max(max.Z, position.Z));
        }

        return min * 0.5f + max * 0.5f;
    }
}
