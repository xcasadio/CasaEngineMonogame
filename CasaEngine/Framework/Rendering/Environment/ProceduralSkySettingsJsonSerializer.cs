using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Environment;

internal static class ProceduralSkySettingsJsonSerializer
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

    public static ProceduralSkySettings Load(JObject element)
    {
        var settings = new ProceduralSkySettings();
        if (element is null)
        {
            return settings;
        }

        SettingsBlock.Read(element, "procedural_sky", "zenith_color", JsonHelper.GetColor, value => settings.ZenithColor = value);
        SettingsBlock.Read(element, "procedural_sky", "horizon_color", JsonHelper.GetColor, value => settings.HorizonColor = value);
        SettingsBlock.Read(element, "procedural_sky", "ground_color", JsonHelper.GetColor, value => settings.GroundColor = value);
        SettingsBlock.Read(element, "procedural_sky", "sky_exponent", JsonHelper.GetSingle, value => settings.SkyExponent = value, () => settings.SkyExponent);
        SettingsBlock.Read(element, "procedural_sky", "ground_exponent", JsonHelper.GetSingle, value => settings.GroundExponent = value, () => settings.GroundExponent);
        SettingsBlock.Read(element, "procedural_sky", "cubemap_size", JsonHelper.GetInt32,
            value => settings.CubemapSize = ProceduralSkyEnvironmentGenerator.NormalizeCubemapSize(value), () => settings.CubemapSize);

        return settings;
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