using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Animations;

public static class SkinnedMeshTextureFlipbookJsonWriter
{
    /// <summary>Writes the flipbooks only when there is one, and the seed only when it is set.</summary>
    public static void Save(SkinnedMeshComponent component, JObject node)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(node);

        if (component.TextureFlipbookSeed is int seed)
        {
            node[SkinnedMeshTextureFlipbookJsonSerializer.SeedKey] = seed;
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

        return new JObject
        {
            ["texture"] = flipbook.TextureName,
            ["source"] = new JArray(flipbook.Source.X, flipbook.Source.Y, flipbook.Source.Width, flipbook.Source.Height),
            ["frames"] = frames,
            ["mode"] = flipbook.Mode.ToString(),
            ["hold_min_seconds"] = flipbook.HoldMinSeconds,
            ["hold_max_seconds"] = flipbook.HoldMaxSeconds,
            ["auto_start"] = flipbook.AutoStart,
        };
    }
}
