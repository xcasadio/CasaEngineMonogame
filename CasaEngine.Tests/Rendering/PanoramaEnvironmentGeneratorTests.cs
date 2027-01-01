using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Tests.Serialization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

[Collection(ProjectEnvironmentCollection.Name)]
public class PanoramaEnvironmentGeneratorTests
{
    [Fact]
    public void GetOrCreateCubemap_AMissingPanoramaFile_WarnsOnce_WithItsPath()
    {
        using var warnings = WarningCapture.Start();
        var info = new AssetInfo(Guid.NewGuid()) { Name = "sky", FileName = $"sky-{Guid.NewGuid():N}.png" };
        EditorAssetCatalogService.Add(info);
        try
        {
            var manager = new AssetContentManager();

            for (var index = 0; index < 3; index++)
            {
                Assert.Null(PanoramaEnvironmentGenerator.GetOrCreateCubemap(manager, info.Id, 64));
            }

            Assert.Contains(info.FileName, Assert.Single(warnings.Containing(info.FileName)));
        }
        finally
        {
            EditorAssetCatalogService.TryRemoveEntry(info.Id, out _);
        }
    }

    [Fact]
    public void GetPanoramaUv_MapsWorldForwardToPanoramaCenter()
    {
        Vector2 uv = PanoramaEnvironmentGenerator.GetPanoramaUv(Vector3.Forward);

        Assert.Equal(0.5f, uv.X, 3);
        Assert.Equal(0.5f, uv.Y, 3);
    }

    [Fact]
    public void GetDirectionForFace_MapsNegativeZFaceCenterToWorldForward()
    {
        Vector3 direction = PanoramaEnvironmentGenerator.GetDirectionForFace(CubeMapFace.NegativeZ, 0.0f, 0.0f);

        Assert.True(Vector3.Distance(Vector3.Forward, direction) < 0.0001f);
    }

    [Fact]
    public void CreateGeneratedCubemapAssetId_IsStableForSameInput()
    {
        Guid panoramaAssetId = Guid.Parse("70d0f0d8-0eb4-4f75-9273-33175f3c97cf");

        Guid first = PanoramaEnvironmentGenerator.CreateGeneratedCubemapAssetId(panoramaAssetId, 256);
        Guid second = PanoramaEnvironmentGenerator.CreateGeneratedCubemapAssetId(panoramaAssetId, 256);
        Guid third = PanoramaEnvironmentGenerator.CreateGeneratedCubemapAssetId(panoramaAssetId, 512);

        Assert.Equal(first, second);
        Assert.NotEqual(first, third);
    }
}