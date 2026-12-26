using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The exact text of a whole world, with every environment setting away from its default, and of a default one.</summary>
public sealed class WorldEnvironmentWriterReferenceTests
{
    [Fact]
    public void ADefaultWorld_IsWrittenAsTheReferenceText()
    {
        AssertReference("world-default.json", new World { Name = "Reference" });
    }

    [Fact]
    public void AWorldThatSetsItsWholeEnvironment_IsWrittenAsTheReferenceText()
    {
        var world = new World { Name = "Reference" };
        var settings = world.EnvironmentSettings;
        settings.Type = EnvironmentType.PhysicalAtmosphere;
        settings.BackgroundMode = EnvironmentBackgroundMode.Environment;
        settings.BackgroundColor = new Color(1, 2, 3, 4);
        settings.EnvironmentAssetId = new Guid("11111111-1111-1111-1111-111111111111");
        settings.ProceduralSky = new ProceduralSkySettings
        {
            ZenithColor = new Color(5, 6, 7, 8),
            HorizonColor = new Color(9, 10, 11, 12),
            GroundColor = new Color(13, 14, 15, 16),
            SkyExponent = 2.5f,
            GroundExponent = 3.5f,
            CubemapSize = 64,
        };
        settings.PhysicalAtmosphere = new PhysicalAtmosphereSettings
        {
            SunDirection = new Vector3(0.25f, 0.5f, 0.75f),
            SpaceColor = new Color(17, 18, 19, 20),
            RayleighColor = new Color(21, 22, 23, 24),
            MieColor = new Color(25, 26, 27, 28),
            SunsetColor = new Color(29, 30, 31, 32),
            GroundColor = new Color(33, 34, 35, 36),
            AtmosphereDensity = 1.5f,
            RayleighDensity = 1.25f,
            MieDensity = 0.5f,
            MieAnisotropy = 0.25f,
            SunIntensity = 8f,
            SunDiscSize = 0.125f,
            GroundFalloff = 2f,
            SpaceFalloff = 3f,
            CubemapSize = 32,
        };
        settings.PanoramaAssetId = new Guid("22222222-2222-2222-2222-222222222222");
        settings.PanoramaCubemapSize = 256;
        settings.BackgroundCubemapAssetId = new Guid("33333333-3333-3333-3333-333333333333");
        settings.SpecularEnvironmentCubemapAssetId = new Guid("44444444-4444-4444-4444-444444444444");
        settings.AmbientSource = AmbientSource.Flat;
        settings.AmbientColor = new Vector3(0.125f, 0.25f, 0.5f);
        settings.AmbientIntensity = 2f;
        settings.SpecularIntensity = 3f;

        var shadows = settings.Shadows;
        shadows.Enabled = true;
        shadows.Resolution = 2048;
        shadows.DepthBias = 0.5f;
        shadows.NormalBias = 0.25f;
        shadows.MaxDistance = 50f;
        shadows.Mode = ShadowMode.MultiplyLitColor;
        shadows.ShadowColor = new Vector3(0.25f, 0.5f, 0.75f);
        shadows.FilterRadius = 1.5f;
        shadows.FilterTaps = 32;
        shadows.FadeDistance = 5f;
        shadows.DepthRange = 60f;
        shadows.Projection = ShadowProjection.Perspective;
        shadows.LightDistance = 70f;
        shadows.ViewWidth = 80f;
        shadows.ViewHeight = 90f;
        shadows.NearPlane = 2f;
        shadows.FarPlane = 300f;

        var pipeline = settings.ColorPipeline;
        pipeline.Mode = ColorPipelineMode.LinearHdr;
        pipeline.Tonemapper = TonemapOperator.Reinhard;
        pipeline.AntiAliasing = AntiAliasingMode.Fxaa;
        pipeline.Exposure = 2f;
        pipeline.BloomEnabled = true;
        pipeline.BloomThreshold = 1.5f;
        pipeline.BloomIntensity = 0.75f;
        pipeline.BloomRadius = 2f;
        pipeline.SsaoEnabled = true;
        pipeline.SsaoRadius = 0.25f;
        pipeline.SsaoIntensity = 1.5f;
        pipeline.SsaoBias = 0.125f;
        pipeline.Brightness = 1.25f;
        pipeline.Contrast = 1.5f;
        pipeline.ColorOffset = new Vector3(0.25f, -0.25f, 0.5f);

        var fog = settings.Fog;
        fog.Mode = FogMode.Exponential;
        fog.Color = new Vector3(0.25f, 0.5f, 0.75f);
        fog.Start = 5f;
        fog.End = 50f;
        fog.Density = 0.125f;
        fog.HeightFalloffEnabled = true;
        fog.Height = 3f;
        fog.HeightFalloff = 0.5f;
        fog.MaxOpacity = 0.75f;

        settings.DepthWarp.Enabled = true;
        settings.DepthWarp.PivotHeight = 4f;
        settings.DepthWarp.Strength = 0.5f;

        AssertReference("world-full-environment.json", world);
    }

    private static void AssertReference(string fixture, World world)
    {
        var root = new JObject();
        EditorEntityJsonSerializer.SaveWorld(world, root);
        string actual = root.ToString().Replace(world.Id.ToString(), "<id>");

        string expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditorServices", "Fixtures", fixture));
        Assert.Equal(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));
    }
}
