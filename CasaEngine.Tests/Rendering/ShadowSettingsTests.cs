using CasaEngine.EditorServices.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shadows;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

public class ShadowSettingsTests
{
    [Fact]
    public void Defaults_KeepTheHistoricalBehaviour()
    {
        var settings = new ShadowSettings();

        Assert.Equal(ShadowMode.OccludeDirectLight, settings.Mode);
        Assert.Equal(Vector3.Zero, settings.ShadowColor);
        Assert.Equal(0.0f, settings.FilterRadius);
        Assert.Equal(12, settings.FilterTaps);
        Assert.Equal(0.0f, settings.FadeDistance);
        Assert.Equal(0.0f, settings.DepthRange);
        Assert.Equal(ShadowProjection.Orthographic, settings.Projection);
    }

    [Fact]
    public void ShadowColor_IsKeptInTheUnitRangeAndNonFiniteComponentsBecomeZero()
    {
        var settings = new ShadowSettings
        {
            ShadowColor = new Vector3(-0.5f, 2.0f, float.NaN),
        };

        Assert.Equal(new Vector3(0.0f, 1.0f, 0.0f), settings.ShadowColor);

        settings.ShadowColor = new Vector3(float.PositiveInfinity, 0.25f, float.NegativeInfinity);

        Assert.Equal(new Vector3(0.0f, 0.25f, 0.0f), settings.ShadowColor);
    }

    [Fact]
    public void Save_OmitsModeAndShadowColorWhenDefault_SoExistingWorldsKeepTheirFormat()
    {
        var saved = new JObject();

        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);

        Assert.False(saved.ContainsKey("mode"));
        Assert.False(saved.ContainsKey("shadow_color"));
        Assert.True(saved.ContainsKey("max_distance"));

        // The perspective projection and its five parameters are optional too: a world that does not use them keeps its file.
        Assert.False(saved.ContainsKey("projection"));
        Assert.False(saved.ContainsKey("light_distance"));
        Assert.False(saved.ContainsKey("view_width"));
        Assert.False(saved.ContainsKey("view_height"));
        Assert.False(saved.ContainsKey("near_plane"));
        Assert.False(saved.ContainsKey("far_plane"));
    }

    [Fact]
    public void Save_RemovesStaleKeysWhenBackToDefault()
    {
        var saved = new JObject { ["mode"] = "MultiplyLitColor", ["shadow_color"] = new JObject { ["x"] = 1, ["y"] = 1, ["z"] = 1 } };

        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);

        Assert.False(saved.ContainsKey("mode"));
        Assert.False(saved.ContainsKey("shadow_color"));
    }

    [Fact]
    public void SaveThenLoad_RoundTripsModeAndShadowColor()
    {
        var original = new ShadowSettings
        {
            Enabled = true,
            Mode = ShadowMode.MultiplyLitColor,
            ShadowColor = new Vector3(0.25f, 0.26f, 0.27f),
        };
        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(original, saved);

        Assert.Equal("MultiplyLitColor", (string?)saved["mode"]);

        var loaded = new ShadowSettings();
        loaded.Load(saved);

        Assert.Equal(ShadowMode.MultiplyLitColor, loaded.Mode);
        Assert.Equal(new Vector3(0.25f, 0.26f, 0.27f), loaded.ShadowColor);
        Assert.True(loaded.Enabled);
    }

    [Fact]
    public void Load_TreatsAbsentFieldsAsDefaults_EvenOnSettingsThatWereCustomised()
    {
        var settings = new ShadowSettings { Mode = ShadowMode.MultiplyLitColor, ShadowColor = Vector3.One };

        settings.Load(new JObject { ["enabled"] = true });

        Assert.Equal(ShadowMode.OccludeDirectLight, settings.Mode);
        Assert.Equal(Vector3.Zero, settings.ShadowColor);
    }

    [Fact]
    public void Load_ReadsTheModeCaseInsensitively()
    {
        var settings = new ShadowSettings();

        settings.Load(new JObject { ["mode"] = "multiplylitcolor" });

        Assert.Equal(ShadowMode.MultiplyLitColor, settings.Mode);
    }

    [Fact]
    public void CopyFrom_CopiesModeAndShadowColorBothWays()
    {
        var customised = new ShadowSettings { Mode = ShadowMode.MultiplyLitColor, ShadowColor = new Vector3(0.1f, 0.2f, 0.3f) };
        var target = new ShadowSettings();

        target.CopyFrom(customised);
        Assert.Equal(ShadowMode.MultiplyLitColor, target.Mode);
        Assert.Equal(new Vector3(0.1f, 0.2f, 0.3f), target.ShadowColor);

        target.CopyFrom(new ShadowSettings());
        Assert.Equal(ShadowMode.OccludeDirectLight, target.Mode);
        Assert.Equal(Vector3.Zero, target.ShadowColor);
    }

    [Fact]
    public void ResetToDefaults_RestoresModeAndShadowColor()
    {
        var settings = new ShadowSettings { Mode = ShadowMode.MultiplyLitColor, ShadowColor = Vector3.One };

        settings.ResetToDefaults();

        Assert.Equal(ShadowMode.OccludeDirectLight, settings.Mode);
        Assert.Equal(Vector3.Zero, settings.ShadowColor);
    }

    [Fact]
    public void WorldEnvironmentSettings_CarriesTheShadowStyleThroughSaveLoadCloneAndCopy()
    {
        var world = new WorldEnvironmentSettings();
        world.Shadows.Mode = ShadowMode.MultiplyLitColor;
        world.Shadows.ShadowColor = new Vector3(0.25f, 0.26f, 0.27f);

        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(world, saved);
        var loaded = new WorldEnvironmentSettings();
        loaded.Load(saved);

        Assert.Equal(ShadowMode.MultiplyLitColor, loaded.Shadows.Mode);
        Assert.Equal(new Vector3(0.25f, 0.26f, 0.27f), loaded.Shadows.ShadowColor);
        Assert.Equal(ShadowMode.MultiplyLitColor, world.Clone().Shadows.Mode);

        var copy = new WorldEnvironmentSettings();
        copy.CopyFrom(world);
        Assert.Equal(new Vector3(0.25f, 0.26f, 0.27f), copy.Shadows.ShadowColor);
    }
    [Theory]
    [InlineData(-3.0f, 0.0f)]
    [InlineData(float.NaN, 0.0f)]
    [InlineData(float.PositiveInfinity, 0.0f)]
    [InlineData(0.0f, 0.0f)]
    [InlineData(2.5f, 2.5f)]
    public void FilterRadius_NegativeOrNonFiniteBecomesZero(float value, float expected)
    {
        var settings = new ShadowSettings { FilterRadius = value };

        Assert.Equal(expected, settings.FilterRadius);
    }

    [Fact]
    public void FilterRadius_IsOptionalInTheFileAndRoundTrips()
    {
        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);
        Assert.False(saved.ContainsKey("filter_radius"));

        var customised = new ShadowSettings { FilterRadius = 3.0f };
        WorldEnvironmentJsonWriter.Save(customised, saved);
        Assert.Equal(3.0f, (float?)saved["filter_radius"]);

        var loaded = new ShadowSettings();
        loaded.Load(saved);
        Assert.Equal(3.0f, loaded.FilterRadius);

        loaded.Load(new JObject { ["enabled"] = true });
        Assert.Equal(0.0f, loaded.FilterRadius);

        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);
        Assert.False(saved.ContainsKey("filter_radius"));
    }

    [Fact]
    public void FilterRadius_IsCopiedAndReset()
    {
        var target = new ShadowSettings();
        target.CopyFrom(new ShadowSettings { FilterRadius = 2.0f });
        Assert.Equal(2.0f, target.FilterRadius);

        target.ResetToDefaults();
        Assert.Equal(0.0f, target.FilterRadius);

        var world = new WorldEnvironmentSettings();
        world.Shadows.FilterRadius = 1.5f;
        Assert.Equal(1.5f, world.Clone().Shadows.FilterRadius);
    }

    [Theory]
    [InlineData(0, 12)]
    [InlineData(11, 12)]
    [InlineData(12, 12)]
    [InlineData(21, 12)]
    [InlineData(22, 32)]
    [InlineData(32, 32)]
    [InlineData(47, 32)]
    [InlineData(48, 64)]
    [InlineData(64, 64)]
    [InlineData(1000, 64)]
    [InlineData(-5, 12)]
    public void FilterTaps_BecomesTheNearestOf12_32_Or64(int value, int expected)
    {
        var settings = new ShadowSettings { FilterTaps = value };

        Assert.Equal(expected, settings.FilterTaps);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(64)]
    public void FilterTaps_IsOptionalInTheFileAndRoundTrips(int taps)
    {
        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);
        Assert.False(saved.ContainsKey("filter_taps"));

        WorldEnvironmentJsonWriter.Save(new ShadowSettings { FilterTaps = taps }, saved);
        Assert.Equal(taps, (int?)saved["filter_taps"]);

        var loaded = new ShadowSettings();
        loaded.Load(saved);
        Assert.Equal(taps, loaded.FilterTaps);

        // A file written before the setting existed has no key: the default of 12 applies, even over a previous value.
        loaded.Load(new JObject { ["enabled"] = true });
        Assert.Equal(12, loaded.FilterTaps);

        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);
        Assert.False(saved.ContainsKey("filter_taps"));
    }

    [Fact]
    public void FilterTaps_IsCopiedAndReset()
    {
        var target = new ShadowSettings();
        target.CopyFrom(new ShadowSettings { FilterTaps = 64 });
        Assert.Equal(64, target.FilterTaps);

        target.ResetToDefaults();
        Assert.Equal(12, target.FilterTaps);

        var world = new WorldEnvironmentSettings();
        world.Shadows.FilterTaps = 32;
        Assert.Equal(32, world.Clone().Shadows.FilterTaps);
    }

    [Theory]
    [InlineData(-3.0f, 0.0f)]
    [InlineData(float.NaN, 0.0f)]
    [InlineData(float.PositiveInfinity, 0.0f)]
    [InlineData(0.0f, 0.0f)]
    [InlineData(6.0f, 6.0f)]
    [InlineData(100.0f, 40.0f)]
    public void FadeDistance_NegativeOrNonFiniteBecomesZeroAndIsClampedToMaxDistance(float value, float expected)
    {
        var settings = new ShadowSettings { MaxDistance = 40.0f, FadeDistance = value };

        Assert.Equal(expected, settings.FadeDistance);
    }

    [Fact]
    public void FadeDistance_IsClampedWhateverTheOrderOfAssignment()
    {
        var settings = new ShadowSettings { FadeDistance = 30.0f };
        settings.MaxDistance = 20.0f;

        Assert.Equal(20.0f, settings.FadeDistance);
    }

    [Fact]
    public void FadeDistance_IsOptionalInTheFileAndRoundTrips()
    {
        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);
        Assert.False(saved.ContainsKey("fade_distance"));

        WorldEnvironmentJsonWriter.Save(new ShadowSettings { MaxDistance = 50.0f, FadeDistance = 8.0f }, saved);
        Assert.Equal(8.0f, (float?)saved["fade_distance"]);

        var loaded = new ShadowSettings();
        loaded.Load(saved);
        Assert.Equal(8.0f, loaded.FadeDistance);

        loaded.Load(new JObject { ["enabled"] = true });
        Assert.Equal(0.0f, loaded.FadeDistance);

        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);
        Assert.False(saved.ContainsKey("fade_distance"));
    }

    [Fact]
    public void FadeDistance_IsCopiedAndReset()
    {
        var customised = new ShadowSettings { MaxDistance = 60.0f, FadeDistance = 15.0f };
        var target = new ShadowSettings();

        target.CopyFrom(customised);
        Assert.Equal(15.0f, target.FadeDistance);

        target.ResetToDefaults();
        Assert.Equal(0.0f, target.FadeDistance);

        var world = new WorldEnvironmentSettings();
        world.Shadows.MaxDistance = 60.0f;
        world.Shadows.FadeDistance = 15.0f;
        Assert.Equal(15.0f, world.Clone().Shadows.FadeDistance);
    }
    [Theory]
    [InlineData(-3.0f, 0.0f)]
    [InlineData(float.NaN, 0.0f)]
    [InlineData(float.PositiveInfinity, 0.0f)]
    [InlineData(0.0f, 0.0f)]
    [InlineData(150.0f, 150.0f)]
    public void DepthRange_NegativeOrNonFiniteBecomesZero(float value, float expected)
    {
        var settings = new ShadowSettings { DepthRange = value };

        Assert.Equal(expected, settings.DepthRange);
    }

    [Fact]
    public void DepthRange_IsOptionalInTheFileAndRoundTrips()
    {
        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);
        Assert.False(saved.ContainsKey("depth_range"));

        WorldEnvironmentJsonWriter.Save(new ShadowSettings { DepthRange = 150.0f }, saved);
        Assert.Equal(150.0f, (float?)saved["depth_range"]);

        var loaded = new ShadowSettings();
        loaded.Load(saved);
        Assert.Equal(150.0f, loaded.DepthRange);

        loaded.Load(new JObject { ["enabled"] = true });
        Assert.Equal(0.0f, loaded.DepthRange);

        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);
        Assert.False(saved.ContainsKey("depth_range"));
    }

    [Fact]
    public void DepthRange_IsCopiedAndReset()
    {
        var target = new ShadowSettings();
        target.CopyFrom(new ShadowSettings { DepthRange = 150.0f });
        Assert.Equal(150.0f, target.DepthRange);

        target.ResetToDefaults();
        Assert.Equal(0.0f, target.DepthRange);

        var world = new WorldEnvironmentSettings();
        world.Shadows.DepthRange = 150.0f;
        Assert.Equal(150.0f, world.Clone().Shadows.DepthRange);
    }

    [Fact]
    public void PerspectiveProjection_DefaultsKeepTheOrthographicMap()
    {
        var settings = new ShadowSettings();

        Assert.Equal(ShadowProjection.Orthographic, settings.Projection);
        Assert.Equal(100.0f, settings.LightDistance);
        Assert.Equal(100.0f, settings.ViewWidth);
        Assert.Equal(100.0f, settings.ViewHeight);
        Assert.Equal(1.0f, settings.NearPlane);
        Assert.Equal(200.0f, settings.FarPlane);
        Assert.Null(settings.FocusPosition);
    }

    [Theory]
    [InlineData(0.0f, 1.0f)]
    [InlineData(-5.0f, 1.0f)]
    [InlineData(0.5f, 1.0f)]
    [InlineData(float.NaN, 100.0f)]
    [InlineData(float.PositiveInfinity, 100.0f)]
    [InlineData(float.NegativeInfinity, 100.0f)]
    [InlineData(250.0f, 250.0f)]
    [InlineData(1.0e9f, 100000.0f)]
    public void PerspectiveExtents_AreKeptInTheirBoundsAndNonFiniteBecomesTheDefault(float value, float expected)
    {
        var settings = new ShadowSettings { LightDistance = value, ViewWidth = value, ViewHeight = value };

        Assert.Equal(expected, settings.LightDistance);
        Assert.Equal(expected, settings.ViewWidth);
        Assert.Equal(expected, settings.ViewHeight);
    }

    [Theory]
    [InlineData(0.0f, 1.0f)]
    [InlineData(-5.0f, 1.0f)]
    [InlineData(0.5f, 1.0f)]
    [InlineData(float.NaN, 200.0f)]
    [InlineData(float.PositiveInfinity, 200.0f)]
    [InlineData(float.NegativeInfinity, 200.0f)]
    [InlineData(250.0f, 250.0f)]
    [InlineData(1.0e9f, 100000.0f)]
    public void FarPlane_IsKeptInItsBoundsAndNonFiniteBecomesTheDefault(float value, float expected)
    {
        var settings = new ShadowSettings { FarPlane = value };

        Assert.Equal(expected, settings.FarPlane);
    }

    [Theory]
    [InlineData(0.0f, 0.01f)]
    [InlineData(-5.0f, 0.01f)]
    [InlineData(0.001f, 0.01f)]
    [InlineData(float.NaN, 1.0f)]
    [InlineData(float.PositiveInfinity, 1.0f)]
    [InlineData(float.NegativeInfinity, 1.0f)]
    [InlineData(0.5f, 0.5f)]
    [InlineData(1.0e6f, 100000.0f)]
    public void NearPlane_IsKeptInItsBoundsAndNonFiniteBecomesTheDefault(float value, float expected)
    {
        var settings = new ShadowSettings { NearPlane = value };

        Assert.Equal(expected, settings.NearPlane);
    }

    [Fact]
    public void LoadThenCopyFrom_KeepBothPlanesWhenTheNearPlaneIsAboveTheDefaultFarPlane()
    {
        var loaded = new ShadowSettings();
        loaded.Load(new JObject { ["projection"] = "Perspective", ["near_plane"] = 500.0f });

        Assert.Equal(500.0f, loaded.NearPlane);
        Assert.Equal(200.0f, loaded.FarPlane);

        var copy = new ShadowSettings();
        copy.CopyFrom(loaded);

        Assert.Equal(500.0f, copy.NearPlane);
        Assert.Equal(200.0f, copy.FarPlane);

        // The order of the two planes is resolved when the matrix is built, not when the settings are posed.
        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(copy, saved);
        Assert.Equal(500.0f, (float?)saved["near_plane"]);
        Assert.False(saved.ContainsKey("far_plane"));
    }

    [Fact]
    public void PerspectiveProjection_IsAbsentFromTheFileByDefault_SoExistingWorldsKeepTheirFormat()
    {
        var saved = new JObject();

        WorldEnvironmentJsonWriter.Save(new ShadowSettings(), saved);

        foreach (string key in new[] { "projection", "light_distance", "view_width", "view_height", "near_plane", "far_plane" })
        {
            Assert.False(saved.ContainsKey(key), key);
        }

        // The six keys written before this setting existed are unchanged.
        Assert.Equal(
            new[] { "enabled", "resolution", "depth_bias", "normal_bias", "max_distance" },
            saved.Properties().Select(property => property.Name).ToArray());
    }

    [Fact]
    public void PerspectiveProjection_RoundTripsAndEachKeyIsWrittenOnlyWhenItDiffersFromItsDefault()
    {
        var original = new ShadowSettings
        {
            Enabled = true,
            Projection = ShadowProjection.Perspective,
            LightDistance = 129.25f,
            ViewWidth = 83.45f,
            ViewHeight = 129.25f,
            NearPlane = 2.0f,
            FarPlane = 218.75f,
        };
        var saved = new JObject();
        WorldEnvironmentJsonWriter.Save(original, saved);

        Assert.Equal("Perspective", (string?)saved["projection"]);
        Assert.Equal(129.25f, (float?)saved["light_distance"]);
        Assert.Equal(83.45f, (float?)saved["view_width"]);
        Assert.Equal(129.25f, (float?)saved["view_height"]);
        Assert.Equal(2.0f, (float?)saved["near_plane"]);
        Assert.Equal(218.75f, (float?)saved["far_plane"]);

        var loaded = new ShadowSettings();
        loaded.Load(saved);

        Assert.Equal(ShadowProjection.Perspective, loaded.Projection);
        Assert.Equal(129.25f, loaded.LightDistance);
        Assert.Equal(83.45f, loaded.ViewWidth);
        Assert.Equal(129.25f, loaded.ViewHeight);
        Assert.Equal(2.0f, loaded.NearPlane);
        Assert.Equal(218.75f, loaded.FarPlane);

        // Only the keys that differ from their default are written, and a stale key is removed.
        var partial = new JObject { ["light_distance"] = 7.0f, ["far_plane"] = 9.0f };
        WorldEnvironmentJsonWriter.Save(new ShadowSettings { Projection = ShadowProjection.Perspective, ViewWidth = 60.0f }, partial);

        Assert.Equal("Perspective", (string?)partial["projection"]);
        Assert.Equal(60.0f, (float?)partial["view_width"]);
        Assert.False(partial.ContainsKey("light_distance"));
        Assert.False(partial.ContainsKey("far_plane"));
        Assert.False(partial.ContainsKey("view_height"));
        Assert.False(partial.ContainsKey("near_plane"));

        // The parameters are kept when the projection is orthographic (they have no effect there); only `projection` is omitted.
        var orthographic = new JObject();
        WorldEnvironmentJsonWriter.Save(new ShadowSettings { LightDistance = 50.0f }, orthographic);
        Assert.False(orthographic.ContainsKey("projection"));
        Assert.Equal(50.0f, (float?)orthographic["light_distance"]);
    }

    [Fact]
    public void PerspectiveProjection_AFileWithoutTheKeysGivesTheDefaults()
    {
        var loaded = new ShadowSettings
        {
            Projection = ShadowProjection.Perspective,
            LightDistance = 10.0f,
            ViewWidth = 10.0f,
            ViewHeight = 10.0f,
            NearPlane = 10.0f,
            FarPlane = 10.0f,
        };

        loaded.Load(new JObject { ["enabled"] = true });

        Assert.Equal(ShadowProjection.Orthographic, loaded.Projection);
        Assert.Equal(100.0f, loaded.LightDistance);
        Assert.Equal(100.0f, loaded.ViewWidth);
        Assert.Equal(100.0f, loaded.ViewHeight);
        Assert.Equal(1.0f, loaded.NearPlane);
        Assert.Equal(200.0f, loaded.FarPlane);
    }

    [Fact]
    public void PerspectiveProjection_LoadNormalizesTheValuesOfTheFile()
    {
        var loaded = new ShadowSettings();

        loaded.Load(new JObject { ["light_distance"] = -4.0f, ["view_width"] = 0.0f, ["view_height"] = 1.0e9f, ["near_plane"] = 0.0f, ["far_plane"] = 0.0f });

        Assert.Equal(1.0f, loaded.LightDistance);
        Assert.Equal(1.0f, loaded.ViewWidth);
        Assert.Equal(100000.0f, loaded.ViewHeight);
        Assert.Equal(0.01f, loaded.NearPlane);
        Assert.Equal(1.0f, loaded.FarPlane);
    }

    [Fact]
    public void PerspectiveProjection_IsCopiedAndResetFocusPositionIncluded()
    {
        var source = new ShadowSettings
        {
            Projection = ShadowProjection.Perspective,
            LightDistance = 129.25f,
            ViewWidth = 83.45f,
            ViewHeight = 129.25f,
            NearPlane = 2.0f,
            FarPlane = 218.75f,
            FocusPosition = new Vector3(1.0f, 2.0f, 3.0f),
        };

        var target = new ShadowSettings();
        target.CopyFrom(source);

        Assert.Equal(ShadowProjection.Perspective, target.Projection);
        Assert.Equal(129.25f, target.LightDistance);
        Assert.Equal(83.45f, target.ViewWidth);
        Assert.Equal(129.25f, target.ViewHeight);
        Assert.Equal(2.0f, target.NearPlane);
        Assert.Equal(218.75f, target.FarPlane);
        Assert.Equal(new Vector3(1.0f, 2.0f, 3.0f), target.FocusPosition);

        // Copying a settings object without a focus point clears the focus point of the target.
        target.CopyFrom(new ShadowSettings());
        Assert.Null(target.FocusPosition);

        target.CopyFrom(source);
        target.ResetToDefaults();

        Assert.Equal(ShadowProjection.Orthographic, target.Projection);
        Assert.Equal(100.0f, target.LightDistance);
        Assert.Equal(100.0f, target.ViewWidth);
        Assert.Equal(100.0f, target.ViewHeight);
        Assert.Equal(1.0f, target.NearPlane);
        Assert.Equal(200.0f, target.FarPlane);
        Assert.Null(target.FocusPosition);

        var world = new WorldEnvironmentSettings();
        world.Shadows.CopyFrom(source);
        ShadowSettings cloned = world.Clone().Shadows;
        Assert.Equal(ShadowProjection.Perspective, cloned.Projection);
        Assert.Equal(218.75f, cloned.FarPlane);
        Assert.Equal(new Vector3(1.0f, 2.0f, 3.0f), cloned.FocusPosition);
    }

    [Fact]
    public void FocusPosition_IsNeverWritten()
    {
        var withoutFocus = new JObject();
        WorldEnvironmentJsonWriter.Save(new ShadowSettings { Enabled = true }, withoutFocus);

        var withFocus = new JObject();
        WorldEnvironmentJsonWriter.Save(new ShadowSettings { Enabled = true, FocusPosition = new Vector3(4.0f, 5.0f, 6.0f) }, withFocus);

        Assert.True(JToken.DeepEquals(withoutFocus, withFocus));
        Assert.DoesNotContain("focus", withFocus.ToString(), StringComparison.OrdinalIgnoreCase);

        // A file cannot set it either.
        var loaded = new ShadowSettings();
        loaded.Load(new JObject { ["focus_position"] = new JObject { ["x"] = 1, ["y"] = 2, ["z"] = 3 } });
        Assert.Null(loaded.FocusPosition);
    }
}
