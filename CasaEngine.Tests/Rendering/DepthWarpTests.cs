using CasaEngine.EditorServices.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

public class DepthWarpTests
{
    private static DepthWarpView CreateView(float pivot = 0.0f, float strength = 0.01f)
    {
        return new DepthWarpView(new Vector3(0.0f, 5.0f, 0.0f), Vector3.Forward, pivot, strength);
    }

    // Settings

    [Fact]
    public void Defaults_AreDisabledAndIsDefault()
    {
        var warp = new WorldEnvironmentSettings().DepthWarp;

        Assert.False(warp.Enabled);
        Assert.Equal(0.0f, warp.PivotHeight);
        Assert.Equal(0.01f, warp.Strength);
        Assert.True(warp.IsDefault);
    }

    [Fact]
    public void Values_NonFiniteAndNegativeAreNormalized()
    {
        var warp = new DepthWarpSettings { PivotHeight = float.NaN, Strength = float.PositiveInfinity };

        Assert.Equal(DepthWarpSettings.DefaultPivotHeight, warp.PivotHeight);
        Assert.Equal(DepthWarpSettings.DefaultStrength, warp.Strength);

        warp.Strength = -1.0f;
        warp.PivotHeight = -12.5f;
        Assert.Equal(0.0f, warp.Strength);
        Assert.Equal(-12.5f, warp.PivotHeight);
    }

    [Fact]
    public void Save_OmitsTheKeyWhenDefault_SoExistingWorldsKeepTheirFormat()
    {
        var saved = new JObject();

        WorldEnvironmentJsonWriter.Save(new WorldEnvironmentSettings(), saved);

        Assert.False(saved.ContainsKey("depth_warp"));
    }

    [Fact]
    public void Save_OfAnExistingWorldIsIdenticalAfterALoadSaveRoundTrip()
    {
        var original = new JObject();
        var settings = new WorldEnvironmentSettings { AmbientIntensity = 2.0f };
        settings.Fog.Mode = FogMode.Linear;
        WorldEnvironmentJsonWriter.Save(settings, original);

        var loaded = new WorldEnvironmentSettings();
        loaded.Load(original);
        var again = new JObject();
        WorldEnvironmentJsonWriter.Save(loaded, again);

        Assert.True(JToken.DeepEquals(original, again));
        Assert.False(again.ContainsKey("depth_warp"));
    }

    [Fact]
    public void Save_RemovesAStaleKeyWhenBackToDefault()
    {
        var saved = new JObject { ["depth_warp"] = new JObject { ["enabled"] = true } };

        WorldEnvironmentJsonWriter.Save(new WorldEnvironmentSettings(), saved);

        Assert.False(saved.ContainsKey("depth_warp"));
    }

    [Fact]
    public void Save_WritesTheKeysAndLoadReadsThemBack()
    {
        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(CreateNonDefault(), saved);

        var node = Assert.IsType<JObject>(saved["depth_warp"]);
        Assert.True((bool?)node["enabled"]);
        Assert.Equal(-4.0f, (float?)node["pivot_height"]);
        Assert.Equal(0.004f, (float?)node["strength"]);

        var loaded = new WorldEnvironmentSettings();
        loaded.Load(saved);
        AssertNonDefault(loaded);
    }

    [Theory]
    [InlineData("enabled")]
    [InlineData("pivot_height")]
    [InlineData("strength")]
    public void Save_WritesTheKeyWhenOnlyOneFieldDiffers(string field)
    {
        var settings = new WorldEnvironmentSettings();
        switch (field)
        {
            case "enabled": settings.DepthWarp.Enabled = true; break;
            case "pivot_height": settings.DepthWarp.PivotHeight = 1.0f; break;
            default: settings.DepthWarp.Strength = 0.5f; break;
        }

        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(settings, saved);

        Assert.True(saved.ContainsKey("depth_warp"));
        Assert.False(settings.DepthWarp.IsDefault);
    }

    [Fact]
    public void Load_ReadsTheKeysCaseInsensitively_AndKeepsTheDefaultOfAbsentKeys()
    {
        var settings = new WorldEnvironmentSettings();

        settings.Load(new JObject
        {
            ["DEPTH_WARP"] = new JObject { ["Enabled"] = true, ["Pivot_Height"] = 2.0f },
        });

        Assert.True(settings.DepthWarp.Enabled);
        Assert.Equal(2.0f, settings.DepthWarp.PivotHeight);
        Assert.Equal(DepthWarpSettings.DefaultStrength, settings.DepthWarp.Strength);
    }

    [Fact]
    public void Load_InvalidValuesAreNormalized()
    {
        var settings = new WorldEnvironmentSettings();

        settings.Load(new JObject { ["depth_warp"] = new JObject { ["enabled"] = true, ["strength"] = -3.0f } });

        Assert.Equal(0.0f, settings.DepthWarp.Strength);
    }

    [Fact]
    public void Load_TreatsAnAbsentKeyAsDisabled_EvenOnSettingsThatHadTheWarp()
    {
        var settings = CreateNonDefault();

        settings.Load(new JObject());

        Assert.True(settings.DepthWarp.IsDefault);
    }

    [Fact]
    public void ResetToDefaults_DisablesTheWarp()
    {
        var settings = CreateNonDefault();

        settings.ResetToDefaults();

        Assert.True(settings.DepthWarp.IsDefault);
    }

    [Fact]
    public void Clone_CopiesTheWarp()
    {
        AssertNonDefault(CreateNonDefault().Clone());
    }

    [Fact]
    public void CopyFrom_CopiesTheWarpBothWays()
    {
        var target = new WorldEnvironmentSettings();

        target.CopyFrom(CreateNonDefault());
        AssertNonDefault(target);

        target.CopyFrom(new WorldEnvironmentSettings());
        Assert.True(target.DepthWarp.IsDefault);
    }

    // Resolution

    [Fact]
    public void EnvironmentResolver_ResolvesTheWarpDisabledByDefault()
    {
        var resolved = EnvironmentResolver.Resolve(CreateRenderView(new World()));

        Assert.False(resolved.DepthWarpEnabled);
        Assert.Equal(0.0f, resolved.DepthWarpPivotHeight);
    }

    [Fact]
    public void EnvironmentResolver_CarriesTheWarpOfTheWorldToTheResolvedSettings()
    {
        var world = new World();
        ApplyNonDefault(world.EnvironmentSettings);

        AssertResolvedNonDefault(EnvironmentResolver.Resolve(CreateRenderView(world)));
    }

    [Fact]
    public void EnvironmentResolver_UsesTheWarpOfTheViewOverride()
    {
        var world = new World();
        var overridden = CreateRenderView(world);
        overridden.EnvironmentOverride = CreateNonDefault();
        var plain = CreateRenderView(world);

        AssertResolvedNonDefault(EnvironmentResolver.Resolve(overridden));
        Assert.False(EnvironmentResolver.Resolve(plain).DepthWarpEnabled);
    }

    [Fact]
    public void EnvironmentResolver_ReturnsTheNewValueAfterAChangeFollowedByMarkDirty()
    {
        var world = new World();
        var view = CreateRenderView(world);
        Assert.False(EnvironmentResolver.Resolve(view).DepthWarpEnabled);

        ApplyNonDefault(world.EnvironmentSettings);
        world.EnvironmentSettings.MarkDirty();

        AssertResolvedNonDefault(EnvironmentResolver.Resolve(view));
    }

    [Fact]
    public void EnvironmentResolver_LoadingAWorldWithoutTheWarpIntoTheSameObjectResolvesDisabled()
    {
        var world = new World();
        var withWarp = new JObject();
        WorldEnvironmentJsonWriter.Save(CreateNonDefault(), withWarp);
        var withoutWarp = new JObject();
        WorldEnvironmentJsonWriter.Save(new WorldEnvironmentSettings(), withoutWarp);
        var view = CreateRenderView(world);

        world.EnvironmentSettings.Load(withWarp);
        AssertResolvedNonDefault(EnvironmentResolver.Resolve(view));

        world.EnvironmentSettings.Load(withoutWarp);
        Assert.False(EnvironmentResolver.Resolve(view).DepthWarpEnabled);
    }

    [Fact]
    public void EnvironmentResolver_ResetAndCopyFromAlsoInvalidateTheResolvedWarp()
    {
        var world = new World();
        var view = CreateRenderView(world);

        world.EnvironmentSettings.CopyFrom(CreateNonDefault());
        AssertResolvedNonDefault(EnvironmentResolver.Resolve(view));

        world.EnvironmentSettings.ResetToDefaults();
        Assert.False(EnvironmentResolver.Resolve(view).DepthWarpEnabled);

        world.EnvironmentSettings.CopyFrom(CreateNonDefault());
        AssertResolvedNonDefault(EnvironmentResolver.Resolve(view));

        world.EnvironmentSettings.CopyFrom(new WorldEnvironmentSettings());
        Assert.False(EnvironmentResolver.Resolve(view).DepthWarpEnabled);
    }

    [Fact]
    public void CreateLegacyAndDefaultResolvedSettings_AreWarpNeutral()
    {
        var legacy = ResolvedEnvironmentSettings.CreateLegacy(Color.Black, Vector3.Zero);

        Assert.False(legacy.DepthWarpEnabled);
        Assert.False(default(ResolvedEnvironmentSettings).DepthWarpEnabled);

        var position = new Vector3(3.0f, 7.0f, -400.0f);
        Assert.Equal(position, DepthWarp.Apply(position, DepthWarpView.Create(in legacy, Vector3.Zero, Vector3.Forward)));
    }

    [Fact]
    public void DepthWarpView_Create_UsesTheStrengthOnlyWhenEnabled()
    {
        var enabled = new ResolvedEnvironmentSettings { DepthWarpEnabled = true, DepthWarpPivotHeight = 2.0f, DepthWarpStrength = 0.25f };
        var disabled = enabled with { DepthWarpEnabled = false };
        var eye = new Vector3(1.0f, 2.0f, 3.0f);

        var on = DepthWarpView.Create(in enabled, eye, Vector3.Forward);
        var off = DepthWarpView.Create(in disabled, eye, Vector3.Forward);

        Assert.Equal(0.25f, on.Strength);
        Assert.Equal(2.0f, on.PivotHeight);
        Assert.Equal(eye, on.Eye);
        Assert.Equal(0.0f, off.Strength);
    }

    // Helper

    [Fact]
    public void Apply_WithStrengthZero_IsTheIdentity()
    {
        var view = CreateView(strength: 0.0f);
        var position = new Vector3(4.0f, 30.0f, -250.0f);

        Assert.Equal(position, DepthWarp.Apply(position, in view));
    }

    [Fact]
    public void Apply_NeutralViewIsTheIdentity()
    {
        var view = DepthWarpView.Neutral;
        var position = new Vector3(4.0f, 30.0f, -250.0f);

        Assert.Equal(position, DepthWarp.Apply(position, in view));
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(-1.0f)]
    [InlineData(-500.0f)]
    public void Apply_WithADepthAtMostZero_IsTheIdentity(float z)
    {
        // The camera looks along -Z: z = 0 is the depth of the eye, z > 0 is behind it.
        var view = CreateView();
        var position = new Vector3(4.0f, 30.0f, -z);

        Assert.Equal(position, DepthWarp.Apply(position, in view));
    }

    [Fact]
    public void Apply_LeavesThePivotAltitudeFixedAtAnyDepth()
    {
        var view = CreateView(pivot: 7.5f);

        foreach (float depth in new[] { 1.0f, 40.0f, 99.0f, 100.0f, 5000.0f })
        {
            var position = new Vector3(2.0f, 7.5f, -depth);
            Assert.Equal(7.5f, DepthWarp.Apply(position, in view).Y);
        }
    }

    [Fact]
    public void Apply_ScalesTheHeightAbovePivotByOneMinusStrengthTimesDepth()
    {
        var view = CreateView(pivot: 2.0f, strength: 0.01f);
        var position = new Vector3(1.0f, 12.0f, -50.0f);

        var warped = DepthWarp.Apply(position, in view);

        // d = 50, factor = 0.5, y' = 2 + (12 - 2) * 0.5
        Assert.Equal(7.0f, warped.Y, 4);
        Assert.Equal(position.X, warped.X);
        Assert.Equal(position.Z, warped.Z);
    }

    [Fact]
    public void Apply_PullsAPositionBelowThePivotUp()
    {
        var view = CreateView(pivot: 2.0f, strength: 0.01f);

        var warped = DepthWarp.Apply(new Vector3(0.0f, -8.0f, -50.0f), in view);

        // y' = 2 + (-8 - 2) * 0.5
        Assert.Equal(-3.0f, warped.Y, 4);
    }

    [Fact]
    public void Apply_ClampsTheFactorToZeroBeyondOneOverStrength()
    {
        var view = CreateView(pivot: 3.0f, strength: 0.01f);

        foreach (float depth in new[] { 100.0f, 101.0f, 10000.0f })
        {
            var warped = DepthWarp.Apply(new Vector3(0.0f, 50.0f, -depth), in view);
            Assert.Equal(3.0f, warped.Y, 4);
        }
    }

    [Fact]
    public void Apply_MeasuresTheDepthFromTheEyeAlongTheForwardAxisOnly()
    {
        // Eye at (10, 0, 0) looking along +X: depth is the distance along X, whatever the lateral offset.
        var view = new DepthWarpView(new Vector3(10.0f, 0.0f, 0.0f), Vector3.Right, 0.0f, 0.01f);

        var near = DepthWarp.Apply(new Vector3(60.0f, 10.0f, 999.0f), in view);
        var behind = DepthWarp.Apply(new Vector3(0.0f, 10.0f, 5.0f), in view);

        Assert.Equal(5.0f, near.Y, 4);
        Assert.Equal(10.0f, behind.Y);
    }

    [Fact]
    public void DeltaY_IsTheDifferenceBetweenTheWarpedAndTheOriginalAltitude()
    {
        var view = CreateView(pivot: 1.0f, strength: 0.02f);
        var position = new Vector3(3.0f, 21.0f, -25.0f);

        float delta = DepthWarp.DeltaY(position, in view);

        Assert.Equal(DepthWarp.Apply(position, in view).Y - position.Y, delta, 4);
        Assert.Equal(-10.0f, delta, 4);
    }

    [Fact]
    public void HeightScale_IsOneAtDepthZeroAndZeroFromOneOverStrength()
    {
        Assert.Equal(1.0f, DepthWarp.HeightScale(0.0f, 0.05f));
        Assert.Equal(0.0f, DepthWarp.HeightScale(20.0f, 0.05f), 5);
        Assert.Equal(0.0f, DepthWarp.HeightScale(1000.0f, 0.05f));
        Assert.Equal(1.0f, DepthWarp.HeightScale(-10.0f, 0.05f));
    }

    // Fixtures

    private static RenderView CreateRenderView(World world)
    {
        return new RenderView(world, new PerspectiveCameraComponent(), new StubRenderSurface());
    }

    private static WorldEnvironmentSettings CreateNonDefault()
    {
        var settings = new WorldEnvironmentSettings();
        ApplyNonDefault(settings);
        return settings;
    }

    private static void ApplyNonDefault(WorldEnvironmentSettings settings)
    {
        settings.DepthWarp.Enabled = true;
        settings.DepthWarp.PivotHeight = -4.0f;
        settings.DepthWarp.Strength = 0.004f;
    }

    private static void AssertNonDefault(WorldEnvironmentSettings settings)
    {
        Assert.True(settings.DepthWarp.Enabled);
        Assert.Equal(-4.0f, settings.DepthWarp.PivotHeight);
        Assert.Equal(0.004f, settings.DepthWarp.Strength);
    }

    private static void AssertResolvedNonDefault(ResolvedEnvironmentSettings resolved)
    {
        Assert.True(resolved.DepthWarpEnabled);
        Assert.Equal(-4.0f, resolved.DepthWarpPivotHeight);
        Assert.Equal(0.004f, resolved.DepthWarpStrength);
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
