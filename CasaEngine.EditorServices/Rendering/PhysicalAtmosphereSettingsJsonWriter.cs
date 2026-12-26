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
