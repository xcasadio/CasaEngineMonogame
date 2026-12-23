using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>Rendering layer selected independently for each model component.</summary>
public enum MeshRenderLayer
{
    Default,
    Background,
}

internal static class MeshRenderLayerJson
{
    internal static MeshRenderLayer ReadLayer(JObject element, string componentType)
    {
        if (!element.TryGetValue("render_layer", out var token))
        {
            return MeshRenderLayer.Default;
        }

        if (token.Type == JTokenType.String)
        {
            switch (token.Value<string>())
            {
                case "default": return MeshRenderLayer.Default;
                case "background": return MeshRenderLayer.Background;
            }
        }

        throw new InvalidDataException(
            $"{componentType}: invalid 'render_layer' {token.ToString(Formatting.None)}: expected \"default\" or \"background\".");
    }

    internal static int ReadPriority(JObject element, string componentType)
    {
        if (!element.TryGetValue("background_priority", out var token))
        {
            return 0;
        }

        if (token.Type == JTokenType.Integer
            && int.TryParse(token.ToString(Formatting.None), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int priority))
        {
            return priority;
        }

        throw new InvalidDataException(
            $"{componentType}: invalid 'background_priority' {token.ToString(Formatting.None)}: expected a signed 32-bit JSON integer.");
    }
}
