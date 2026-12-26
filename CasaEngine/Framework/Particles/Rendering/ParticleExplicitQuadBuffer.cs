using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Particles.Rendering;

/// <summary>
/// The corners of the explicit quads (ADR-0380) that the packets waiting to be drawn designate by their place: four vertices per
/// quad, in the order of <see cref="ParticleExplicitQuad"/>. Filled during the submission of a view, emptied by its flush; adding
/// allocates nothing within the capacity.
/// </summary>
internal sealed class ParticleExplicitQuadBuffer
{
    private VertexPositionColorTexture[] _vertices = Array.Empty<VertexPositionColorTexture>();

    public int Count { get; private set; }

    public int Capacity => _vertices.Length / 4;

    /// <summary>
    /// Adds <paramref name="quads"/> consecutive quads, gives the place of the first one, and returns their vertices for the caller
    /// to fill, all of them, before the next call.
    /// </summary>
    public Span<VertexPositionColorTexture> Add(int quads, out int first)
    {
        first = Count;
        int count = checked(Count + quads);
        if (count > Capacity)
        {
            EnsureCapacity(Math.Max(count, checked(Capacity * 2)));
        }

        Count = count;
        return _vertices.AsSpan(first * 4, quads * 4);
    }

    /// <summary>The four vertices of the quad at a place.</summary>
    public ReadOnlySpan<VertexPositionColorTexture> Get(int quad) => _vertices.AsSpan(0, Count * 4).Slice(quad * 4, 4);

    public void EnsureCapacity(int quads)
    {
        if (Capacity < quads)
        {
            Array.Resize(ref _vertices, checked(quads * 4));
        }
    }

    public void Clear() => Count = 0;
}
