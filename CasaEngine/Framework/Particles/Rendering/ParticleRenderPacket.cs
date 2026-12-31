using CasaEngine.Framework.Particles;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Rendering;

public struct ParticleRenderPacket
{
    internal ParticleMeshResources MeshResources;

    // 0 for a billboard or a mesh; n > 0 for the explicit quad n - 1 of the renderer, whose corners, texture coordinates and
    // colours are kept apart (ADR-0380): two ints, so that the packet the sort copies stays small.
    internal int ExplicitQuad;

    // How many explicit quads follow the first one in the renderer: a ribbon is one packet (ADR-0409).
    internal int FollowingExplicitQuads;

    /// <summary>True for explicit quads that look like a billboard when they have no texture, instead of being drawn white.</summary>
    internal bool KeepsFallbackTexture;

    /// <summary>True to repeat the texture along u, its edges across v staying clamped; false clamps both (ADR-0416).</summary>
    internal bool WrapsTextureAlong;

    /// <summary>The index of the first explicit quad of this packet in the renderer, or -1 for a billboard or a mesh (ADR-0380).</summary>
    internal readonly int ExplicitQuadIndex => ExplicitQuad - 1;

    /// <summary>How many quads this packet draws: its explicit quads, one for a billboard, none for a mesh.</summary>
    internal readonly int QuadCount => RenderMode == ParticleRenderMode.Mesh ? 0 : FollowingExplicitQuads + 1;

    /// <summary>Makes the packet draw <paramref name="count"/> (1 or more) consecutive explicit quads of the renderer.</summary>
    internal void SetExplicitQuads(int first, int count)
    {
        ExplicitQuad = first + 1;
        FollowingExplicitQuads = count - 1;
        RenderMode = ParticleRenderMode.Billboard;
    }

    public Quaternion MeshOrientation;
    public Vector3 Position;
    public Vector2 Size;
    public Vector2 BillboardPivot;
    public float Rotation;
    public Color Color;
    public float Alpha;

    private Vector3 _colorScale;
    private bool _hasColorScale;

    /// <summary>
    /// The HDR factor of the colour of the particle (ADR-0397): its intensity times the colour factor of its effect element,
    /// kept apart from the 8-bit <see cref="Color"/>. (1, 1, 1) for a packet that has none, a default one included.
    /// </summary>
    internal Vector3 ColorScale
    {
        readonly get => _hasColorScale ? _colorScale : Vector3.One;
        set
        {
            _colorScale = value;
            _hasColorScale = true;
        }
    }
    public Guid TextureAssetId;
    public int FlipbookColumns;
    public int FlipbookRows;
    public int FlipbookFrameIndex;
    public bool FlipX;
    public bool FlipY;
    public ParticleBlendMode BlendMode;
    public ParticleSortMode SortMode;
    public ParticleRenderMode RenderMode;
    public bool DepthTest;
    public bool DepthWrite;
    public int RenderQueue;
    public int Layer;
    public int EmitterIndex;
    public int ParticleIndex;
    public float DistanceToCameraSquared;
}