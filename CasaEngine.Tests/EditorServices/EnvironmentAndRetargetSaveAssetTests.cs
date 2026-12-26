using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>Environment assets and retarget profiles are saved by the common asset writer and read back by the engine.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EnvironmentAndRetargetSaveAssetTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-environment-save-");
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;

    public EnvironmentAndRetargetSaveAssetTests() => EngineEnvironment.ProjectPath = _root.FullName;

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _root.Delete(recursive: true);
    }

    [Fact]
    public void AnEnvironmentAsset_SavedByTheAssetWriter_IsReadBack()
    {
        var asset = new EnvironmentAsset
        {
            Name = "Sky",
            Type = EnvironmentType.Procedural,
            ProceduralSky = new ProceduralSkySettings { SkyExponent = 2.5f },
            PhysicalAtmosphere = new PhysicalAtmosphereSettings { MieDensity = 0.5f },
            AmbientColor = new Vector3(0.125f, 0.25f, 0.5f),
        };

        EditorAssetWriterService.SaveAsset("Sky.environment", asset);

        var loader = new EnvironmentAssetLoader();
        var loaded = Assert.IsType<EnvironmentAsset>(
            loader.LoadAsset(Path.Combine(_root.FullName, "Sky.environment"), new AssetContentManager()));
        Assert.Equal(asset.Id, loaded.Id);
        Assert.Equal("Sky", loaded.Name);
        Assert.Equal(EnvironmentType.Procedural, loaded.Type);
        Assert.Equal(2.5f, loaded.ProceduralSky.SkyExponent);
        Assert.Equal(0.5f, loaded.PhysicalAtmosphere.MieDensity);
        Assert.Equal(asset.AmbientColor, loaded.AmbientColor);
    }

    [Fact]
    public void ARetargetProfile_SavedByTheAssetWriter_IsReadBack()
    {
        var profile = new RetargetProfileAsset
        {
            Name = "Retarget",
            SourceSkeletonAssetId = Guid.NewGuid(),
            TargetSkeletonAssetId = Guid.NewGuid(),
            SourceUpAxis = RetargetAxis.PositiveZ,
        };
        profile.JointMappings.Add(new RetargetJointMappingAsset { SourceJointName = "hip", TargetJointName = "pelvis" });

        EditorAssetWriterService.SaveAsset("Hero.retargetProfile", profile);

        var loaded = new RetargetProfileAsset();
        loaded.Load(JObject.Parse(File.ReadAllText(Path.Combine(_root.FullName, "Hero.retargetProfile"))));
        Assert.Equal(profile.Id, loaded.Id);
        Assert.Equal(profile.SourceSkeletonAssetId, loaded.SourceSkeletonAssetId);
        Assert.Equal(profile.TargetSkeletonAssetId, loaded.TargetSkeletonAssetId);
        Assert.Equal(RetargetAxis.PositiveZ, loaded.SourceUpAxis);
        Assert.Equal("pelvis", Assert.Single(loaded.JointMappings).TargetJointName);
    }
}
