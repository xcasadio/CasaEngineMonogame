using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Rendering.Shadows;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using XnaTextureCube = Microsoft.Xna.Framework.Graphics.TextureCube;

namespace CasaEngine.Framework.Rendering.Environment;

/// <summary>
/// Mutable world-scoped environment settings used as the source of truth for a scene.
/// </summary>
public sealed class WorldEnvironmentSettings
{
    private int _version;
    private Vector3 _ambientColor = new(0.05f, 0.05f, 0.05f);
    private float _ambientIntensity = 1.0f;
    private float _specularIntensity = 1.0f;

    public EnvironmentType Type { get; set; } = EnvironmentType.None;

    public EnvironmentBackgroundMode BackgroundMode { get; set; } = EnvironmentBackgroundMode.LegacyClearColor;

    public Color BackgroundColor { get; set; } = Color.CornflowerBlue;

    public Guid EnvironmentAssetId { get; set; } = Guid.Empty;

    public ProceduralSkySettings ProceduralSky { get; set; } = new();

    public PhysicalAtmosphereSettings PhysicalAtmosphere { get; set; } = new();

    public Guid PanoramaAssetId { get; set; } = Guid.Empty;

    public int PanoramaCubemapSize { get; set; } = PanoramaEnvironmentGenerator.DefaultCubemapSize;

    public Guid BackgroundCubemapAssetId { get; set; } = Guid.Empty;

    public Guid SpecularEnvironmentCubemapAssetId { get; set; } = Guid.Empty;

    public XnaTextureCube BackgroundCubemap { get; set; }

    public XnaTextureCube SpecularEnvironmentCubemap { get; set; }

    public ShadowSettings Shadows { get; } = new();

    /// <summary>
    /// Colour pipeline of the world (<see cref="ColorPipelineMode.Legacy"/> by default). Serialized as
    /// <c>color_pipeline</c>, omitted while every field has its default value.
    /// </summary>
    public ColorPipelineSettings ColorPipeline { get; } = new();

    /// <summary>
    /// Fog of the world (<see cref="FogMode.Off"/> by default). Serialized as <c>fog</c>, omitted while every field has
    /// its default value (ADR-0288).
    /// </summary>
    public FogSettings Fog { get; } = new();

    /// <summary>
    /// Render-only depth warp of the world (disabled by default). Serialized as <c>depth_warp</c>, omitted while every
    /// field has its default value (ADR-0289).
    /// </summary>
    public DepthWarpSettings DepthWarp { get; } = new();

    /// <summary>
    /// Where the ambient term comes from. <see cref="AmbientSource.Auto"/> (default) keeps the historical behaviour;
    /// <see cref="AmbientSource.Flat"/> uses the flat ambient colour even when a reflection cube is bound.
    /// Serialized as <c>ambient_source</c>, omitted when <see cref="AmbientSource.Auto"/>.
    /// </summary>
    public AmbientSource AmbientSource { get; set; } = AmbientSource.Auto;

    public Vector3 AmbientColor
    {
        get => _ambientColor;
        set => _ambientColor = EnvironmentLightingSanitizer.NormalizeAmbientColor(value);
    }

    public float AmbientIntensity
    {
        get => _ambientIntensity;
        set => _ambientIntensity = EnvironmentLightingSanitizer.NormalizeIntensity(value);
    }

    public float SpecularIntensity
    {
        get => _specularIntensity;
        set => _specularIntensity = EnvironmentLightingSanitizer.NormalizeIntensity(value);
    }

    public bool IsDirty { get; private set; }

    public int Version => _version;

    public void ResetToDefaults()
    {
        // The resolved-environment cache is reused while the version is unchanged and the source is clean, and this method
        // leaves the source clean: bump the version so a view resolved before the reset resolves again (ADR-0288).
        _version++;
        Type = EnvironmentType.None;
        BackgroundMode = EnvironmentBackgroundMode.LegacyClearColor;
        BackgroundColor = Color.CornflowerBlue;
        EnvironmentAssetId = Guid.Empty;
        ProceduralSky = new ProceduralSkySettings();
        PhysicalAtmosphere = new PhysicalAtmosphereSettings();
        PanoramaAssetId = Guid.Empty;
        PanoramaCubemapSize = PanoramaEnvironmentGenerator.DefaultCubemapSize;
        BackgroundCubemapAssetId = Guid.Empty;
        SpecularEnvironmentCubemapAssetId = Guid.Empty;
        BackgroundCubemap = null;
        SpecularEnvironmentCubemap = null;
        AmbientColor = new Vector3(0.05f, 0.05f, 0.05f);
        AmbientIntensity = 1.0f;
        AmbientSource = AmbientSource.Auto;
        SpecularIntensity = 1.0f;
        Shadows.ResetToDefaults();
        ColorPipeline.ResetToDefaults();
        Fog.ResetToDefaults();
        DepthWarp.ResetToDefaults();
        IsDirty = false;
    }

    public void Load(JObject element)
    {
        ArgumentNullException.ThrowIfNull(element);

        // ResetToDefaults bumps the version, so a load always invalidates the resolved-environment cache (ADR-0288).
        ResetToDefaults();

        if (element.TryGetValue("type", StringComparison.OrdinalIgnoreCase, out var typeNode))
        {
            Type = typeNode.GetEnum<EnvironmentType>();
        }

        if (element.TryGetValue("background_mode", StringComparison.OrdinalIgnoreCase, out var backgroundModeNode))
        {
            BackgroundMode = backgroundModeNode.GetEnum<EnvironmentBackgroundMode>();
        }

        if (element.TryGetValue("background_color", StringComparison.OrdinalIgnoreCase, out var backgroundColorNode))
        {
            BackgroundColor = backgroundColorNode.GetColor();
        }

        if (element.TryGetValue("environment_asset_id", StringComparison.OrdinalIgnoreCase, out var environmentAssetIdNode))
        {
            EnvironmentAssetId = environmentAssetIdNode.GetGuid();
        }

        if (element.TryGetValue("procedural_sky", StringComparison.OrdinalIgnoreCase, out var proceduralSkyNode))
        {
            ProceduralSky = ProceduralSkySettingsJsonSerializer.Load(proceduralSkyNode as JObject);
        }

        if (element.TryGetValue("physical_atmosphere", StringComparison.OrdinalIgnoreCase, out var physicalAtmosphereNode))
        {
            PhysicalAtmosphere = PhysicalAtmosphereSettingsJsonSerializer.Load(physicalAtmosphereNode as JObject);
        }

        if (element.TryGetValue("panorama_asset_id", StringComparison.OrdinalIgnoreCase, out var panoramaAssetIdNode))
        {
            PanoramaAssetId = panoramaAssetIdNode.GetGuid();
        }

        if (element.TryGetValue("panorama_cubemap_size", StringComparison.OrdinalIgnoreCase, out var panoramaCubemapSizeNode))
        {
            PanoramaCubemapSize = PanoramaEnvironmentGenerator.NormalizeCubemapSize(panoramaCubemapSizeNode.GetInt32());
        }

        if (element.TryGetValue("background_cubemap_asset_id", StringComparison.OrdinalIgnoreCase, out var backgroundCubemapAssetIdNode))
        {
            BackgroundCubemapAssetId = backgroundCubemapAssetIdNode.GetGuid();
        }

        if (element.TryGetValue("specular_cubemap_asset_id", StringComparison.OrdinalIgnoreCase, out var specularCubemapAssetIdNode))
        {
            SpecularEnvironmentCubemapAssetId = specularCubemapAssetIdNode.GetGuid();
        }

        if (element.TryGetValue("ambient_color", StringComparison.OrdinalIgnoreCase, out var ambientColorNode))
        {
            AmbientColor = ambientColorNode.GetVector3();
        }

        if (element.TryGetValue("ambient_intensity", StringComparison.OrdinalIgnoreCase, out var ambientIntensityNode))
        {
            AmbientIntensity = ambientIntensityNode.GetSingle();
        }

        if (element.TryGetValue("specular_intensity", StringComparison.OrdinalIgnoreCase, out var specularIntensityNode))
        {
            SpecularIntensity = specularIntensityNode.GetSingle();
        }

        if (element.TryGetValue("ambient_source", StringComparison.OrdinalIgnoreCase, out var ambientSourceNode))
        {
            AmbientSource = ambientSourceNode.GetEnum<AmbientSource>();
        }

        if (element.TryGetValue("shadows", StringComparison.OrdinalIgnoreCase, out var shadowsNode))
        {
            Shadows.Load(shadowsNode as JObject);
        }

        if (element.TryGetValue("color_pipeline", StringComparison.OrdinalIgnoreCase, out var colorPipelineNode))
        {
            ColorPipeline.Load(colorPipelineNode as JObject);
        }

        if (element.TryGetValue("fog", StringComparison.OrdinalIgnoreCase, out var fogNode))
        {
            Fog.Load(fogNode as JObject);
        }

        if (element.TryGetValue("depth_warp", StringComparison.OrdinalIgnoreCase, out var depthWarpNode))
        {
            DepthWarp.Load(depthWarpNode as JObject);
        }
    }

    public void Save(JObject element)
    {
        ArgumentNullException.ThrowIfNull(element);

        element["type"] = Type.ToString();
        element["background_mode"] = BackgroundMode.ToString();
        element["background_color"] = SaveColor(BackgroundColor);
        element["environment_asset_id"] = EnvironmentAssetId.ToString();
        element["procedural_sky"] = ProceduralSkySettingsJsonSerializer.Save(ProceduralSky);
        element["physical_atmosphere"] = PhysicalAtmosphereSettingsJsonSerializer.Save(PhysicalAtmosphere);
        element["panorama_asset_id"] = PanoramaAssetId.ToString();
        element["panorama_cubemap_size"] = PanoramaCubemapSize;
        element["background_cubemap_asset_id"] = BackgroundCubemapAssetId.ToString();
        element["specular_cubemap_asset_id"] = SpecularEnvironmentCubemapAssetId.ToString();
        element["ambient_color"] = SaveVector3(AmbientColor);
        element["ambient_intensity"] = AmbientIntensity;
        element["specular_intensity"] = SpecularIntensity;

        if (AmbientSource != AmbientSource.Auto)
        {
            element["ambient_source"] = AmbientSource.ToString();
        }
        else
        {
            element.Remove("ambient_source");
        }

        var shadowsNode = new JObject();
        Shadows.Save(shadowsNode);
        element["shadows"] = shadowsNode;

        if (!ColorPipeline.IsDefault)
        {
            var colorPipelineNode = new JObject();
            ColorPipeline.Save(colorPipelineNode);
            element["color_pipeline"] = colorPipelineNode;
        }
        else
        {
            element.Remove("color_pipeline");
        }

        if (!Fog.IsDefault)
        {
            var fogNode = new JObject();
            Fog.Save(fogNode);
            element["fog"] = fogNode;
        }
        else
        {
            element.Remove("fog");
        }

        if (!DepthWarp.IsDefault)
        {
            var depthWarpNode = new JObject();
            DepthWarp.Save(depthWarpNode);
            element["depth_warp"] = depthWarpNode;
        }
        else
        {
            element.Remove("depth_warp");
        }
    }

    public void MarkDirty()
    {
        IsDirty = true;
        _version++;
    }

    public void MarkClean()
    {
        IsDirty = false;
    }

    public WorldEnvironmentSettings Clone()
    {
        var clone = new WorldEnvironmentSettings
        {
            Type = Type,
            BackgroundMode = BackgroundMode,
            BackgroundColor = BackgroundColor,
            EnvironmentAssetId = EnvironmentAssetId,
            ProceduralSky = ProceduralSky.Clone(),
            PhysicalAtmosphere = PhysicalAtmosphere.Clone(),
            PanoramaAssetId = PanoramaAssetId,
            PanoramaCubemapSize = PanoramaCubemapSize,
            BackgroundCubemapAssetId = BackgroundCubemapAssetId,
            SpecularEnvironmentCubemapAssetId = SpecularEnvironmentCubemapAssetId,
            BackgroundCubemap = BackgroundCubemap,
            SpecularEnvironmentCubemap = SpecularEnvironmentCubemap,
            AmbientColor = AmbientColor,
            AmbientIntensity = AmbientIntensity,
            SpecularIntensity = SpecularIntensity,
            AmbientSource = AmbientSource,
        };

        clone.Shadows.CopyFrom(Shadows);
        clone.ColorPipeline.CopyFrom(ColorPipeline);
        clone.Fog.CopyFrom(Fog);
        clone.DepthWarp.CopyFrom(DepthWarp);
        return clone;
    }

    public void CopyFrom(WorldEnvironmentSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);

        Type = other.Type;
        BackgroundMode = other.BackgroundMode;
        BackgroundColor = other.BackgroundColor;
        EnvironmentAssetId = other.EnvironmentAssetId;
        ProceduralSky = other.ProceduralSky.Clone();
        PhysicalAtmosphere = other.PhysicalAtmosphere.Clone();
        PanoramaAssetId = other.PanoramaAssetId;
        PanoramaCubemapSize = other.PanoramaCubemapSize;
        BackgroundCubemapAssetId = other.BackgroundCubemapAssetId;
        SpecularEnvironmentCubemapAssetId = other.SpecularEnvironmentCubemapAssetId;
        BackgroundCubemap = other.BackgroundCubemap;
        SpecularEnvironmentCubemap = other.SpecularEnvironmentCubemap;
        AmbientColor = other.AmbientColor;
        AmbientIntensity = other.AmbientIntensity;
        SpecularIntensity = other.SpecularIntensity;
        AmbientSource = other.AmbientSource;
        Shadows.CopyFrom(other.Shadows);
        ColorPipeline.CopyFrom(other.ColorPipeline);
        Fog.CopyFrom(other.Fog);
        DepthWarp.CopyFrom(other.DepthWarp);

        // Whatever the content of the source, a copy is a change the resolved-environment cache has not seen (ADR-0288).
        _version++;
        IsDirty = other.IsDirty;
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