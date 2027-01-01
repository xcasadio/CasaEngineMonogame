using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>The stretched billboard in a version 8 file and its validation (ADR-0409).</summary>
public sealed class ParticleStretchedBillboardFormatTests
{
    private static readonly (string Key, Action<DrawModule> Set)[] Settings =
    {
        ("length_scale", renderer => renderer.LengthScale = 5f),
        ("speed_scale", renderer => renderer.SpeedScale = 0.05f),
        ("stretch_front_color", renderer => renderer.StretchFrontColor = new Color(255, 240, 200, 128)),
        ("stretch_back_color", renderer => renderer.StretchBackColor = new Color(0, 0, 255, 0)),
    };

    public static TheoryData<int> SettingIndices => new(Enumerable.Range(0, Settings.Length));

    private static ParticleEffectAsset Asset(ParticleRenderMode mode = ParticleRenderMode.StretchedBillboard)
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Rain" });
        asset.Emitters[0].FindModule<DrawModule>().RenderMode = mode;
        return asset;
    }

    private static JObject Save(ParticleEffectAsset asset)
    {
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static string LoadError(JObject node)
        => Assert.Throws<JsonSerializationException>(() => new ParticleEffectAsset().Load(node)).Message;

    [Fact]
    public void TheModeAlone_NeedsVersion8_AndWritesNoOtherKey()
    {
        ParticleEffectAsset asset = Asset(ParticleRenderMode.Billboard);
        JObject billboard = Save(asset);
        asset.Emitters[0].FindModule<DrawModule>().RenderMode = ParticleRenderMode.StretchedBillboard;
        JObject stretched = Save(asset);

        Assert.Equal(2, (int)billboard["version"]!);
        Assert.Equal(8, (int)stretched["version"]!);
        var loaded = new ParticleEffectAsset();
        loaded.Load(stretched);
        Assert.Equal(ParticleRenderMode.StretchedBillboard, loaded.Emitters[0].FindModule<DrawModule>().RenderMode);
        JObject old = (JObject)stretched.DeepClone();
        old["version"] = 7;
        Assert.Equal("emitters[0].renderer.render_mode StretchedBillboard: requires particle version 8.", LoadError(old));

        stretched["version"] = stretched["schema_version"] = 2;
        stretched["emitters"]![0]!["renderer"]!["render_mode"] = "Billboard";
        Assert.True(JToken.DeepEquals(billboard, stretched));
    }

    [Theory]
    [MemberData(nameof(SettingIndices))]
    public void EachSetting_IsReadBack_AndRefusedInAnOlderFile(int index)
    {
        ParticleEffectAsset asset = Asset();
        Settings[index].Set(asset.Emitters[0].FindModule<DrawModule>());
        Assert.Empty(asset.Validate());
        JObject saved = Save(asset);
        Assert.NotNull(saved["emitters"]![0]!["renderer"]![Settings[index].Key]);
        var loaded = new ParticleEffectAsset();
        loaded.Load(saved);
        Assert.True(JToken.DeepEquals(saved, Save(loaded)));
        Assert.Equal(Settings[index].Key, loaded.Emitters[0].FindModule<DrawModule>().FirstStretchKey);

        saved["version"] = 7;
        saved["emitters"]![0]!["renderer"]!["render_mode"] = "Billboard";
        Assert.Equal($"emitters[0].renderer.{Settings[index].Key}: requires particle version 8.", LoadError(saved));
    }

    [Theory]
    [MemberData(nameof(SettingIndices))]
    public void EachSetting_IsRefusedInAnotherMode_UntilItIsCleared(int index)
    {
        ParticleEffectAsset asset = Asset(ParticleRenderMode.Billboard);
        ParticleEmitterDefinition emitter = asset.Emitters[0];
        Settings[index].Set(emitter.FindModule<DrawModule>());
        string message = $"{Settings[index].Key} requires StretchedBillboard render mode.";

        Assert.Equal($"Emitter 'Rain': {message}", Assert.Single(asset.Validate()));
        Assert.Contains(message, Assert.Throws<ArgumentException>(() => new ParticleEmitterRuntime(emitter)).Message);
        Assert.Equal($"emitters[0].renderer: {message}", LoadError(Save(asset)));

        emitter.FindModule<DrawModule>().ClearStretch();
        Assert.Empty(asset.Validate());
        Assert.Equal(2, (int)Save(asset)["version"]!);
    }

    [Theory]
    [InlineData("length_scale", -1, "emitters[0].renderer: length_scale must be finite and non-negative.")]
    [InlineData("speed_scale", -0.5, "emitters[0].renderer: speed_scale must be finite and non-negative.")]
    [InlineData("length_scale", "long", "emitters[0].renderer.length_scale: expected a finite single-precision number.")]
    [InlineData("stretch_front_color", 3, "emitters[0].renderer.stretch_front_color: expected an object with r, g, b and a.")]
    [InlineData("stretch_back_color.g", 256, "emitters[0].renderer.stretch_back_color.g: expected an integer from 0 to 255.")]
    [InlineData("stretch_back_color.a", 0.5, "emitters[0].renderer.stretch_back_color.a: expected an integer from 0 to 255.")]
    public void ABadValue_IsRefusedWithItsPath(string path, object value, string message)
    {
        ParticleEffectAsset asset = Asset();
        foreach (var (_, set) in Settings)
        {
            set(asset.Emitters[0].FindModule<DrawModule>());
        }
        JObject node = Save(asset);
        ((JProperty)node.SelectToken("emitters[0].renderer." + path)!.Parent!).Value = JToken.FromObject(value);

        Assert.Equal(message, LoadError(node));
    }
}
