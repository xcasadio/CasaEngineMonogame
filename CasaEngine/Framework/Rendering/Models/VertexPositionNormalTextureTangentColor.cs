using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>A static model vertex with a tangent and a vertex colour, a display colour (ADR-0123, ADR-0157, ADR-0295).</summary>
public struct VertexPositionNormalTextureTangentColor : IVertexType
{
    public Vector3 Position;
    public Vector3 Normal;
    public Vector2 TextureCoordinate;
    public Vector4 Tangent;
    public Color Color;

    public static readonly VertexDeclaration VertexDeclaration = new(
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
        new VertexElement(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
        new VertexElement(32, VertexElementFormat.Vector4, VertexElementUsage.Tangent, 0),
        new VertexElement(48, VertexElementFormat.Color, VertexElementUsage.Color, 0));

    VertexDeclaration IVertexType.VertexDeclaration => VertexDeclaration;

    public VertexPositionNormalTextureTangentColor(Vector3 position, Vector3 normal, Vector2 textureCoordinate, Vector4 tangent, Color color)
    {
        Position = position;
        Normal = normal;
        TextureCoordinate = textureCoordinate;
        Tangent = tangent;
        Color = color;
    }
}
