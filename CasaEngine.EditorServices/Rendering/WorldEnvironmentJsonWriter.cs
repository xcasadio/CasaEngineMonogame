using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shadows;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Rendering;

/// <summary>
/// Writes the environment block of a world that <see cref="WorldEnvironmentSettings.Load"/> reads (ADR-0527), and the
/// blocks it holds.
/// </summary>
public static class WorldEnvironmentJsonWriter
{
    public static void Save(WorldEnvironmentSettings settings, JObject element)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(element);

        element["type"] = settings.Type.ToString();
        element["background_mode"] = settings.BackgroundMode.ToString();
        element["background_color"] = SaveColor(settings.BackgroundColor);
        element["environment_asset_id"] = settings.EnvironmentAssetId.ToString();
        element["procedural_sky"] = ProceduralSkySettingsJsonSerializer.Save(settings.ProceduralSky);
        element["physical_atmosphere"] = PhysicalAtmosphereSettingsJsonSerializer.Save(settings.PhysicalAtmosphere);
        element["panorama_asset_id"] = settings.PanoramaAssetId.ToString();
        element["panorama_cubemap_size"] = settings.PanoramaCubemapSize;
        element["background_cubemap_asset_id"] = settings.BackgroundCubemapAssetId.ToString();
        element["specular_cubemap_asset_id"] = settings.SpecularEnvironmentCubemapAssetId.ToString();
        element["ambient_color"] = SaveVector3(settings.AmbientColor);
        element["ambient_intensity"] = settings.AmbientIntensity;
        element["specular_intensity"] = settings.SpecularIntensity;

        if (settings.AmbientSource != AmbientSource.Auto)
        {
            element["ambient_source"] = settings.AmbientSource.ToString();
        }
        else
        {
            element.Remove("ambient_source");
        }

        var shadowsNode = new JObject();
        Save(settings.Shadows, shadowsNode);
        element["shadows"] = shadowsNode;

        if (!settings.ColorPipeline.IsDefault)
        {
            var colorPipelineNode = new JObject();
            Save(settings.ColorPipeline, colorPipelineNode);
            element["color_pipeline"] = colorPipelineNode;
        }
        else
        {
            element.Remove("color_pipeline");
        }

        if (!settings.Fog.IsDefault)
        {
            var fogNode = new JObject();
            Save(settings.Fog, fogNode);
            element["fog"] = fogNode;
        }
        else
        {
            element.Remove("fog");
        }

        if (!settings.DepthWarp.IsDefault)
        {
            var depthWarpNode = new JObject();
            Save(settings.DepthWarp, depthWarpNode);
            element["depth_warp"] = depthWarpNode;
        }
        else
        {
            element.Remove("depth_warp");
        }
    }

    public static void Save(FogSettings settings, JObject element)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(element);

        element["mode"] = settings.Mode.ToString();
        element["color"] = new JObject
        {
            ["x"] = settings.Color.X,
            ["y"] = settings.Color.Y,
            ["z"] = settings.Color.Z,
        };
        element["start"] = settings.Start;
        element["end"] = settings.End;
        element["density"] = settings.Density;
        element["height_falloff_enabled"] = settings.HeightFalloffEnabled;
        element["height"] = settings.Height;
        element["height_falloff"] = settings.HeightFalloff;
        element["max_opacity"] = settings.MaxOpacity;
    }

    public static void Save(DepthWarpSettings settings, JObject element)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(element);

        element["enabled"] = settings.Enabled;
        element["pivot_height"] = settings.PivotHeight;
        element["strength"] = settings.Strength;
    }

    public static void Save(ColorPipelineSettings settings, JObject element)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(element);

        element["mode"] = settings.Mode.ToString();
        element["tonemapper"] = settings.Tonemapper.ToString();
        element["anti_aliasing"] = settings.AntiAliasing.ToString();
        element["exposure"] = settings.Exposure;
        element["bloom_enabled"] = settings.BloomEnabled;
        element["bloom_threshold"] = settings.BloomThreshold;
        element["bloom_intensity"] = settings.BloomIntensity;
        element["bloom_radius"] = settings.BloomRadius;
        element["ssao_enabled"] = settings.SsaoEnabled;
        element["ssao_radius"] = settings.SsaoRadius;
        element["ssao_intensity"] = settings.SsaoIntensity;
        element["ssao_bias"] = settings.SsaoBias;

        // The three image settings are written only when they differ from their default and removed otherwise, so a world
        // that already has a color_pipeline object for another reason does not gain a key (ADR-0156).
        if (settings.Brightness != ColorPipelineSettings.DefaultBrightness)
        {
            element["brightness"] = settings.Brightness;
        }
        else
        {
            element.Remove("brightness");
        }

        if (settings.Contrast != ColorPipelineSettings.DefaultContrast)
        {
            element["contrast"] = settings.Contrast;
        }
        else
        {
            element.Remove("contrast");
        }

        if (settings.ColorOffset != Vector3.Zero)
        {
            element["color_offset"] = new JObject
            {
                ["x"] = settings.ColorOffset.X,
                ["y"] = settings.ColorOffset.Y,
                ["z"] = settings.ColorOffset.Z,
            };
        }
        else
        {
            element.Remove("color_offset");
        }
    }

    public static void Save(ShadowSettings settings, JObject element)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(element);

        element["enabled"] = settings.Enabled;
        element["resolution"] = settings.Resolution;
        element["depth_bias"] = settings.DepthBias;
        element["normal_bias"] = settings.NormalBias;
        element["max_distance"] = settings.MaxDistance;

        // The fields below are optional in the file: written only when they differ from the defaults, so existing worlds keep
        // their format, and a stale key is removed.
        if (settings.Mode != ShadowMode.OccludeDirectLight)
        {
            element["mode"] = settings.Mode.ToString();
        }
        else
        {
            element.Remove("mode");
        }

        if (settings.ShadowColor != Vector3.Zero)
        {
            element["shadow_color"] = new JObject
            {
                ["x"] = settings.ShadowColor.X,
                ["y"] = settings.ShadowColor.Y,
                ["z"] = settings.ShadowColor.Z,
            };
        }
        else
        {
            element.Remove("shadow_color");
        }

        if (settings.FilterRadius > 0.0f)
        {
            element["filter_radius"] = settings.FilterRadius;
        }
        else
        {
            element.Remove("filter_radius");
        }

        if (settings.FilterTaps != ShadowSettings.DefaultFilterTaps)
        {
            element["filter_taps"] = settings.FilterTaps;
        }
        else
        {
            element.Remove("filter_taps");
        }

        if (settings.FadeDistance > 0.0f)
        {
            element["fade_distance"] = settings.FadeDistance;
        }
        else
        {
            element.Remove("fade_distance");
        }

        if (settings.DepthRange > 0.0f)
        {
            element["depth_range"] = settings.DepthRange;
        }
        else
        {
            element.Remove("depth_range");
        }

        if (settings.Projection != ShadowProjection.Orthographic)
        {
            element["projection"] = settings.Projection.ToString();
        }
        else
        {
            element.Remove("projection");
        }

        SaveIfNotDefault(element, "light_distance", settings.LightDistance, ShadowSettings.DefaultPerspectiveExtent);
        SaveIfNotDefault(element, "view_width", settings.ViewWidth, ShadowSettings.DefaultPerspectiveExtent);
        SaveIfNotDefault(element, "view_height", settings.ViewHeight, ShadowSettings.DefaultPerspectiveExtent);
        SaveIfNotDefault(element, "near_plane", settings.NearPlane, ShadowSettings.DefaultNearPlane);
        SaveIfNotDefault(element, "far_plane", settings.FarPlane, ShadowSettings.DefaultFarPlane);
    }

    private static void SaveIfNotDefault(JObject element, string key, float value, float defaultValue)
    {
        if (value != defaultValue)
        {
            element[key] = value;
        }
        else
        {
            element.Remove(key);
        }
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
