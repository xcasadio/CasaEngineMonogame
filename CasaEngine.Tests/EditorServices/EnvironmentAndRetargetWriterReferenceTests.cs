using CasaEngine.EditorServices.Animations;
using CasaEngine.EditorServices.Rendering;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The exact text of an environment asset and of a retarget profile: every key and their order.</summary>
public sealed class EnvironmentAndRetargetWriterReferenceTests
{
    [Fact]
    public void AnEnvironmentAsset_IsWrittenAsTheReferenceText()
    {
        var asset = new EnvironmentAsset
        {
            Name = "Sky",
            Type = EnvironmentType.Procedural,
            ProceduralSky = new ProceduralSkySettings
            {
                ZenithColor = new Color(5, 6, 7, 8),
                HorizonColor = new Color(9, 10, 11, 12),
                GroundColor = new Color(13, 14, 15, 16),
                SkyExponent = 2.5f,
                GroundExponent = 3.5f,
                CubemapSize = 64,
            },
            PhysicalAtmosphere = new PhysicalAtmosphereSettings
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
            },
            PanoramaAssetId = new Guid("22222222-2222-2222-2222-222222222222"),
            PanoramaCubemapSize = 256,
            BackgroundCubemapAssetId = new Guid("33333333-3333-3333-3333-333333333333"),
            SpecularCubemapAssetId = new Guid("44444444-4444-4444-4444-444444444444"),
            AmbientColor = new Vector3(0.125f, 0.25f, 0.5f),
            AmbientIntensity = 2f,
            SpecularIntensity = 3f,
        };
        var node = new JObject();

        EnvironmentAssetJsonWriter.Save(asset, node);

        AssertReference("environment-asset.json", node, asset.Id);
    }

    [Fact]
    public void ARetargetProfile_IsWrittenAsTheReferenceText()
    {
        var profile = new RetargetProfileAsset
        {
            Name = "Retarget",
            SourceSkeletonAssetId = new Guid("11111111-1111-1111-1111-111111111111"),
            TargetSkeletonAssetId = new Guid("22222222-2222-2222-2222-222222222222"),
            ReferencePoseMode = RetargetReferencePoseMode.BindPose,
            SourceForwardAxis = RetargetAxis.NegativeZ,
            SourceUpAxis = RetargetAxis.PositiveZ,
            TargetForwardAxis = RetargetAxis.PositiveX,
            TargetUpAxis = RetargetAxis.NegativeY,
            RootTranslationScale = 2.5f,
        };
        profile.JointMappings.Add(new RetargetJointMappingAsset { SourceJointName = "hip", TargetJointName = "pelvis", TranslationScale = 0.5f });
        profile.JointMappings.Add(new RetargetJointMappingAsset { SourceJointName = "head", TargetJointName = "head" });
        var node = new JObject();

        RetargetProfileAssetJsonWriter.Save(profile, node);

        AssertReference("retarget-profile.json", node, profile.Id);
    }

    private static void AssertReference(string fixture, JObject node, Guid id)
    {
        string actual = node.ToString().Replace(id.ToString(), "<id>");
        string expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditorServices", "Fixtures", fixture));
        Assert.Equal(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));
    }
}
