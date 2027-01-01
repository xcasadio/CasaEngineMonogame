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

    private static void SetSky(World world, int index)
    {
        world.EnvironmentSettings.Type = EnvironmentType.Procedural;
        var sky = world.EnvironmentSettings.ProceduralSky.Clone();
        sky.CubemapSize = CubemapSize;
        sky.ZenithColor = new Color(index % 256, index / 256, 100);
        world.EnvironmentSettings.ProceduralSky = sky;
        world.EnvironmentSettings.MarkDirty();
    }

    private static AssetContentManager NewAssets()
    {
        var assets = new AssetContentManager();
        assets.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
        assets.RuntimeContext = new EngineRuntimeContext(new ProjectSettings(), Path.GetTempPath(), _ => null);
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
