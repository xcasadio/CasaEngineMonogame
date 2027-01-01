using CasaEngine.EditorServices.Publishing;
using CasaEngine.Shaders;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>
/// ADR-0602, the runtime proof of a published game: the effect of <c>Projects/SourceEffectSample</c>, published compiled,
/// loads by its id with no source and no derived file, whichever of the two types its catalogue entry names. The project
/// is copied to a path with an accent and a space.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class CompiledEffectAloneGpuTests
{
    [GpuTheory]
    [InlineData("fx")]
    [InlineData("mgfxc")]
    public void APublishedEffect_LoadsWithoutItsSources(string assetType)
    {
        string project = SourceEffectSampleCopy.Create();
        string root = Directory.CreateTempSubdirectory("casaengine-épreuve publiée-").FullName;
        try
        {
            var source = Path.Combine(root, "projet");
            Directory.Move(project, source);
            var game = Path.Combine(root, "Game");

            PublishGameFolder.Write(PublishPlan.Create(Path.Combine(source, "SourceEffectSample.json")), game, Compile);

            Assert.Empty(Directory.EnumerateFiles(game, "*.fx*", SearchOption.AllDirectories));
            var catalogue = Path.Combine(game, "AssetInfos.json");
            File.WriteAllText(catalogue, File.ReadAllText(catalogue)
                .Replace("\"asset_type\": \"fx\"", $"\"asset_type\": \"{assetType}\""));

            GpuDeviceHost.Instance.Invoke(() =>
            {
                var manager = EffectSourceLoaderGpuTests.NewManager(GpuDeviceHost.Instance.GraphicsDevice, game);

                using var handle = manager.Acquire<Effect>(SourceEffectSampleCopy.EffectId);

                Assert.NotNull(handle.Asset.Parameters["RippleStrength"]);
                Assert.NotNull(handle.Asset.Techniques["Ripple"]);
            });
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static CompiledEffect Compile(string sourceFile)
    {
        var compiled = ShaderCompiler.Compile(sourceFile, string.Empty, TargetPlatform.DesktopGL);
        return new CompiledEffect(compiled.ByteCode, compiled.Logs);
    }
}
