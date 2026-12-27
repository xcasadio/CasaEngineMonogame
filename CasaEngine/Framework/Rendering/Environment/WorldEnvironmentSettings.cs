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
    /// its default value (ADR-0321).
    /// </summary>
    public FogSettings Fog { get; } = new();

    /// <summary>
    /// Render-only depth warp of the world (disabled by default). Serialized as <c>depth_warp</c>, omitted while every
    /// field has its default value (ADR-0322).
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
        // leaves the source clean: bump the version so a view resolved before the reset resolves again (ADR-0321).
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

        // ResetToDefaults bumps the version, so a load always invalidates the resolved-environment cache (ADR-0321).
        ResetToDefaults();

        SettingsBlock.ReadEnum<EnvironmentType>(element, "environment", "type", value => Type = value);
        SettingsBlock.ReadEnum<EnvironmentBackgroundMode>(element, "environment", "background_mode", value => BackgroundMode = value);
        SettingsBlock.Read(element, "environment", "background_color", JsonHelper.GetColor, value => BackgroundColor = value);
        SettingsBlock.Read(element, "environment", "environment_asset_id", JsonHelper.GetGuid, value => EnvironmentAssetId = value);

        if (SettingsBlock.ReadBlock(element, "block 'environment'", "procedural_sky") is { } proceduralSky)
        {
            ProceduralSky = ProceduralSkySettingsJsonSerializer.Load(proceduralSky);
        }

        if (SettingsBlock.ReadBlock(element, "block 'environment'", "physical_atmosphere") is { } physicalAtmosphere)
        {
            PhysicalAtmosphere = PhysicalAtmosphereSettingsJsonSerializer.Load(physicalAtmosphere);
        }

        SettingsBlock.Read(element, "environment", "panorama_asset_id", JsonHelper.GetGuid, value => PanoramaAssetId = value);
        SettingsBlock.Read(element, "environment", "panorama_cubemap_size", JsonHelper.GetInt32,
            value => PanoramaCubemapSize = PanoramaEnvironmentGenerator.NormalizeCubemapSize(value), () => PanoramaCubemapSize);
        SettingsBlock.Read(element, "environment", "background_cubemap_asset_id", JsonHelper.GetGuid, value => BackgroundCubemapAssetId = value);
        SettingsBlock.Read(element, "environment", "specular_cubemap_asset_id", JsonHelper.GetGuid, value => SpecularEnvironmentCubemapAssetId = value);
        SettingsBlock.Read(element, "environment", "ambient_color", JsonHelper.GetVector3, value => AmbientColor = value, () => AmbientColor);
        SettingsBlock.Read(element, "environment", "ambient_intensity", JsonHelper.GetSingle, value => AmbientIntensity = value, () => AmbientIntensity);
        SettingsBlock.Read(element, "environment", "specular_intensity", JsonHelper.GetSingle, value => SpecularIntensity = value, () => SpecularIntensity);
        SettingsBlock.ReadEnum<AmbientSource>(element, "environment", "ambient_source", value => AmbientSource = value);

        // A block with the wrong shape leaves the defaults that ResetToDefaults put there.
        Shadows.Load(SettingsBlock.ReadBlock(element, "block 'environment'", "shadows"));
        ColorPipeline.Load(SettingsBlock.ReadBlock(element, "block 'environment'", "color_pipeline"));
        Fog.Load(SettingsBlock.ReadBlock(element, "block 'environment'", "fog"));
        DepthWarp.Load(SettingsBlock.ReadBlock(element, "block 'environment'", "depth_warp"));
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

        // Whatever the content of the source, a copy is a change the resolved-environment cache has not seen (ADR-0321).
        _version++;
        IsDirty = other.IsDirty;
    }
}