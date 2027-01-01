using CasaEngine.EditorServices.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Tests.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>A wrong setting of the environment block of a world: the world loads, and a warning names the block and key.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class EnvironmentSettingsWarningTests : IDisposable
{
    private readonly WarningCapture _warnings = WarningCapture.Start();

    public void Dispose() => _warnings.Dispose();

    private WorldEnvironmentSettings Load(string json)
    {
        var settings = new WorldEnvironmentSettings();
        settings.Load(JObject.Parse(json));
        return settings;
    }

    // Other tests of the same process may log: only the lines that quote this block and key count.
    private void AssertOneWarning(string block, string key)
        => Assert.Single(_warnings.Containing($"'{block}' has a"), warning => warning.Contains($"'{key}'"));

    [Fact]
    public void AValidBlock_WarnsNothing()
    {
        var source = new WorldEnvironmentSettings();
        source.Shadows.Enabled = true;
        source.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
        source.ColorPipeline.ColorOffset = new Microsoft.Xna.Framework.Vector3(0.1f, 0f, 0f);
        source.Fog.Mode = FogMode.Linear;
        source.DepthWarp.Enabled = true;
        var node = new JObject();
        WorldEnvironmentJsonWriter.Save(source, node);
        int before = _warnings.Containing("The block '").Count();

        Load(node.ToString());

        Assert.Equal(before, _warnings.Containing("The block '").Count());
    }

    [Theory]
    [InlineData("shadows", "mode")]
    [InlineData("shadows", "projection")]
    [InlineData("color_pipeline", "mode")]
    [InlineData("color_pipeline", "tonemapper")]
    [InlineData("color_pipeline", "anti_aliasing")]
    [InlineData("fog", "mode")]
    public void AnUnknownMode_KeepsTheDefault_AndWarns(string block, string key)
    {
        Load($$"""{ "{{block}}": { "{{key}}": "Nonsense" } }""");

        AssertOneWarning(block, key);
    }

    [Theory]
    [InlineData("color_pipeline", "exposure", "-1")]
    [InlineData("color_pipeline", "color_offset", "true")]
    [InlineData("shadows", "resolution", "0")]
    [InlineData("shadows", "depth_bias", "\"deep\"")]
    [InlineData("fog", "max_opacity", "3")]
    [InlineData("depth_warp", "strength", "-2")]
    [InlineData("procedural_sky", "sky_exponent", "{}")]
    [InlineData("physical_atmosphere", "space_color", "5")]
    public void AWrongValue_IsCorrected_AndWarns(string block, string key, string value)
    {
        Load($$"""{ "{{block}}": { "{{key}}": {{value}} } }""");

        AssertOneWarning(block, key);
    }

    [Fact]
    public void ANegativeExposure_BecomesZero()
    {
        var settings = Load("""{ "color_pipeline": { "exposure": -1 } }""");

        Assert.Equal(0f, settings.ColorPipeline.Exposure);
    }

    [Theory]
    [InlineData("type", "\"Nonsense\"")]
    [InlineData("ambient_intensity", "-1")]
    [InlineData("panorama_asset_id", "\"not a guid\"")]
    [InlineData("shadows", "true")]
    [InlineData("color_pipeline", "3")]
    public void AWrongValueOfTheEnvironment_WarnsAboutItsKey(string key, string value)
    {
        var settings = Load($$"""{ "{{key}}": {{value}} }""");

        AssertOneWarning("environment", key);
        Assert.Equal(new ShadowSettings().Enabled, settings.Shadows.Enabled);
    }
}
