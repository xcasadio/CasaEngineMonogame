using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The resolved environment cached on a view belongs to the environment settings it was resolved from: a view that changes
/// world, or override, resolves again even when the new settings have the same version and are not dirty, as a world just
/// read from its file is (version 0, clean).
/// </summary>
public class ResolvedEnvironmentCacheTests
{
    private static readonly Vector3 WhiteAmbient = new(1.0f, 1.0f, 1.0f);

    private static WorldEnvironmentSettings LoadSettingsWithAmbient(Vector3 ambient)
    {
        var settings = new WorldEnvironmentSettings();
        settings.Load(new JObject
        {
            ["type"] = "None",
            ["ambient_color"] = new JObject { ["x"] = ambient.X, ["y"] = ambient.Y, ["z"] = ambient.Z },
        });
        return settings;
    }

    [Fact]
    public void Resolve_FollowsTheWorldOfTheView()
    {
        var firstWorld = new World();
        // Every CopyFrom increments the version (ADR-0321): the first world takes one copy of the defaults too, so both settings
        // have the same version and are clean when the view changes world.
        firstWorld.EnvironmentSettings.CopyFrom(new WorldEnvironmentSettings());
        var view = new RenderView(firstWorld, new PerspectiveCameraComponent(), new StubRenderSurface());
        Assert.Equal(EnvironmentResolver.LegacyAmbientColor, EnvironmentResolver.Resolve(view).AmbientColor);

        var secondWorld = new World();
        secondWorld.EnvironmentSettings.CopyFrom(LoadSettingsWithAmbient(WhiteAmbient));
        Assert.Equal(firstWorld.EnvironmentSettings.Version, secondWorld.EnvironmentSettings.Version);
        Assert.False(secondWorld.EnvironmentSettings.IsDirty);

        view.World = secondWorld;

        Assert.Equal(WhiteAmbient, EnvironmentResolver.Resolve(view).AmbientColor);
    }

    [Fact]
    public void Resolve_FollowsTheOverrideOfTheView()
    {
        var view = new RenderView(new World(), new PerspectiveCameraComponent(), new StubRenderSurface())
        {
            EnvironmentOverride = LoadSettingsWithAmbient(new Vector3(0.25f, 0.25f, 0.25f)),
        };
        Assert.Equal(new Vector3(0.25f, 0.25f, 0.25f), EnvironmentResolver.Resolve(view).AmbientColor);

        var otherOverride = LoadSettingsWithAmbient(WhiteAmbient);
        Assert.Equal(view.EnvironmentOverride.Version, otherOverride.Version);

        view.EnvironmentOverride = otherOverride;

        Assert.Equal(WhiteAmbient, EnvironmentResolver.Resolve(view).AmbientColor);
    }

    [Fact]
    public void Resolve_KeepsTheCachedValueWhileNothingChanges()
    {
        var world = new World();
        world.EnvironmentSettings.CopyFrom(LoadSettingsWithAmbient(WhiteAmbient));
        var view = new RenderView(world, new PerspectiveCameraComponent(), new StubRenderSurface());

        EnvironmentResolver.Resolve(view);
        int cacheVersion = view.EnvironmentCache.CacheVersion;
        EnvironmentResolver.Resolve(view);

        Assert.Equal(cacheVersion, view.EnvironmentCache.CacheVersion);
    }

    private sealed class StubRenderSurface : IRenderSurface
    {
        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => new(0, 0, 64, 64);

        public RenderTarget2D? RenderTarget => null;

        public void Apply(GraphicsDevice graphicsDevice)
        {
        }

        public void Restore(GraphicsDevice graphicsDevice)
        {
        }
    }
}
