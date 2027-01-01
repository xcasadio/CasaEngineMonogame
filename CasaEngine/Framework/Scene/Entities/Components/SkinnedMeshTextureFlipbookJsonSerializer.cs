using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Reads the optional <c>texture_flipbooks</c> and <c>texture_flipbook_seed</c> keys of a skinned mesh component
/// (ADR-0425). The editor writes them.
/// </summary>
public static class SkinnedMeshTextureFlipbookJsonSerializer
{
    public const string FlipbooksKey = "texture_flipbooks";
    public const string SeedKey = "texture_flipbook_seed";
    public const string AssetIdKey = "texture_flipbooks_asset_id";

    // The list of a .textureFlipbooks asset (ADR-0649), in the format of a component.
    internal static IReadOnlyList<SkinnedMeshTextureFlipbook> LoadAssetList(string owner, JObject element)
    {
        if (element[FlipbooksKey] is not JArray flipbooks)
        {
            throw Invalid(owner, null, FlipbooksKey, "expected an array");
        }

        return ReadList(owner, flipbooks);
    }

    private static SkinnedMeshTextureFlipbook[] ReadList(string owner, JArray flipbooks)
    {
        var list = new SkinnedMeshTextureFlipbook[flipbooks.Count];
        for (int index = 0; index < flipbooks.Count; index++)
        {
            if (flipbooks[index] is not JObject flipbookNode)
            {
                throw Invalid(owner, null, $"{FlipbooksKey}[{index}]", "expected an object");
            }

            list[index] = Read(owner, flipbookNode);
        }

        return list;
    }

    /// <summary>
    /// Reads the flipbooks and the seed of <paramref name="element"/> into <paramref name="component"/>, which keeps them
    /// when the keys are absent. Invalid data throws an <see cref="InvalidDataException"/> that names the component, the
    /// texture and the key.
    /// </summary>
    public static void Load(SkinnedMeshComponent component, JObject element)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(element);

        string owner = $"Skinned mesh component '{component.Name}'";
        if (element.TryGetValue(SeedKey, out var seedNode) && seedNode.Type != JTokenType.Null)
        {
            if (seedNode.Type != JTokenType.Integer)
            {
                throw Invalid(owner, null, SeedKey, $"expected an integer, got {seedNode.ToString(Newtonsoft.Json.Formatting.None)}");
            }

            long seed = seedNode.Value<long>();
            if (seed < int.MinValue || seed > int.MaxValue)
            {
                throw Invalid(owner, null, SeedKey, $"{seed} is out of the 32-bit integer range");
            }

            component.TextureFlipbookSeed = (int)seed;
        }

        bool hasList = element.TryGetValue(FlipbooksKey, out var flipbooksNode) && flipbooksNode.Type != JTokenType.Null;
        if (element.TryGetValue(AssetIdKey, out var assetNode) && assetNode.Type != JTokenType.Null)
        {
            if (hasList)
            {
                throw Invalid(owner, null, AssetIdKey, $"a component has either '{AssetIdKey}' or '{FlipbooksKey}', not both");
            }

            if (assetNode.Type != JTokenType.String && assetNode.Type != JTokenType.Guid
                || !Guid.TryParse(assetNode.ToString(), out Guid assetId))
            {
                throw Invalid(owner, null, AssetIdKey, "expected an asset id");
            }

            component.TextureFlipbooksAssetId = assetId;
            return;
        }

        if (!hasList)
        {
            return;
        }

        if (flipbooksNode is not JArray flipbooks)
        {
            throw Invalid(owner, null, FlipbooksKey, "expected an array");
        }

        var list = ReadList(owner, flipbooks);
        component.TextureFlipbooksAssetId = Guid.Empty;
        component.ClearTextureFlipbooks();
        for (int index = 0; index < list.Length; index++)
        {
            component.AddTextureFlipbook(list[index]);
        }
    }

    private static SkinnedMeshTextureFlipbook Read(string owner, JObject node)
    {
        string texture = node["texture"]?.Type == JTokenType.String ? node["texture"].Value<string>() : null;
        if (string.IsNullOrEmpty(texture))
        {
            throw Invalid(owner, null, "texture", "a non-empty string is required");
        }

        int[] sourceValues = ReadIntegers(owner, texture, node["source"], "source", 4, 4);
        var source = new Rectangle(sourceValues[0], sourceValues[1], sourceValues[2], sourceValues[3]);
        if (source.X < 0 || source.Y < 0 || source.Width < 1 || source.Height < 1)
        {
            throw Invalid(owner, texture, "source", $"[{source.X}, {source.Y}, {source.Width}, {source.Height}] must start at 0 or more and be at least one texel wide and high");
        }

        var images = ReadImages(owner, texture, source, node["images"]);
        var framesToken = node["frames"];
        bool framesAbsent = framesToken == null || framesToken.Type == JTokenType.Null;
        var framesNode = framesAbsent ? new JArray() : framesToken as JArray;
        if (framesNode == null || (framesNode.Count == 0 && images.Length == 0))
        {
            throw Invalid(owner, texture, "frames", images.Length == 0 ? "a non-empty array is required when there is no image" : "expected an array");
        }

        var frames = new TextureFlipbookFrame[framesNode.Count];
        for (int index = 0; index < framesNode.Count; index++)
        {
            string key = $"frames[{index}]";
            if (framesNode[index] is not JObject frameNode)
            {
                throw Invalid(owner, texture, key, "expected an object");
            }

            var origin = ReadOrigin(owner, texture, source, frameNode["rect"], key + ".rect");
            float seconds = ReadSeconds(owner, texture, frameNode["seconds"], key + ".seconds", required: true, 0f);
            if (!(seconds > 0f))
            {
                throw Invalid(owner, texture, key + ".seconds", $"{seconds} must be greater than 0");
            }

            frames[index] = new TextureFlipbookFrame(origin, seconds);
        }

        var mode = TextureFlipbookMode.Loop;
        var modeNode = node["mode"];
        if (modeNode != null && modeNode.Type != JTokenType.Null)
        {
            if (modeNode.Type != JTokenType.String
                || !Enum.TryParse(modeNode.Value<string>(), true, out mode)
                || !Enum.IsDefined(mode))
            {
                throw Invalid(owner, texture, "mode", $"expected \"Loop\" or \"Once\", got {modeNode.ToString(Newtonsoft.Json.Formatting.None)}");
            }
        }

        float holdMin = ReadSeconds(owner, texture, node["hold_min_seconds"], "hold_min_seconds", required: false, 0f);
        float holdMax = ReadSeconds(owner, texture, node["hold_max_seconds"], "hold_max_seconds", required: false, 0f);
        if (holdMin < 0f)
        {
            throw Invalid(owner, texture, "hold_min_seconds", $"{holdMin} must be 0 or more");
        }

        if (holdMax < holdMin)
        {
            throw Invalid(owner, texture, "hold_max_seconds", $"{holdMax} is under hold_min_seconds {holdMin}");
        }

        bool autoStart = true;
        var autoStartNode = node["auto_start"];
        if (autoStartNode != null && autoStartNode.Type != JTokenType.Null)
        {
            if (autoStartNode.Type != JTokenType.Boolean)
            {
                throw Invalid(owner, texture, "auto_start", "expected true or false");
            }

            autoStart = autoStartNode.Value<bool>();
        }

        return new SkinnedMeshTextureFlipbook(texture, source, frames, mode, holdMin, holdMax, autoStart, images);
    }

    private static TextureFlipbookImage[] ReadImages(string owner, string texture, Rectangle source, JToken node)
    {
        if (node == null || node.Type == JTokenType.Null)
        {
            return Array.Empty<TextureFlipbookImage>();
        }

        if (node is not JArray array)
        {
            throw Invalid(owner, texture, "images", "expected an array");
        }

        var images = new TextureFlipbookImage[array.Count];
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < array.Count; index++)
        {
            string key = $"images[{index}]";
            if (array[index] is not JObject imageNode)
            {
                throw Invalid(owner, texture, key, "expected an object");
            }

            string name = imageNode["name"]?.Type == JTokenType.String ? imageNode["name"].Value<string>() : null;
            if (string.IsNullOrEmpty(name))
            {
                throw Invalid(owner, texture, key + ".name", "a non-empty string is required");
            }

            if (!names.Add(name))
            {
                throw Invalid(owner, texture, key + ".name", $"another image is already named '{name}'");
            }

            images[index] = new TextureFlipbookImage(name, ReadOrigin(owner, texture, source, imageNode["rect"], key + ".rect"));
        }

        return images;
    }

    // The rectangle of a frame or of an image: [x, y], or four integers of the size of the source rectangle.
    private static Point ReadOrigin(string owner, string texture, Rectangle source, JToken node, string key)
    {
        int[] rect = ReadIntegers(owner, texture, node, key, 2, 4);
        if (rect.Length == 3)
        {
            throw Invalid(owner, texture, key, "expected [x, y] or [x, y, width, height]");
        }

        if (rect.Length == 4 && (rect[2] != source.Width || rect[3] != source.Height))
        {
            throw Invalid(owner, texture, key, $"the size {rect[2]} x {rect[3]} is not the size {source.Width} x {source.Height} of the source rectangle");
        }

        if (rect[0] < 0 || rect[1] < 0)
        {
            throw Invalid(owner, texture, key, $"[{rect[0]}, {rect[1]}] must start at 0 or more");
        }

        return new Point(rect[0], rect[1]);
    }

    private static int[] ReadIntegers(string owner, string texture, JToken node, string key, int minCount, int maxCount)
    {
        if (node is not JArray array || array.Count < minCount || array.Count > maxCount)
        {
            string expected = minCount == maxCount ? $"an array of {minCount} integers" : $"an array of {minCount} to {maxCount} integers";
            throw Invalid(owner, texture, key, $"expected {expected}");
        }

        var values = new int[array.Count];
        for (int index = 0; index < array.Count; index++)
        {
            if (array[index].Type != JTokenType.Integer)
            {
                throw Invalid(owner, texture, key, $"value {index} is not an integer");
            }

            long value = array[index].Value<long>();
            if (value < int.MinValue || value > int.MaxValue)
            {
                throw Invalid(owner, texture, key, $"value {index} is out of the 32-bit integer range");
            }

            values[index] = (int)value;
        }

        return values;
    }

    private static float ReadSeconds(string owner, string texture, JToken node, string key, bool required, float fallback)
    {
        if (node == null || node.Type == JTokenType.Null)
        {
            if (required)
            {
                throw Invalid(owner, texture, key, "a number of seconds is required");
            }

            return fallback;
        }

        if (node.Type != JTokenType.Integer && node.Type != JTokenType.Float)
        {
            throw Invalid(owner, texture, key, "expected a number of seconds");
        }

        float value = node.Value<float>();
        if (!float.IsFinite(value))
        {
            throw Invalid(owner, texture, key, $"{value} is not finite");
        }

        return value;
    }

    private static InvalidDataException Invalid(string owner, string texture, string key, string detail)
    {
        string where = texture == null ? string.Empty : $", texture flipbook of texture '{texture}'";
        return new InvalidDataException($"{owner}{where}: invalid '{key}': {detail}.");
    }
}
