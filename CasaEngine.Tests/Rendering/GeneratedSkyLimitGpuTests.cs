using System.Reflection;
using System.Runtime.CompilerServices;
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
using Xunit.Abstractions;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>ADR-0630: a sky that keeps changing keeps a bounded number of cubemaps in memory.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GeneratedSkyLimitGpuTests(ITestOutputHelper output)
{
    private const int CubemapSize = 16;

    [GpuFact]
    public void TwoHundredSkySettings_KeepOnlyTheLastOnes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = NewAssets();
            var view = NewView(assets, out var world);
            var cubemaps = new List<TextureCube>();

            for (var i = 0; i < 200; i++)
            {
                GeneratedSkies.Trim(assets);
                SetSky(world, i);
                cubemaps.Add(EnvironmentResolver.Resolve(view).BackgroundCubemap);
            }

            GeneratedSkies.Trim(assets);
            var alive = cubemaps.Count(cubemap => !cubemap.IsDisposed);
            // Six faces of CubemapSize² Vector4 texels; the default size of 128 weighs 64 times as much.
            output.WriteLine($"skies alive after 200 settings: {alive} (~{alive * 6L * CubemapSize * CubemapSize * 16 / 1024.0:F0} KB at {CubemapSize}, ~{alive * 6L * 128 * 128 * 16 / 1048576.0:F0} MB at 128)");
            Assert.Equal(GeneratedSkies.Limit, alive);
            Assert.False(cubemaps[^1].IsDisposed);
            Assert.Same(cubemaps[^1], EnvironmentResolver.Resolve(view).BackgroundCubemap);
        });
    }

    [GpuFact]
    public void SkiesDisplayedAtTheSameTime_AreAllKept_EvenBeyondTheLimit()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = NewAssets();
            var views = new RenderView[GeneratedSkies.Limit + 2];
            for (var i = 0; i < views.Length; i++)
            {
                views[i] = NewView(assets, out var world);
                SetSky(world, i);
            }

            var first = views.Select(view => EnvironmentResolver.Resolve(view).BackgroundCubemap).ToArray();
            for (var frame = 0; frame < 3; frame++)
            {
                GeneratedSkies.Trim(assets);
                for (var i = 0; i < views.Length; i++)
                {
                    // The same cube, not one rebuilt after it was freed.
                    Assert.Same(first[i], EnvironmentResolver.Resolve(views[i]).BackgroundCubemap);
                    Assert.False(first[i].IsDisposed);
                }
            }
        });
    }

    [GpuFact]
    public void AViewThatWasNotDrawnWhileItsSkyWasFreed_GetsANewOne()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = NewAssets();
            var idle = NewView(assets, out var idleWorld);
            SetSky(idleWorld, 1000);
            var first = EnvironmentResolver.Resolve(idle).BackgroundCubemap;

            var busy = NewView(assets, out var busyWorld);
            for (var i = 0; i <= GeneratedSkies.Limit; i++)
            {
                GeneratedSkies.Trim(assets);
                SetSky(busyWorld, i);
                EnvironmentResolver.Resolve(busy);
            }

            GeneratedSkies.Trim(assets);
            Assert.True(first.IsDisposed);
            Assert.False(EnvironmentResolver.Resolve(idle).BackgroundCubemap.IsDisposed);
        });
    }

    [GpuFact]
    public void APanoramaOfAProbe_IsReadOnce_AndDoesNotCountInTheLimit()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var directory = Directory.CreateTempSubdirectory("casaengine-probes-");
            try
            {
                var panoramas = new Dictionary<Guid, AssetInfo>();
                var assets = NewAssets(directory.FullName, panoramas);
                var view = NewView(assets, out var world);
                var files = new List<string>();
                for (var i = 0; i < 5; i++)
                {
                    var panorama = new AssetInfo(Guid.NewGuid()) { Name = $"probe{i}", FileName = $"probe{i}.png" };
                    panoramas.Add(panorama.Id, panorama);
                    files.Add(Path.Combine(directory.FullName, panorama.FileName));
                    WritePanorama(files[i]);

                    var environmentId = Guid.NewGuid();
                    using var registered = assets.Register(environmentId, new EnvironmentAsset { PanoramaAssetId = panorama.Id, PanoramaCubemapSize = CubemapSize });
                    AcquiredAssetHandleCache<EnvironmentAsset>.Acquire(assets, environmentId);
                    world.ReflectionProbes.Add(new ReflectionProbe { EnvironmentAssetId = environmentId, Position = new Vector3(1000 * i, 0, 0) });
                }

                SetSky(world, 0);
                var first = new TextureCube[5];
                for (var i = 0; i < 5; i++)
                {
                    first[i] = Display(assets, view, i);
                    Assert.NotNull(first[i]);
                }

                // Nothing is left to read: a probe that builds its cube again gets none.
                files.ForEach(File.Delete);
                for (var i = 0; i < 5; i++)
                {
                    Assert.Same(first[i], Display(assets, view, i));
                    Assert.False(first[i].IsDisposed);
                }
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        });
    }

    // One frame with the camera inside the probe: the cube the probe gives.
    private static TextureCube Display(AssetContentManager assets, RenderView view, int probe)
    {
        GeneratedSkies.Trim(assets);
        view.ViewpointOverride = new ViewpointOverride(Matrix.Identity, new Vector3(1000 * probe, 0, 0));
        EnvironmentResolver.Resolve(view);
        return ReflectionProbeResolver.Resolve(view).PrimaryCubemap;
    }

    private static void WritePanorama(string path)
    {
        using var texture = new Texture2D(GpuDeviceHost.Instance.GraphicsDevice, 4, 2);
        texture.SetData(Enumerable.Repeat(Color.CornflowerBlue, 8).ToArray());
        using var stream = File.Create(path);
        texture.SaveAsPng(stream, 4, 2);
    }

    private static void SetSky(World world, int index)
    {
        world.EnvironmentSettings.Type = EnvironmentType.Procedural;
        var sky = world.EnvironmentSettings.ProceduralSky.Clone();
        sky.CubemapSize = CubemapSize;
        sky.ZenithColor = new Color(index % 256, index / 256, 100);
        world.EnvironmentSettings.ProceduralSky = sky;
        world.EnvironmentSettings.MarkDirty();
    }

    private static AssetContentManager NewAssets(string projectPath = null, Dictionary<Guid, AssetInfo> infos = null)
    {
        var assets = new AssetContentManager();
        assets.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
        assets.RuntimeContext = new EngineRuntimeContext(new ProjectSettings(), projectPath ?? Path.GetTempPath(),
            id => infos != null && infos.TryGetValue(id, out var info) ? info : null);
        return assets;
    }

    // A game that never ran: the resolution only reads the asset manager of the game of the world.
    private static RenderView NewView(AssetContentManager assets, out World world)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        GC.SuppressFinalize(game);
        typeof(CasaEngineGame).GetField("<AssetContentManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, assets);
        world = new World();
        typeof(World).GetProperty(nameof(World.Game))!.SetValue(world, game);
        return new RenderView(world, new PerspectiveCameraComponent(), new BackBufferSurface(new Rectangle(0, 0, 8, 8)));
    }
}
