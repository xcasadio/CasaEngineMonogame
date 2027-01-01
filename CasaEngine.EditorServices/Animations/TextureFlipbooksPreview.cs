using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Animations;

/// <summary>A texture of the preview model of a flipbook document: the name a flipbook targets, and its size in texels.</summary>
public readonly record struct PreviewTextureSize(string Name, int Width, int Height);

/// <summary>What the document of a flipbook asset says about a flipbook against the textures of its preview model.</summary>
public static class TextureFlipbooksPreview
{
    /// <summary>The texture of <paramref name="name"/> (ordinal), or null.</summary>
    public static PreviewTextureSize? Find(IReadOnlyList<PreviewTextureSize> textures, string name)
    {
        for (int index = 0; index < textures.Count; index++)
        {
            if (string.Equals(textures[index].Name, name, StringComparison.Ordinal))
            {
                return textures[index];
            }
        }

        return null;
    }

    /// <summary>True when a rectangle of the size of <paramref name="source"/> at <paramref name="origin"/> leaves the texture.</summary>
    public static bool IsOutside(Rectangle source, Point origin, PreviewTextureSize texture)
        => origin.X + source.Width > texture.Width || origin.Y + source.Height > texture.Height;

    /// <summary>The rectangles of the flipbook of <paramref name="texture"/> that leave it, each named for a message.</summary>
    public static IReadOnlyList<string> FindOutside(TextureFlipbooksAsset asset, int flipbook, PreviewTextureSize texture)
    {
        var definition = asset.Flipbooks[flipbook];
        var outside = new List<string>();
        if (IsOutside(definition.Source, definition.Source.Location, texture))
        {
            outside.Add("region");
        }

        for (int index = 0; index < definition.Frames.Count; index++)
        {
            if (IsOutside(definition.Source, definition.Frames[index].Origin, texture))
            {
                outside.Add($"frame {index + 1}");
            }
        }

        for (int index = 0; index < definition.Images.Count; index++)
        {
            if (IsOutside(definition.Source, definition.Images[index].Origin, texture))
            {
                outside.Add($"image '{definition.Images[index].Name}'");
            }
        }

        return outside;
    }
}
