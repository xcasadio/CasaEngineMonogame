using System.Globalization;
using System.Numerics;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>The text of a mask of lighting layers in a world file (ADR-0608): <c>"Layer1, Layer3"</c>, <c>"All"</c> or <c>"None"</c>.</summary>
internal static class LightingLayersText
{
    public const string Key = "lighting_layers";

    public static string Format(LightingLayers layers)
    {
        if (layers == LightingLayers.None || layers == LightingLayers.All)
        {
            return layers.ToString();
        }

        if ((layers & ~LightingLayers.All) != 0)
        {
            return ((uint)layers).ToString(CultureInfo.InvariantCulture);
        }

        // Not Enum.ToString: the first layer has two names, and the one it picks is not promised.
        var names = new List<string>();
        for (uint bits = (uint)layers; bits != 0; bits &= bits - 1)
        {
            names.Add("Layer" + (BitOperations.TrailingZeroCount(bits) + 1).ToString(CultureInfo.InvariantCulture));
        }

        return string.Join(", ", names);
    }

    /// <summary>The mask of a component node: the default one without the key, and with a warning when its value cannot be read.</summary>
    public static LightingLayers Read(JObject element, string owner)
    {
        if (element[Key] is not { Type: not JTokenType.Null } token)
        {
            return LightingLayers.Default;
        }

        if (token.Type is JTokenType.String or JTokenType.Integer
            && Enum.TryParse(token.ToString(), ignoreCase: false, out LightingLayers layers))
        {
            return layers;
        }

        Logs.WriteWarning($"Cannot read '{Key}' of {owner} from '{token.ToString(Newtonsoft.Json.Formatting.None)}': the default layer is used.");
        return LightingLayers.Default;
    }
}
