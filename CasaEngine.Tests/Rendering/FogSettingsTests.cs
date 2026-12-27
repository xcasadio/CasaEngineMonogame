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

public class FogSettingsTests
{
    [Fact]
    public void Defaults_AreOffAndIsDefault()
    {
        var fog = new WorldEnvironmentSettings().Fog;

        Assert.Equal(FogMode.Off, fog.Mode);
        Assert.Equal(new Vector3(0.5f, 0.5f, 0.5f), fog.Color);
        Assert.Equal(10.0f, fog.Start);
        Assert.Equal(100.0f, fog.End);
        Assert.Equal(0.01f, fog.Density);
        Assert.False(fog.HeightFalloffEnabled);
        Assert.Equal(0.0f, fog.Height);
        Assert.Equal(0.1f, fog.HeightFalloff);
        Assert.Equal(1.0f, fog.MaxOpacity);
        Assert.True(fog.IsDefault);
    }

    [Fact]
    public void Values_NonFiniteAndNegativeAreNormalized()
    {
        var fog = new FogSettings
        {
            Start = float.NaN,
            End = float.PositiveInfinity,
            Density = -1.0f,
            HeightFalloff = float.NegativeInfinity,
            Height = float.NaN,
            MaxOpacity = float.NaN,
            Color = new Vector3(float.NaN, -2.0f, 3.0f),
        };

        Assert.Equal(FogSettings.DefaultStart, fog.Start);
        Assert.Equal(FogSettings.DefaultEnd, fog.End);
        Assert.Equal(0.0f, fog.Density);
        Assert.Equal(FogSettings.DefaultHeightFalloff, fog.HeightFalloff);
        Assert.Equal(FogSettings.DefaultHeight, fog.Height);
        Assert.Equal(FogSettings.DefaultMaxOpacity, fog.MaxOpacity);
        Assert.Equal(new Vector3(0.0f, 0.0f, 1.0f), fog.Color);

        fog.Start = -5.0f;
        fog.MaxOpacity = 2.0f;
        fog.Height = -12.5f;
        Assert.Equal(0.0f, fog.Start);
        Assert.Equal(1.0f, fog.MaxOpacity);
        Assert.Equal(-12.5f, fog.Height);
    }

    [Fact]
    public void Save_OmitsTheKeyWhenDefault_SoExistingWorldsKeepTheirFormat()
    {
        var saved = new JObject();

        WorldEnvironmentJsonWriter.Save(new WorldEnvironmentSettings(), saved);

        Assert.False(saved.ContainsKey("fog"));
    }

    [Fact]
    public void Save_OfAnExistingWorldIsIdenticalBeforeAndAfterALoadSaveRoundTrip()
    {
        var original = new JObject();
        var settings = new WorldEnvironmentSettings { AmbientIntensity = 2.0f };
        settings.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
        WorldEnvironmentJsonWriter.Save(settings, original);

        var loaded = new WorldEnvironmentSettings();
        loaded.Load(original);
        var again = new JObject();
        WorldEnvironmentJsonWriter.Save(loaded, again);

        Assert.True(JToken.DeepEquals(original, again));
        Assert.False(again.ContainsKey("fog"));
    }

    [Fact]
    public void Save_RemovesAStaleKeyWhenBackToDefault()
    {
        var saved = new JObject { ["fog"] = new JObject { ["mode"] = "Linear" } };

        WorldEnvironmentJsonWriter.Save(new WorldEnvironmentSettings(), saved);

        Assert.False(saved.ContainsKey("fog"));
    }

    [Fact]
    public void Save_WritesTheKeysAndLoadReadsThemBack()
    {
        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(CreateNonDefault(), saved);

        var node = Assert.IsType<JObject>(saved["fog"]);
        Assert.Equal("ExponentialSquared", (string?)node["mode"]);
        Assert.Equal(25.0f, (float?)node["start"]);
        Assert.Equal(400.0f, (float?)node["end"]);
        Assert.Equal(0.02f, (float?)node["density"]);
        Assert.True((bool?)node["height_falloff_enabled"]);
        Assert.Equal(-3.0f, (float?)node["height"]);
        Assert.Equal(0.3f, (float?)node["height_falloff"]);
        Assert.Equal(0.9f, (float?)node["max_opacity"]);

        var loaded = new WorldEnvironmentSettings();
        loaded.Load(saved);
        AssertNonDefault(loaded);
    }

    [Theory]
    [InlineData("mode")]
    [InlineData("color")]
    [InlineData("start")]
    [InlineData("end")]
    [InlineData("density")]
    [InlineData("height_falloff_enabled")]
    [InlineData("height")]
    [InlineData("height_falloff")]
    [InlineData("max_opacity")]
    public void Save_WritesTheKeyWhenOnlyOneFieldDiffers(string field)
    {
        var settings = new WorldEnvironmentSettings();
        switch (field)
        {
            case "mode": settings.Fog.Mode = FogMode.Linear; break;
            case "color": settings.Fog.Color = new Vector3(0.1f, 0.2f, 0.3f); break;
            case "start": settings.Fog.Start = 11.0f; break;
            case "end": settings.Fog.End = 101.0f; break;
            case "density": settings.Fog.Density = 0.5f; break;
            case "height_falloff_enabled": settings.Fog.HeightFalloffEnabled = true; break;
            case "height": settings.Fog.Height = 1.0f; break;
            case "height_falloff": settings.Fog.HeightFalloff = 0.5f; break;
            default: settings.Fog.MaxOpacity = 0.5f; break;
        }

        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(settings, saved);

        Assert.True(saved.ContainsKey("fog"));
        Assert.False(settings.Fog.IsDefault);
    }

    [Fact]
    public void Load_ReadsTheKeysCaseInsensitively()
    {
        var settings = new WorldEnvironmentSettings();

        settings.Load(new JObject
        {
            ["FOG"] = new JObject
            {
                ["Mode"] = "exponential",
                ["COLOR"] = new JObject { ["X"] = 0.25f, ["y"] = 0.5f, ["Z"] = 0.75f },
                ["Density"] = 0.2f,
                ["Height_Falloff_Enabled"] = true,
                ["MAX_OPACITY"] = 0.8f,
            },
        });

        Assert.Equal(FogMode.Exponential, settings.Fog.Mode);
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), settings.Fog.Color);
        Assert.Equal(0.2f, settings.Fog.Density);
        Assert.True(settings.Fog.HeightFalloffEnabled);
        Assert.Equal(0.8f, settings.Fog.MaxOpacity);
    }

    [Fact]
    public void Load_KeysAbsentFromTheBlockKeepTheirDefaults()
    {
        var settings = new WorldEnvironmentSettings();

        settings.Load(new JObject { ["fog"] = new JObject { ["mode"] = "Linear" } });

        Assert.Equal(FogMode.Linear, settings.Fog.Mode);
        Assert.Equal(FogSettings.DefaultStart, settings.Fog.Start);
        Assert.Equal(FogSettings.DefaultEnd, settings.Fog.End);
        Assert.Equal(FogSettings.DefaultColor, settings.Fog.Color);
    }

    [Fact]
    public void Load_InvalidValuesAreNormalized()
    {
        var settings = new WorldEnvironmentSettings();

        settings.Load(new JObject
        {
            ["fog"] = new JObject
            {
                ["mode"] = "Linear",
                ["start"] = -4.0f,
                ["density"] = -1.0f,
                ["max_opacity"] = 7.0f,
                ["color"] = new JObject { ["x"] = 2.0f, ["y"] = -1.0f },
            },
        });

        Assert.Equal(0.0f, settings.Fog.Start);
        Assert.Equal(0.0f, settings.Fog.Density);
        Assert.Equal(1.0f, settings.Fog.MaxOpacity);
        Assert.Equal(new Vector3(1.0f, 0.0f, FogSettings.DefaultColor.Z), settings.Fog.Color);
    }

    [Fact]
    public void Load_TreatsAnAbsentKeyAsOff_EvenOnSettingsThatHadFog()
    {
        var settings = CreateNonDefault();

        settings.Load(new JObject());

        Assert.True(settings.Fog.IsDefault);
    }

    [Fact]
    public void ResetToDefaults_TurnsTheFogOff()
    {
        var settings = CreateNonDefault();

        settings.ResetToDefaults();

        Assert.True(settings.Fog.IsDefault);
        Assert.Equal(FogMode.Off, settings.Fog.Mode);
    }

    [Fact]
    public void Clone_CopiesTheFog()
    {
        AssertNonDefault(CreateNonDefault().Clone());
    }

    [Fact]
    public void CopyFrom_CopiesTheFogBothWays()
    {
        var target = new WorldEnvironmentSettings();

        target.CopyFrom(CreateNonDefault());
        AssertNonDefault(target);

        target.CopyFrom(new WorldEnvironmentSettings());
        Assert.True(target.Fog.IsDefault);
    }

    [Fact]
    public void LoadResetAndCopyFrom_AlwaysAdvanceTheVersion()
    {
        var settings = new WorldEnvironmentSettings();
        int version = settings.Version;

        settings.Load(new JObject());
        Assert.True(settings.Version > version);

        version = settings.Version;
        settings.ResetToDefaults();
        Assert.True(settings.Version > version);

        version = settings.Version;
        settings.CopyFrom(new WorldEnvironmentSettings());
        Assert.True(settings.Version > version);
        Assert.False(settings.IsDirty);
    }

    [Fact]
    public void CopyFrom_KeepsTheDirtyStateOfTheSource()
    {
        var source = new WorldEnvironmentSettings();
        source.MarkDirty();
        var target = new WorldEnvironmentSettings();

        target.CopyFrom(source);

        Assert.True(target.IsDirty);
    }

    [Fact]
    public void EnvironmentResolver_ResolvesFogOffByDefault()
    {
        var resolved = EnvironmentResolver.Resolve(CreateView(new World()));

        Assert.Equal(FogMode.Off, resolved.FogMode);
        Assert.Equal(FogSettings.DefaultColor, resolved.FogColor);
        Assert.Equal(1.0f, resolved.FogMaxOpacity);
        Assert.Equal(FogSettings.DefaultColor, resolved.EffectiveFogColor);
    }

    [Fact]
    public void EnvironmentResolver_CarriesTheFogOfTheWorldToTheResolvedSettings()
    {
        var world = new World();
        ApplyNonDefault(world.EnvironmentSettings);

        var resolved = EnvironmentResolver.Resolve(CreateView(world));

        AssertResolvedNonDefault(resolved);
    }

    [Fact]
    public void EnvironmentResolver_UsesTheFogOfTheViewOverride()
    {
        var world = new World();
        var overridden = CreateView(world);
        overridden.EnvironmentOverride = CreateNonDefault();
        var plain = CreateView(world);

        AssertResolvedNonDefault(EnvironmentResolver.Resolve(overridden));
        Assert.Equal(FogMode.Off, EnvironmentResolver.Resolve(plain).FogMode);
    }

    [Fact]
    public void EnvironmentResolver_ReturnsTheNewValueAfterAChangeFollowedByMarkDirty()
    {
        var world = new World();
        var view = CreateView(world);
        Assert.Equal(FogMode.Off, EnvironmentResolver.Resolve(view).FogMode);

        ApplyNonDefault(world.EnvironmentSettings);
        world.EnvironmentSettings.MarkDirty();

        AssertResolvedNonDefault(EnvironmentResolver.Resolve(view));
    }

    [Fact]
    public void EnvironmentResolver_LoadingAWorldWithoutFogIntoTheSameObjectResolvesOff()
    {
        var world = new World();
        var withFog = new JObject();
        WorldEnvironmentJsonWriter.Save(CreateNonDefault(), withFog);
        var withoutFog = new JObject();
        WorldEnvironmentJsonWriter.Save(new WorldEnvironmentSettings(), withoutFog);
        var view = CreateView(world);

        world.EnvironmentSettings.Load(withFog);
        AssertResolvedNonDefault(EnvironmentResolver.Resolve(view));

        world.EnvironmentSettings.Load(withoutFog);
        Assert.Equal(FogMode.Off, EnvironmentResolver.Resolve(view).FogMode);
    }

    [Fact]
    public void EnvironmentResolver_ResetAndCopyFromAlsoInvalidateTheResolvedFog()
    {
        var world = new World();
        var view = CreateView(world);

        world.EnvironmentSettings.CopyFrom(CreateNonDefault());
        AssertResolvedNonDefault(EnvironmentResolver.Resolve(view));

        world.EnvironmentSettings.ResetToDefaults();
        Assert.Equal(FogMode.Off, EnvironmentResolver.Resolve(view).FogMode);

        world.EnvironmentSettings.CopyFrom(CreateNonDefault());
        AssertResolvedNonDefault(EnvironmentResolver.Resolve(view));

        world.EnvironmentSettings.CopyFrom(new WorldEnvironmentSettings());
        Assert.Equal(FogMode.Off, EnvironmentResolver.Resolve(view).FogMode);
    }

    [Fact]
    public void EffectiveFogColor_IsDecodedOnlyWhenTheColourIsLinear()
    {
        var resolved = EnvironmentResolver.Resolve(CreateView(new World())) with { FogColor = new Vector3(0.5f, 1.0f, 0.0f) };

        Assert.Equal(new Vector3(0.5f, 1.0f, 0.0f), resolved.EffectiveFogColor);

        var linear = resolved with { LinearColorActive = true };
        Assert.Equal(ColorSpace.Decode(new Vector3(0.5f, 1.0f, 0.0f)), linear.EffectiveFogColor);
    }

    [Fact]
    public void CreateLegacyAndDefaultResolvedSettings_AreFogNeutral()
    {
        var legacy = ResolvedEnvironmentSettings.CreateLegacy(Color.Black, Vector3.Zero);

        Assert.Equal(FogMode.Off, legacy.FogMode);
        Assert.Equal(1.0f, legacy.FogMaxOpacity);
        Assert.Equal(FogMode.Off, default(ResolvedEnvironmentSettings).FogMode);
    }

    private static RenderView CreateView(World world)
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
        settings.Fog.Mode = FogMode.ExponentialSquared;
        settings.Fog.Color = new Vector3(0.25f, 0.5f, 0.75f);
        settings.Fog.Start = 25.0f;
        settings.Fog.End = 400.0f;
        settings.Fog.Density = 0.02f;
        settings.Fog.HeightFalloffEnabled = true;
        settings.Fog.Height = -3.0f;
        settings.Fog.HeightFalloff = 0.3f;
        settings.Fog.MaxOpacity = 0.9f;
    }

    private static void AssertNonDefault(WorldEnvironmentSettings settings)
    {
        Assert.Equal(FogMode.ExponentialSquared, settings.Fog.Mode);
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), settings.Fog.Color);
        Assert.Equal(25.0f, settings.Fog.Start);
        Assert.Equal(400.0f, settings.Fog.End);
        Assert.Equal(0.02f, settings.Fog.Density);
        Assert.True(settings.Fog.HeightFalloffEnabled);
        Assert.Equal(-3.0f, settings.Fog.Height);
        Assert.Equal(0.3f, settings.Fog.HeightFalloff);
        Assert.Equal(0.9f, settings.Fog.MaxOpacity);
    }

    private static void AssertResolvedNonDefault(ResolvedEnvironmentSettings resolved)
    {
        Assert.Equal(FogMode.ExponentialSquared, resolved.FogMode);
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), resolved.FogColor);
        Assert.Equal(25.0f, resolved.FogStart);
        Assert.Equal(400.0f, resolved.FogEnd);
        Assert.Equal(0.02f, resolved.FogDensity);
        Assert.True(resolved.FogHeightFalloffEnabled);
        Assert.Equal(-3.0f, resolved.FogHeight);
        Assert.Equal(0.3f, resolved.FogHeightFalloff);
        Assert.Equal(0.9f, resolved.FogMaxOpacity);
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
