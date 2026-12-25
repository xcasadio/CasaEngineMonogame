using CasaEngine.Core.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Environment;

internal static class PhysicalAtmosphereSettingsJsonSerializer
{
    public static JObject Save(PhysicalAtmosphereSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new JObject
        {
            ["sun_direction"] = SaveVector3(settings.SunDirection),
            ["space_color"] = SaveColor(settings.SpaceColor),
            ["rayleigh_color"] = SaveColor(settings.RayleighColor),
            ["mie_color"] = SaveColor(settings.MieColor),
            ["sunset_color"] = SaveColor(settings.SunsetColor),
            ["ground_color"] = SaveColor(settings.GroundColor),
            ["atmosphere_density"] = settings.AtmosphereDensity,
            ["rayleigh_density"] = settings.RayleighDensity,
            ["mie_density"] = settings.MieDensity,
            ["mie_anisotropy"] = settings.MieAnisotropy,
            ["sun_intensity"] = settings.SunIntensity,
            ["sun_disc_size"] = settings.SunDiscSize,
            ["ground_falloff"] = settings.GroundFalloff,
            ["space_falloff"] = settings.SpaceFalloff,
            ["cubemap_size"] = settings.CubemapSize,
        };
    }

    public static PhysicalAtmosphereSettings Load(JObject element)
    {
        var settings = new PhysicalAtmosphereSettings();
        if (element is null)
        {
            return settings;
        }

        SettingsBlock.Read(element, "physical_atmosphere", "sun_direction", JsonHelper.GetVector3, value => settings.SunDirection = value, () => settings.SunDirection);
        SettingsBlock.Read(element, "physical_atmosphere", "space_color", JsonHelper.GetColor, value => settings.SpaceColor = value);
        SettingsBlock.Read(element, "physical_atmosphere", "rayleigh_color", JsonHelper.GetColor, value => settings.RayleighColor = value);
        SettingsBlock.Read(element, "physical_atmosphere", "mie_color", JsonHelper.GetColor, value => settings.MieColor = value);
        SettingsBlock.Read(element, "physical_atmosphere", "sunset_color", JsonHelper.GetColor, value => settings.SunsetColor = value);
        SettingsBlock.Read(element, "physical_atmosphere", "ground_color", JsonHelper.GetColor, value => settings.GroundColor = value);
        SettingsBlock.Read(element, "physical_atmosphere", "atmosphere_density", JsonHelper.GetSingle, value => settings.AtmosphereDensity = value, () => settings.AtmosphereDensity);
        SettingsBlock.Read(element, "physical_atmosphere", "rayleigh_density", JsonHelper.GetSingle, value => settings.RayleighDensity = value, () => settings.RayleighDensity);
        SettingsBlock.Read(element, "physical_atmosphere", "mie_density", JsonHelper.GetSingle, value => settings.MieDensity = value, () => settings.MieDensity);
        SettingsBlock.Read(element, "physical_atmosphere", "mie_anisotropy", JsonHelper.GetSingle, value => settings.MieAnisotropy = value, () => settings.MieAnisotropy);
        SettingsBlock.Read(element, "physical_atmosphere", "sun_intensity", JsonHelper.GetSingle, value => settings.SunIntensity = value, () => settings.SunIntensity);
        SettingsBlock.Read(element, "physical_atmosphere", "sun_disc_size", JsonHelper.GetSingle, value => settings.SunDiscSize = value, () => settings.SunDiscSize);
        SettingsBlock.Read(element, "physical_atmosphere", "ground_falloff", JsonHelper.GetSingle, value => settings.GroundFalloff = value, () => settings.GroundFalloff);
        SettingsBlock.Read(element, "physical_atmosphere", "space_falloff", JsonHelper.GetSingle, value => settings.SpaceFalloff = value, () => settings.SpaceFalloff);
        SettingsBlock.Read(element, "physical_atmosphere", "cubemap_size", JsonHelper.GetInt32,
            value => settings.CubemapSize = PhysicalAtmosphereEnvironmentGenerator.NormalizeCubemapSize(value), () => settings.CubemapSize);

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

    private static JObject SaveVector3(Vector3 value)
    {
        return new JObject
        {
            ["x"] = value.X,
            ["y"] = value.Y,
            ["z"] = value.Z,
        };
    }
}