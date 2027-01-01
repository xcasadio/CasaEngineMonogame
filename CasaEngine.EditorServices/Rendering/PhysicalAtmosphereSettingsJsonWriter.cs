using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Rendering;

/// <summary>Writes the physical atmosphere block that the engine reads (ADR-0527).</summary>
internal static class PhysicalAtmosphereSettingsJsonWriter
{
    public static JObject Save(PhysicalAtmosphereSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new JObject
        {
            ["sun_direction"] = JsonValueWriter.SaveVector3(settings.SunDirection),
            ["space_color"] = JsonValueWriter.SaveColor(settings.SpaceColor),
            ["rayleigh_color"] = JsonValueWriter.SaveColor(settings.RayleighColor),
            ["mie_color"] = JsonValueWriter.SaveColor(settings.MieColor),
            ["sunset_color"] = JsonValueWriter.SaveColor(settings.SunsetColor),
            ["ground_color"] = JsonValueWriter.SaveColor(settings.GroundColor),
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
}
