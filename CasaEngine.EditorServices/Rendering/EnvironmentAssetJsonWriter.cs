using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Rendering;

/// <summary>Writes the <c>.environment</c> asset that the engine reads (ADR-0527).</summary>
public static class EnvironmentAssetJsonWriter
{
    public static void Save(EnvironmentAsset environmentAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(environmentAsset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = environmentAsset.Id.ToString();
        node["name"] = environmentAsset.Name;
        node["type"] = environmentAsset.Type.ToString();
        node["procedural_sky"] = ProceduralSkySettingsJsonWriter.Save(environmentAsset.ProceduralSky);
        node["physical_atmosphere"] = PhysicalAtmosphereSettingsJsonWriter.Save(environmentAsset.PhysicalAtmosphere);
        node["panorama_asset_id"] = environmentAsset.PanoramaAssetId.ToString();
        node["panorama_cubemap_size"] = environmentAsset.PanoramaCubemapSize;
        node["background_cubemap_asset_id"] = environmentAsset.BackgroundCubemapAssetId.ToString();
        node["specular_cubemap_asset_id"] = environmentAsset.SpecularCubemapAssetId.ToString();
        node["ambient_color"] = SaveVector3(environmentAsset.AmbientColor);
        node["ambient_intensity"] = environmentAsset.AmbientIntensity;
        node["specular_intensity"] = environmentAsset.SpecularIntensity;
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
