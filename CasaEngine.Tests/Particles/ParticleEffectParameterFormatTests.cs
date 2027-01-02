using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

public sealed class ParticleEffectParameterFormatTests
{
    private const string Document = """
        {
          "version": 12,
          "parameters": [
            { "name": "density", "type": "number", "default": 1, "min": 0, "max": 4 },
            { "name": "wind", "type": "vector", "default": { "x": 1, "y": 2, "z": 3 } },
            { "name": "tint", "type": "color", "default": { "r": 10, "g": 20, "b": 30, "a": 40 } }
          ],
          "emitters": [ { "name": "Smoke", "modules": [
            { "type": "rate", "rate": 20, "bindings": { "rate": { "parameter": "density", "mode": "multiply" } } },
            { "type": "particle", "bindings": { "start_color": { "parameter": "tint", "mode": "multiply" } } },
            { "type": "gravity", "bindings": { "acceleration": { "parameter": "wind", "mode": "replace" } } }
          ] } ]
        }
        """;

    private static ParticleEffectAsset Load(JObject document)
    {
        var asset = new ParticleEffectAsset();
        ParticleEffectAssetJsonSerializer.Load(asset, document);
        return asset;
    }

    private static JObject Save(ParticleEffectAsset asset)
    {
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static string Refusal(Action<JObject> change)
    {
        JObject document = JObject.Parse(Document);
        change(document);
        return Assert.Throws<JsonSerializationException>(() => Load(document)).Message;
    }

    private static JObject Module(JObject document, int index) => (JObject)document["emitters"]![0]!["modules"]![index]!;

    [Fact]
    public void Parameters_And_Bindings_Are_Read_And_Written_Back()
    {
        ParticleEffectAsset asset = Load(JObject.Parse(Document));

        Assert.Empty(asset.Validate());
        ParticleParameter density = asset.FindParameter("density");
        Assert.Equal((ParticleParameterType.Number, 1f, 0f, 4f), (density.Type, density.DefaultNumber, density.Minimum!.Value, density.Maximum!.Value));
        Assert.Equal(new Vector3(1, 2, 3), asset.FindParameter("wind").DefaultVector);
        Assert.Equal(new Color(10, 20, 30, 40), asset.FindParameter("tint").DefaultColor);
        Assert.Equal(new ParticleParameterBinding("density", ParticleBindingMode.Multiply), asset.Emitters[0].Modules[0].Bindings["rate"]);

        JObject saved = Save(asset);
        Assert.Equal(12, (int)saved["version"]!);
        JObject again = Save(Load((JObject)saved.DeepClone()));
        again["id"] = saved["id"];
        again["name"] = saved["name"];
        Assert.Equal(saved.ToString(), again.ToString());
        Assert.Equal("multiply", (string?)Module(saved, 0)["bindings"]!["rate"]!["mode"]);
    }

    [Fact]
    public void An_Effect_Without_Parameter_Is_Written_As_Before()
    {
        ParticleEffectAsset asset = Load(JObject.Parse("""{ "version": 11, "emitters": [ { "modules": [ { "type": "rate" } ] } ] }"""));

        JObject saved = Save(asset);

        Assert.Equal(11, (int)saved["version"]!);
        Assert.Null(saved["parameters"]);
        Assert.DoesNotContain("bindings", saved.ToString());
    }

    [Fact]
    public void A_Name_Declared_Twice_Is_Refused_At_The_Second()
        => Assert.StartsWith("parameters[1].name:", Refusal(d => d["parameters"]![1]!["name"] = "density"));

    [Theory]
    [InlineData("name", "\"a b\"", "parameters[0].name:")]
    [InlineData("type", "\"bool\"", "parameters[0].type:")]
    [InlineData("default", "\"x\"", "parameters[0].default")]
    [InlineData("min", "5", "parameters[0].min:")]
    [InlineData("unit", "1", "parameters[0].unit:")]
    public void A_Wrong_Declaration_Is_Refused_With_Its_Path(string key, string value, string path)
        => Assert.StartsWith(path, Refusal(d => d["parameters"]![0]![key] = JToken.Parse(value)));

    [Fact]
    public void Limits_On_A_Vector_Are_Refused()
        => Assert.StartsWith("parameters[1].min:", Refusal(d => d["parameters"]![1]!["min"] = 0));

    [Theory]
    [InlineData(0, "rate", "nobody", "multiply", "emitters[0].modules[0].bindings.rate.parameter:")]
    [InlineData(0, "rate", "tint", "multiply", "emitters[0].modules[0].bindings.rate:")]
    [InlineData(0, "speed", "density", "multiply", "emitters[0].modules[0].bindings.speed:")]
    [InlineData(1, "lifetime", "density", "replace", "emitters[0].modules[1].bindings.lifetime:")]
    [InlineData(1, "uniform_size", "density", "multiply", "emitters[0].modules[1].bindings.uniform_size:")]
    [InlineData(1, "start_color", "tint", "replace", "emitters[0].modules[1].bindings.start_color:")]
    public void A_Wrong_Binding_Is_Refused_With_Its_Path(int module, string setting, string parameter, string mode, string path)
        => Assert.StartsWith(path, Refusal(d => Module(d, module)["bindings"] =
            new JObject { [setting] = new JObject { ["parameter"] = parameter, ["mode"] = mode } }));

    [Fact]
    public void A_Curve_Cannot_Be_Replaced_And_The_Camera_Offset_Cannot_Be_Bound()
    {
        Assert.False(Setting(EmitterModuleType.SizeOverLife, "curve").Accepts(ParticleParameterType.Number, ParticleBindingMode.Replace));
        Assert.True(Setting(EmitterModuleType.SizeOverLife, "curve").Accepts(ParticleParameterType.Number, ParticleBindingMode.Multiply));
        Assert.False(Setting(EmitterModuleType.Draw, "camera_offset").IsBindable);
        Assert.False(Setting(EmitterModuleType.Ribbon, "max_points").IsBindable);
        Assert.False(Setting(EmitterModuleType.Draw, "texture_asset_id").IsBindable);
    }

    private static EmitterModuleSetting Setting(EmitterModuleType type, string key) => type.Settings.Single(s => s.Key == key);

    [Theory]
    [InlineData("parameters")]
    [InlineData("bindings")]
    public void A_Key_Of_Version_12_Is_Refused_In_An_Older_File(string key)
    {
        string message = Refusal(d =>
        {
            d["version"] = 11;
            if (key == "bindings")
            {
                d.Remove("parameters");
            }
        });

        Assert.Contains(key, message);
        Assert.EndsWith("requires particle version 12.", message);
    }
}
