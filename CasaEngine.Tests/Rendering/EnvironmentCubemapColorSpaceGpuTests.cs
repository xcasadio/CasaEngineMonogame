using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0106: the environment tells the shaders which cubemaps hold linear light, so that they do not decode them a second
/// time. Only a cube built from a <c>.hdr</c> panorama does. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class EnvironmentCubemapColorSpaceGpuTests
{
    [GpuFact]
    public void TheCubemapsOfAHdrPanorama_AreAnnouncedAsLinear() => Check("sky.hdr", WriteHdr, expectedLinear: true);

    [GpuFact]
    public void TheCubemapsOfAnSrgbPanorama_AreNotAnnouncedAsLinear() => Check("sky.png", WritePng, expectedLinear: false);

    private static void Check(string fileName, Action<string> write, bool expectedLinear)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            string folder = Directory.CreateTempSubdirectory("casaengine-environment-").FullName;
            try
            {
                write(Path.Combine(folder, fileName));

                var panorama = new AssetInfo(Guid.NewGuid()) { Name = "sky", FileName = fileName };
                var assets = new AssetContentManager();
                assets.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
                assets.RuntimeContext = new EngineRuntimeContext(
                    new ProjectSettings(), folder, id => id == panorama.Id ? panorama : null);

                var world = new World();
                SetGame(world, assets);
                world.EnvironmentSettings.PanoramaAssetId = panorama.Id;
                world.EnvironmentSettings.PanoramaCubemapSize = 16;
                var surface = new BackBufferSurface(new Rectangle(0, 0, 8, 8));

                ResolvedEnvironmentSettings resolved =
                    EnvironmentResolver.Resolve(new RenderView(world, new PerspectiveCameraComponent(), surface));

                Assert.NotNull(resolved.BackgroundCubemap);
                Assert.Same(resolved.BackgroundCubemap, resolved.SpecularEnvironmentCubemap);
                Assert.Equal(expectedLinear, resolved.BackgroundCubemapIsLinear);
                Assert.Equal(expectedLinear, resolved.SpecularEnvironmentCubemapIsLinear);
                resolved.BackgroundCubemap.Dispose();
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    // A game that never ran: the resolution only reads the asset manager of the game of the world.
    private static void SetGame(World world, AssetContentManager assets)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        GC.SuppressFinalize(game);
        typeof(CasaEngineGame).GetField("<AssetContentManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, assets);
        typeof(World).GetProperty(nameof(World.Game))!.SetValue(world, game);
    }

    // A 4x2 Radiance file, too narrow to be run-length encoded: every texel is the RGBE value of a radiance of (2, 1, 0.5).
    private static void WriteHdr(string path)
    {
        using var stream = File.Create(path);
        stream.Write(Encoding.ASCII.GetBytes("#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y 2 +X 4\n"));
        for (int i = 0; i < 8; i++)
        {
            stream.Write([128, 64, 32, 130]);
        }
    }

    private static void WritePng(string path)
    {
        using var texture = new Texture2D(GpuDeviceHost.Instance.GraphicsDevice, 4, 2);
        texture.SetData(Enumerable.Repeat(Color.CornflowerBlue, 8).ToArray());
        using var stream = File.Create(path);
        texture.SaveAsPng(stream, 4, 2);
    }
}
