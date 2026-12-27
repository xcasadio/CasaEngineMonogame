using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Rendering;

/// <summary>Writes the procedural sky block that the engine reads (ADR-0527).</summary>
internal static class ProceduralSkySettingsJsonWriter
{
    public static JObject Save(ProceduralSkySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new JObject
        {
            ["zenith_color"] = SaveColor(settings.ZenithColor),
            ["horizon_color"] = SaveColor(settings.HorizonColor),
            ["ground_color"] = SaveColor(settings.GroundColor),
            ["sky_exponent"] = settings.SkyExponent,
            ["ground_exponent"] = settings.GroundExponent,
            ["cubemap_size"] = settings.CubemapSize,
        };
    }

    private static JObject SaveColor(Color value)
    {
        return new JObject
        {
            ["r"] = value.R,
            ["g"] = value.G,
            ["b"] = value.B,
            ["a"] = value.A,
        };
    }
}
