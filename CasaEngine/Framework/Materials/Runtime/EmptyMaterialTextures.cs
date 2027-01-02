using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Materials.Runtime;

/// <summary>The one-pixel white and black images that stand for a texture a project material does not set.</summary>
internal static class EmptyMaterialTextures
{
    private static readonly ConditionalWeakTable<GraphicsDevice, Texture2D[]> Devices = new();

    public static Texture2D Get(GraphicsDevice device, ProjectMaterialEmptyTexture? kind)
    {
        var textures = Devices.GetValue(device, static _ => new Texture2D[2]);
        bool black = kind == ProjectMaterialEmptyTexture.Black;
        return textures[black ? 1 : 0] ??= Create(device, black ? Color.Black : Color.White);
    }

    private static Texture2D Create(GraphicsDevice device, Color color)
    {
        var texture = new Texture2D(device, 1, 1);
        texture.SetData(new[] { color });
        return texture;
    }
}
