using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Animations;

public static class SkinnedMeshTextureFlipbookJsonWriter
{
    /// <summary>
    /// Writes the cited asset, or the flipbooks when there is one and no asset (ADR-0649), and the seed only when it is set.
    /// </summary>
    public static void Save(SkinnedMeshComponent component, JObject node)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(node);

        if (component.TextureFlipbookSeed is int seed)
        {
            node[SkinnedMeshTextureFlipbookJsonSerializer.SeedKey] = seed;
        }

        if (component.TextureFlipbooksAssetId != Guid.Empty)
        {
            node[SkinnedMeshTextureFlipbookJsonSerializer.AssetIdKey] = component.TextureFlipbooksAssetId.ToString();
            return;
        }

        var flipbooks = component.TextureFlipbooks;
        if (flipbooks.Count == 0)
        {
            return;
        }

        var array = new JArray();
        for (int index = 0; index < flipbooks.Count; index++)
        {
            array.Add(Write(flipbooks[index]));
        }

        node[SkinnedMeshTextureFlipbookJsonSerializer.FlipbooksKey] = array;
    }

    /// <summary>Writes a <c>.textureFlipbooks</c> asset (ADR-0649).</summary>
    public static void Save(TextureFlipbooksAsset asset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = asset.Id.ToString();
        node["name"] = asset.Name;
        node["type"] = nameof(TextureFlipbooksAsset);
        var array = new JArray();
        for (int index = 0; index < asset.Flipbooks.Count; index++)
        {
            array.Add(Write(asset.Flipbooks[index]));
        }

        node[SkinnedMeshTextureFlipbookJsonSerializer.FlipbooksKey] = array;
    }

    private static JObject Write(SkinnedMeshTextureFlipbook flipbook)
    {
        var frames = new JArray();
        for (int index = 0; index < flipbook.Frames.Count; index++)
        {
            var frame = flipbook.Frames[index];
            frames.Add(new JObject
            {
                ["rect"] = new JArray(frame.Origin.X, frame.Origin.Y),
                ["seconds"] = frame.Seconds,
            });
        }

        var node = new JObject
        {
            ["texture"] = flipbook.TextureName,
            ["source"] = new JArray(flipbook.Source.X, flipbook.Source.Y, flipbook.Source.Width, flipbook.Source.Height),
        };
        if (frames.Count > 0)
        {
            node["frames"] = frames;
        }

        node["mode"] = flipbook.Mode.ToString();
        node["hold_min_seconds"] = flipbook.HoldMinSeconds;
        node["hold_max_seconds"] = flipbook.HoldMaxSeconds;
        node["auto_start"] = flipbook.AutoStart;

        if (flipbook.Images.Count > 0)
        {
            var images = new JArray();
            for (int index = 0; index < flipbook.Images.Count; index++)
            {
                var image = flipbook.Images[index];
                images.Add(new JObject
                {
                    ["name"] = image.Name,
                    ["rect"] = new JArray(image.Origin.X, image.Origin.Y),
                });
            }

            node["images"] = images;
        }

        return node;
    }
}
