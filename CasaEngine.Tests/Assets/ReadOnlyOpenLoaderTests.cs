using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Shaders;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>The texture and compiled effect loaders only read their file: they ask for no write access to it.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ReadOnlyOpenLoaderTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-read-only-open-");

    [GpuFact]
    public void ATexture_LoadsFromAReadOnlyFile_BesideAnotherReader_AndCanBeReplacedAfterwards()
    {
        string file = Path.Combine(_root.FullName, "Pixel.png");
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var texture = new Texture2D(GpuDeviceHost.Instance.GraphicsDevice, 2, 2);
            using var stream = File.Create(file);
            texture.SaveAsPng(stream, 2, 2);
        });

        AssertLoadsReadOnly(new Texture2DLoader(), file);
    }

    [GpuFact]
    public void ACompiledEffect_LoadsFromAReadOnlyFile_BesideAnotherReader_AndCanBeReplacedAfterwards()
    {
        string project = SourceEffectSampleCopy.Create();
        string file = Path.Combine(_root.FullName, "Ripple.mgfxc");
        try
        {
            ProjectEffectCompileResult result = ProjectEffectCache.Compile(project, "Effects/Ripple.fx", TargetPlatform.DesktopGL);
            Assert.True(result.Succeeded, result.Logs);
            File.WriteAllBytes(file, CompiledEffectCacheFile.ReadByteCode(
                project, Path.Combine(project, "Effects", "Ripple.fx"), CompiledEffectCacheFile.DesktopGLProfile));
        }
        finally
        {
            Directory.Delete(project, true);
        }

        AssertLoadsReadOnly(new EffectLoader(), file);
    }

    private static void AssertLoadsReadOnly(IAssetLoader loader, string file)
    {
        File.SetAttributes(file, FileAttributes.ReadOnly);

        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                var assetContentManager = new AssetContentManager();
                assetContentManager.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
                using var loaded = (IDisposable)loader.LoadAsset(file, assetContentManager);
                Assert.NotNull(loaded);
            });
        }

        // The loader closed the file: the editor can put another one in its place.
        File.SetAttributes(file, FileAttributes.Normal);
        File.Delete(file);
    }

    public void Dispose()
    {
        foreach (var file in _root.GetFiles())
        {
            file.Attributes = FileAttributes.Normal;
        }

        _root.Delete(recursive: true);
    }
}
