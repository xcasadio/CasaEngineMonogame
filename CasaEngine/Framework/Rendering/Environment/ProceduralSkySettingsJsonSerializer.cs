using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Environment;

internal static class ProceduralSkySettingsJsonSerializer
{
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
}