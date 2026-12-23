using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Particles.Rendering;

/// <summary>
/// A corner of a particle quad (ADR-0363): the position, the 8-bit colour and the texture coordinate of a
/// <see cref="VertexPositionColorTexture"/>, and the HDR colour factor of the particle as a second texture coordinate,
/// <c>factor / k</c> in xyz and <c>k = max(1, max(factor))</c> in w, computed on the CPU.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
internal readonly struct ParticleVertex : IVertexType
{
    public static readonly VertexDeclaration VertexDeclaration = new(
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Color, VertexElementUsage.Color, 0),
        new VertexElement(16, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
        new VertexElement(24, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1));

    public readonly Vector3 Position;
    public readonly Color Color;
    public readonly Vector2 TextureCoordinate;
    public readonly Vector4 ColorScale;

    public ParticleVertex(in VertexPositionColorTexture corner, Vector4 colorScale)
    {
        Position = corner.Position;
        Color = corner.Color;
        TextureCoordinate = corner.TextureCoordinate;
        ColorScale = colorScale;
    }

    VertexDeclaration IVertexType.VertexDeclaration => VertexDeclaration;

    /// <summary>
    /// The factor as the shader reads it: <c>(factor / k, k)</c> with <c>k = max(1, max(factor))</c>, so the colour stays a
    /// colour up to 1 before it is decoded. Exactly <c>(1, 1, 1, 1)</c> for the factor 1. A negative or non-finite component
    /// is drawn as 0, as the factor of a <c>Mesh</c> particle is (a <c>color</c> track scaled by a negative <c>scale_by</c>).
    /// </summary>
    public static Vector4 HdrScale(Vector3 factor)
    {
        float x = Normalize(factor.X);
        float y = Normalize(factor.Y);
        float z = Normalize(factor.Z);
        float k = MathF.Max(1.0f, MathF.Max(x, MathF.Max(y, z)));
        return new Vector4(x / k, y / k, z / k, k);
    }

    private static float Normalize(float value) => float.IsFinite(value) ? MathF.Max(value, 0.0f) : 0.0f;
}
