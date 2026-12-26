using CasaEngine.Core.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Environment;

public static class EnvironmentAssetJsonSerializer
{
    public static void Load(EnvironmentAsset environmentAsset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(environmentAsset);
        ArgumentNullException.ThrowIfNull(node);

        environmentAsset.Type = node["type"] is { } typeToken
            ? typeToken.GetEnum<EnvironmentType>()
            : EnvironmentType.Cubemap;
        environmentAsset.ProceduralSky = ProceduralSkySettingsJsonSerializer.Load(node["procedural_sky"] as JObject);
        environmentAsset.PhysicalAtmosphere = PhysicalAtmosphereSettingsJsonSerializer.Load(node["physical_atmosphere"] as JObject);
        environmentAsset.PanoramaAssetId = node["panorama_asset_id"]?.GetGuid() ?? Guid.Empty;
        environmentAsset.PanoramaCubemapSize = PanoramaEnvironmentGenerator.NormalizeCubemapSize(
            node["panorama_cubemap_size"]?.GetInt32() ?? PanoramaEnvironmentGenerator.DefaultCubemapSize);
        environmentAsset.BackgroundCubemapAssetId = node["background_cubemap_asset_id"]?.GetGuid() ?? Guid.Empty;
        environmentAsset.SpecularCubemapAssetId = node["specular_cubemap_asset_id"]?.GetGuid() ?? Guid.Empty;
        environmentAsset.AmbientColor = node["ambient_color"] is { } ambientColorToken
            ? ambientColorToken.GetVector3()
            : new Vector3(0.05f, 0.05f, 0.05f);
        environmentAsset.AmbientIntensity = node["ambient_intensity"]?.GetSingle() ?? 1.0f;
        environmentAsset.SpecularIntensity = node["specular_intensity"]?.GetSingle() ?? 1.0f;
    }
}