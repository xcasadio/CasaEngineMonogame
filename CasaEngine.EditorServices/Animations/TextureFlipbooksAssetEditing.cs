using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Animations;

/// <summary>
/// The changes of a <see cref="TextureFlipbooksAsset"/> its document makes (ADR-0611). Each returns null when the asset was
/// changed, or the reason it was refused, in which case nothing changed: no change leaves a list its file would not load.
/// </summary>
public static class TextureFlipbooksAssetEditing
{
    /// <summary>The region of a new flipbook when no preview model gives the size of the texture.</summary>
    public const int DefaultRegionSize = 16;

    /// <summary>
    /// Adds a flipbook with one frame of a second and one image, both on the whole region: valid at once. The region is the
    /// whole texture when its size is known, 16 by 16 otherwise.
    /// </summary>
    public static string? AddFlipbook(TextureFlipbooksAsset asset, string? textureName, Point? textureSize = null)
    {
        if (string.IsNullOrWhiteSpace(textureName))
        {
            return "Give the name of the texture of the new flipbook.";
        }

        if (IsTextureTaken(asset, textureName, -1))
        {
            return $"A flipbook of texture '{textureName}' is already in the asset.";
        }

        var size = textureSize ?? new Point(DefaultRegionSize, DefaultRegionSize);
        var list = asset.Flipbooks.ToList();
        list.Add(new SkinnedMeshTextureFlipbook(
            textureName,
            new Rectangle(0, 0, size.X, size.Y),
            new TextureFlipbookFrame[] { new(Point.Zero, 1f) }));
        asset.SetFlipbooks(list);
        return null;
    }

    /// <summary>The first of <paramref name="textureNames"/> no flipbook of the asset takes, or null.</summary>
    public static string? FindFreeTextureName(TextureFlipbooksAsset asset, IEnumerable<string> textureNames)
        => textureNames.FirstOrDefault(name => !string.IsNullOrEmpty(name) && !IsTextureTaken(asset, name, -1));

    public static string? RemoveFlipbook(TextureFlipbooksAsset asset, int flipbook)
    {
        if (!Exists(asset, flipbook))
        {
            return "No such flipbook.";
        }

        var list = asset.Flipbooks.ToList();
        list.RemoveAt(flipbook);
        asset.SetFlipbooks(list);
        return null;
    }

    public static string? SetTexture(TextureFlipbooksAsset asset, int flipbook, string? textureName)
    {
        if (string.IsNullOrWhiteSpace(textureName))
        {
            return "The texture name cannot be empty.";
        }

        if (IsTextureTaken(asset, textureName, flipbook))
        {
            return $"A flipbook of texture '{textureName}' is already in the asset.";
        }

        return Change(asset, flipbook, current => Build(current, texture: textureName));
    }

    public static string? SetSource(TextureFlipbooksAsset asset, int flipbook, Rectangle source)
    {
        if (source.X < 0 || source.Y < 0 || source.Width < 1 || source.Height < 1)
        {
            return "The region starts at 0 or more and is at least one texel wide and high.";
        }

        return Change(asset, flipbook, current => Build(current, source: source));
    }

    public static string? SetMode(TextureFlipbooksAsset asset, int flipbook, TextureFlipbookMode mode)
        => Change(asset, flipbook, current => Build(current, mode: mode));

    public static string? SetAutoStart(TextureFlipbooksAsset asset, int flipbook, bool autoStart)
        => Change(asset, flipbook, current => Build(current, autoStart: autoStart));

    /// <summary>A minimum over the maximum raises the maximum with it, so the order of typing does not matter.</summary>
    public static string? SetHoldMin(TextureFlipbooksAsset asset, int flipbook, float seconds)
    {
        if (!float.IsFinite(seconds) || seconds < 0f)
        {
            return "The hold is a number of seconds, 0 or more.";
        }

        return Change(asset, flipbook, current => Build(current, holdMin: seconds, holdMax: Math.Max(seconds, current.HoldMaxSeconds)));
    }

    public static string? SetHoldMax(TextureFlipbooksAsset asset, int flipbook, float seconds)
    {
        if (!float.IsFinite(seconds) || seconds < 0f)
        {
            return "The hold is a number of seconds, 0 or more.";
        }

        return Change(asset, flipbook, current => Build(current, holdMin: Math.Min(seconds, current.HoldMinSeconds), holdMax: seconds));
    }

    /// <summary>Adds a frame of a tenth of a second at the start of the region.</summary>
    public static string? AddFrame(TextureFlipbooksAsset asset, int flipbook)
        => Change(asset, flipbook, current => Build(current,
            frames: current.Frames.Append(new TextureFlipbookFrame(current.Source.Location, 0.1f)).ToArray()));

    public static string? SetFrame(TextureFlipbooksAsset asset, int flipbook, int frame, Point origin, float seconds)
    {
        if (!Exists(asset, flipbook) || (uint)frame >= (uint)asset.Flipbooks[flipbook].Frames.Count)
        {
            return "No such frame.";
        }

        if (origin.X < 0 || origin.Y < 0)
        {
            return "A rectangle starts at 0 or more.";
        }

        if (!float.IsFinite(seconds) || seconds <= 0f)
        {
            return "A frame lasts more than 0 seconds.";
        }

        var frames = asset.Flipbooks[flipbook].Frames.ToArray();
        frames[frame] = new TextureFlipbookFrame(origin, seconds);
        return Change(asset, flipbook, current => Build(current, frames: frames));
    }

    public static string? RemoveFrame(TextureFlipbooksAsset asset, int flipbook, int frame)
    {
        if (!Exists(asset, flipbook) || (uint)frame >= (uint)asset.Flipbooks[flipbook].Frames.Count)
        {
            return "No such frame.";
        }

        var current = asset.Flipbooks[flipbook];
        if (current.Frames.Count == 1 && current.Images.Count == 0)
        {
            return "A flipbook keeps at least one frame or one named image.";
        }

        var frames = current.Frames.ToList();
        frames.RemoveAt(frame);
        return Change(asset, flipbook, _ => Build(current, frames: frames.ToArray()));
    }

    /// <summary>Moves a frame by <paramref name="offset"/> places in the sequence.</summary>
    public static string? MoveFrame(TextureFlipbooksAsset asset, int flipbook, int frame, int offset)
    {
        if (!Exists(asset, flipbook) || !Move(asset.Flipbooks[flipbook].Frames.ToArray(), frame, offset, out var frames))
        {
            return "The frame cannot be moved there.";
        }

        return Change(asset, flipbook, current => Build(current, frames: frames));
    }

    /// <summary>Adds an image at the start of the region, under the first free name "image", "image_2"...</summary>
    public static string? AddImage(TextureFlipbooksAsset asset, int flipbook)
    {
        if (!Exists(asset, flipbook))
        {
            return "No such flipbook.";
        }

        var current = asset.Flipbooks[flipbook];
        string name = "image";
        for (int suffix = 2; current.FindImage(name) >= 0; suffix++)
        {
            name = $"image_{suffix}";
        }

        return Change(asset, flipbook, _ => Build(current,
            images: current.Images.Append(new TextureFlipbookImage(name, current.Source.Location)).ToArray()));
    }

    public static string? SetImage(TextureFlipbooksAsset asset, int flipbook, int image, string? name, Point origin)
    {
        if (!Exists(asset, flipbook) || (uint)image >= (uint)asset.Flipbooks[flipbook].Images.Count)
        {
            return "No such image.";
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return "The name of an image cannot be empty.";
        }

        var current = asset.Flipbooks[flipbook];
        int other = current.FindImage(name);
        if (other >= 0 && other != image)
        {
            return $"Another image of this flipbook is already named '{name}'.";
        }

        if (origin.X < 0 || origin.Y < 0)
        {
            return "A rectangle starts at 0 or more.";
        }

        var images = current.Images.ToArray();
        images[image] = new TextureFlipbookImage(name, origin);
        return Change(asset, flipbook, _ => Build(current, images: images));
    }

    public static string? RemoveImage(TextureFlipbooksAsset asset, int flipbook, int image)
    {
        if (!Exists(asset, flipbook) || (uint)image >= (uint)asset.Flipbooks[flipbook].Images.Count)
        {
            return "No such image.";
        }

        var current = asset.Flipbooks[flipbook];
        if (current.Images.Count == 1 && current.Frames.Count == 0)
        {
            return "A flipbook keeps at least one frame or one named image.";
        }

        var images = current.Images.ToList();
        images.RemoveAt(image);
        return Change(asset, flipbook, _ => Build(current, images: images.ToArray()));
    }

    public static string? MoveImage(TextureFlipbooksAsset asset, int flipbook, int image, int offset)
    {
        if (!Exists(asset, flipbook) || !Move(asset.Flipbooks[flipbook].Images.ToArray(), image, offset, out var images))
        {
            return "The image cannot be moved there.";
        }

        return Change(asset, flipbook, current => Build(current, images: images));
    }

    private static bool Exists(TextureFlipbooksAsset asset, int flipbook) => (uint)flipbook < (uint)asset.Flipbooks.Count;

    private static bool IsTextureTaken(TextureFlipbooksAsset asset, string textureName, int except)
    {
        for (int index = 0; index < asset.Flipbooks.Count; index++)
        {
            if (index != except && string.Equals(asset.Flipbooks[index].TextureName, textureName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Move<T>(T[] items, int from, int offset, out T[] moved)
    {
        moved = items;
        int to = from + offset;
        if ((uint)from >= (uint)items.Length || (uint)to >= (uint)items.Length || offset == 0)
        {
            return false;
        }

        var list = items.ToList();
        T item = list[from];
        list.RemoveAt(from);
        list.Insert(to, item);
        moved = list.ToArray();
        return true;
    }

    private static string? Change(TextureFlipbooksAsset asset, int flipbook, Func<SkinnedMeshTextureFlipbook, SkinnedMeshTextureFlipbook> change)
    {
        if (!Exists(asset, flipbook))
        {
            return "No such flipbook.";
        }

        var list = asset.Flipbooks.ToArray();
        list[flipbook] = change(list[flipbook]);
        asset.SetFlipbooks(list);
        return null;
    }

    private static SkinnedMeshTextureFlipbook Build(
        SkinnedMeshTextureFlipbook from,
        string? texture = null,
        Rectangle? source = null,
        IReadOnlyList<TextureFlipbookFrame>? frames = null,
        TextureFlipbookMode? mode = null,
        float? holdMin = null,
        float? holdMax = null,
        bool? autoStart = null,
        IReadOnlyList<TextureFlipbookImage>? images = null)
        => new(
            texture ?? from.TextureName,
            source ?? from.Source,
            (frames ?? from.Frames).ToArray(),
            mode ?? from.Mode,
            holdMin ?? from.HoldMinSeconds,
            holdMax ?? from.HoldMaxSeconds,
            autoStart ?? from.AutoStart,
            (images ?? from.Images).ToArray());
}
