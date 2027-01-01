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

    /// <summary>
    /// Reads the flipbooks and the seed of <paramref name="element"/> into <paramref name="component"/>, which keeps them
    /// when the keys are absent. Invalid data throws an <see cref="InvalidDataException"/> that names the component, the
    /// texture and the key.
    /// </summary>
    public static void Load(SkinnedMeshComponent component, JObject element)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(element);

        if (element.TryGetValue(SeedKey, out var seedNode) && seedNode.Type != JTokenType.Null)
        {
            if (seedNode.Type != JTokenType.Integer)
            {
                throw Invalid(component, null, SeedKey, $"expected an integer, got {seedNode.ToString(Newtonsoft.Json.Formatting.None)}");
            }

            long seed = seedNode.Value<long>();
            if (seed < int.MinValue || seed > int.MaxValue)
            {
                throw Invalid(component, null, SeedKey, $"{seed} is out of the 32-bit integer range");
            }

            component.TextureFlipbookSeed = (int)seed;
        }

        if (!element.TryGetValue(FlipbooksKey, out var flipbooksNode) || flipbooksNode.Type == JTokenType.Null)
        {
            return;
        }

        if (flipbooksNode is not JArray flipbooks)
        {
            throw Invalid(component, null, FlipbooksKey, "expected an array");
        }

        component.ClearTextureFlipbooks();
        for (int index = 0; index < flipbooks.Count; index++)
        {
            if (flipbooks[index] is not JObject flipbookNode)
            {
                throw Invalid(component, null, $"{FlipbooksKey}[{index}]", "expected an object");
            }

            component.AddTextureFlipbook(Read(component, flipbookNode));
        }
    }

    private static SkinnedMeshTextureFlipbook Read(SkinnedMeshComponent component, JObject node)
    {
        string texture = node["texture"]?.Type == JTokenType.String ? node["texture"].Value<string>() : null;
        if (string.IsNullOrEmpty(texture))
        {
            throw Invalid(component, null, "texture", "a non-empty string is required");
        }

        int[] sourceValues = ReadIntegers(component, texture, node["source"], "source", 4, 4);
        var source = new Rectangle(sourceValues[0], sourceValues[1], sourceValues[2], sourceValues[3]);
        if (source.X < 0 || source.Y < 0 || source.Width < 1 || source.Height < 1)
        {
            throw Invalid(component, texture, "source", $"[{source.X}, {source.Y}, {source.Width}, {source.Height}] must start at 0 or more and be at least one texel wide and high");
        }

        var images = ReadImages(component, texture, source, node["images"]);
        var framesToken = node["frames"];
        bool framesAbsent = framesToken == null || framesToken.Type == JTokenType.Null;
        var framesNode = framesAbsent ? new JArray() : framesToken as JArray;
        if (framesNode == null || (framesNode.Count == 0 && images.Length == 0))
        {
            throw Invalid(component, texture, "frames", images.Length == 0 ? "a non-empty array is required when there is no image" : "expected an array");
        }

        var frames = new TextureFlipbookFrame[framesNode.Count];
        for (int index = 0; index < framesNode.Count; index++)
        {
            string key = $"frames[{index}]";
            if (framesNode[index] is not JObject frameNode)
            {
                throw Invalid(component, texture, key, "expected an object");
            }

            var origin = ReadOrigin(component, texture, source, frameNode["rect"], key + ".rect");
            float seconds = ReadSeconds(component, texture, frameNode["seconds"], key + ".seconds", required: true, 0f);
            if (!(seconds > 0f))
            {
                throw Invalid(component, texture, key + ".seconds", $"{seconds} must be greater than 0");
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
                throw Invalid(component, texture, "mode", $"expected \"Loop\" or \"Once\", got {modeNode.ToString(Newtonsoft.Json.Formatting.None)}");
            }
        }

        float holdMin = ReadSeconds(component, texture, node["hold_min_seconds"], "hold_min_seconds", required: false, 0f);
        float holdMax = ReadSeconds(component, texture, node["hold_max_seconds"], "hold_max_seconds", required: false, 0f);
        if (holdMin < 0f)
        {
            throw Invalid(component, texture, "hold_min_seconds", $"{holdMin} must be 0 or more");
        }

        if (holdMax < holdMin)
        {
            throw Invalid(component, texture, "hold_max_seconds", $"{holdMax} is under hold_min_seconds {holdMin}");
        }

        bool autoStart = true;
        var autoStartNode = node["auto_start"];
        if (autoStartNode != null && autoStartNode.Type != JTokenType.Null)
        {
            if (autoStartNode.Type != JTokenType.Boolean)
            {
                throw Invalid(component, texture, "auto_start", "expected true or false");
            }

            autoStart = autoStartNode.Value<bool>();
        }

        return new SkinnedMeshTextureFlipbook(texture, source, frames, mode, holdMin, holdMax, autoStart, images);
    }

    private static TextureFlipbookImage[] ReadImages(SkinnedMeshComponent component, string texture, Rectangle source, JToken node)
    {
        if (node == null || node.Type == JTokenType.Null)
        {
            return Array.Empty<TextureFlipbookImage>();
        }

        if (node is not JArray array)
        {
            throw Invalid(component, texture, "images", "expected an array");
        }

        var images = new TextureFlipbookImage[array.Count];
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < array.Count; index++)
        {
            string key = $"images[{index}]";
            if (array[index] is not JObject imageNode)
            {
                throw Invalid(component, texture, key, "expected an object");
            }

            string name = imageNode["name"]?.Type == JTokenType.String ? imageNode["name"].Value<string>() : null;
            if (string.IsNullOrEmpty(name))
            {
                throw Invalid(component, texture, key + ".name", "a non-empty string is required");
            }

            if (!names.Add(name))
            {
                throw Invalid(component, texture, key + ".name", $"another image is already named '{name}'");
            }

            images[index] = new TextureFlipbookImage(name, ReadOrigin(component, texture, source, imageNode["rect"], key + ".rect"));
        }

        return images;
    }

    // The rectangle of a frame or of an image: [x, y], or four integers of the size of the source rectangle.
    private static Point ReadOrigin(SkinnedMeshComponent component, string texture, Rectangle source, JToken node, string key)
    {
        int[] rect = ReadIntegers(component, texture, node, key, 2, 4);
        if (rect.Length == 3)
        {
            throw Invalid(component, texture, key, "expected [x, y] or [x, y, width, height]");
        }

        if (rect.Length == 4 && (rect[2] != source.Width || rect[3] != source.Height))
        {
            throw Invalid(component, texture, key, $"the size {rect[2]} x {rect[3]} is not the size {source.Width} x {source.Height} of the source rectangle");
        }

        if (rect[0] < 0 || rect[1] < 0)
        {
            throw Invalid(component, texture, key, $"[{rect[0]}, {rect[1]}] must start at 0 or more");
        }

        return new Point(rect[0], rect[1]);
    }

    private static int[] ReadIntegers(SkinnedMeshComponent component, string texture, JToken node, string key, int minCount, int maxCount)
    {
        if (node is not JArray array || array.Count < minCount || array.Count > maxCount)
        {
            string expected = minCount == maxCount ? $"an array of {minCount} integers" : $"an array of {minCount} to {maxCount} integers";
            throw Invalid(component, texture, key, $"expected {expected}");
        }

        var values = new int[array.Count];
        for (int index = 0; index < array.Count; index++)
        {
            if (array[index].Type != JTokenType.Integer)
            {
                throw Invalid(component, texture, key, $"value {index} is not an integer");
            }

            long value = array[index].Value<long>();
            if (value < int.MinValue || value > int.MaxValue)
            {
                throw Invalid(component, texture, key, $"value {index} is out of the 32-bit integer range");
            }

            values[index] = (int)value;
        }

        return values;
    }

    private static float ReadSeconds(SkinnedMeshComponent component, string texture, JToken node, string key, bool required, float fallback)
    {
        if (node == null || node.Type == JTokenType.Null)
        {
            if (required)
            {
                throw Invalid(component, texture, key, "a number of seconds is required");
            }

            return fallback;
        }

        if (node.Type != JTokenType.Integer && node.Type != JTokenType.Float)
        {
            throw Invalid(component, texture, key, "expected a number of seconds");
        }

        float value = node.Value<float>();
        if (!float.IsFinite(value))
        {
            throw Invalid(component, texture, key, $"{value} is not finite");
        }

        return value;
    }

    private static InvalidDataException Invalid(SkinnedMeshComponent component, string texture, string key, string detail)
    {
        string where = texture == null ? string.Empty : $", texture flipbook of texture '{texture}'";
        return new InvalidDataException($"Skinned mesh component '{component.Name}'{where}: invalid '{key}': {detail}.");
    }
}
