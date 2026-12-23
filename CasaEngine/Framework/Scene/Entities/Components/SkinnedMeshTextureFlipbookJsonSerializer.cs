using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Reads and writes the optional <c>texture_flipbooks</c> and <c>texture_flipbook_seed</c> keys of a skinned mesh component
/// (ADR-0398). The runtime reads; the editor writes.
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

    /// <summary>Writes the flipbooks only when there is one, and the seed only when it is set.</summary>
    public static void Save(SkinnedMeshComponent component, JObject node)
    {
        ArgumentNullException.ThrowIfNull(component);
        ArgumentNullException.ThrowIfNull(node);

        if (component.TextureFlipbookSeed is int seed)
        {
            node[SeedKey] = seed;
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

        node[FlipbooksKey] = array;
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

        if (node["frames"] is not JArray framesNode || framesNode.Count == 0)
        {
            throw Invalid(component, texture, "frames", "a non-empty array is required");
        }

        var frames = new TextureFlipbookFrame[framesNode.Count];
        for (int index = 0; index < framesNode.Count; index++)
        {
            string key = $"frames[{index}]";
            if (framesNode[index] is not JObject frameNode)
            {
                throw Invalid(component, texture, key, "expected an object");
            }

            int[] rect = ReadIntegers(component, texture, frameNode["rect"], key + ".rect", 2, 4);
            if (rect.Length == 3)
            {
                throw Invalid(component, texture, key + ".rect", "expected [x, y] or [x, y, width, height]");
            }

            if (rect.Length == 4 && (rect[2] != source.Width || rect[3] != source.Height))
            {
                throw Invalid(component, texture, key + ".rect", $"the size {rect[2]} x {rect[3]} is not the size {source.Width} x {source.Height} of the source rectangle");
            }

            if (rect[0] < 0 || rect[1] < 0)
            {
                throw Invalid(component, texture, key + ".rect", $"[{rect[0]}, {rect[1]}] must start at 0 or more");
            }

            float seconds = ReadSeconds(component, texture, frameNode["seconds"], key + ".seconds", required: true, 0f);
            if (!(seconds > 0f))
            {
                throw Invalid(component, texture, key + ".seconds", $"{seconds} must be greater than 0");
            }

            frames[index] = new TextureFlipbookFrame(new Point(rect[0], rect[1]), seconds);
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

        return new SkinnedMeshTextureFlipbook(texture, source, frames, mode, holdMin, holdMax, autoStart);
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
