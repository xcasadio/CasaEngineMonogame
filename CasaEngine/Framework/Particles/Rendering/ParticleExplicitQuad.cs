using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Rendering;

/// <summary>
/// The four corners of a quad the particle renderer draws as given (ADR-0380), in world coordinates, with their texture
/// coordinates and colours. The corners go around the quad: the renderer draws the triangles 0, 1, 2 and 0, 2, 3.
/// </summary>
internal struct ParticleExplicitQuad
{
    public Vector3 Position0;
    public Vector3 Position1;
    public Vector3 Position2;
    public Vector3 Position3;
    public Vector2 TextureCoordinate0;
    public Vector2 TextureCoordinate1;
    public Vector2 TextureCoordinate2;
    public Vector2 TextureCoordinate3;
    public Color Color0;
    public Color Color1;
    public Color Color2;
    public Color Color3;
}
