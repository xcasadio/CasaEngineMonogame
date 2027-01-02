using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>Version 11 refuses what it would otherwise drop at the next save.</summary>
public sealed class ParticleStackStrictReadingTests
{
    [Theory]
    [InlineData("size_over_life", "curve", "3", "curve: expected an object with keys.")]
    [InlineData("size_over_life", "curve", "{\"keys\":[]}", "curve.keys: expected at least one key.")]
    [InlineData("size_over_life", "curve", "{\"keys\":[3]}", "curve.keys[0]: expected an object with time and value.")]
    [InlineData("size_over_life", "curve", "{\"keys\":[{\"time\":0.5}]}", "curve.keys[0].value: expected a finite single-precision number.")]
    [InlineData("size_over_life", "curve", "{\"keys\":[{\"time\":0,\"vlaue\":1}]}", "curve.keys[0].vlaue: is not a key of this object.")]
    [InlineData("size_over_life", "curve", "{\"keys\":[{\"time\":0,\"value\":1}],\"loop\":true}", "curve.loop: is not a key of this object.")]
    [InlineData("color_over_life", "gradient", "{\"colour_keys\":[]}", "gradient.colour_keys: is not a key of this object.")]
    [InlineData("color_over_life", "gradient", "{\"color_keys\":[3]}", "gradient.color_keys[0]: expected an object.")]
    [InlineData("color_over_life", "gradient", "{\"color_keys\":[{\"time\":0}]}", "gradient.color_keys[0].color: expected an object with r, g, b and a.")]
    [InlineData("color_over_life", "gradient", "{\"color_keys\":[{\"time\":0,\"color\":{\"r\":1,\"g\":2,\"b\":3,\"a\":4,\"h\":5}}]}", "gradient.color_keys[0].color.h: is not a key of this object.")]
    [InlineData("color_over_life", "gradient", "{\"alpha_keys\":[{\"time\":0}]}", "gradient.alpha_keys[0].alpha: expected a finite single-precision number.")]
    [InlineData("color_over_life", "gradient", "{\"alpha_keys\":[{\"time\":0,\"alpha\":1,\"a\":1}]}", "gradient.alpha_keys[0].a: is not a key of this object.")]
    [InlineData("particle", "lifetime", "{\"min\":1,\"max\":2,\"mean\":1}", "lifetime.mean: is not a key of this object.")]
    [InlineData("particle", "size", "{\"min\":{\"x\":1,\"y\":1,\"z\":1},\"max\":{\"x\":1,\"y\":1}}", "size.min.z: is not a key of this object.")]
    [InlineData("gravity", "acceleration", "{\"x\":0,\"y\":1,\"z\":0,\"w\":0}", "acceleration.w: is not a key of this object.")]
    [InlineData("bursts", "bursts", "[{\"time\":0,\"count\":3}]", "bursts[0].count: is not a key of this object.")]
    public void AValueThatWouldBeLost_IsRefusedWithItsPath(string type, string setting, string value, string message)
    {
        var module = new JObject { ["type"] = type, [setting] = JToken.Parse(value) };

        var error = Assert.Throws<JsonSerializationException>(() => new ParticleEffectAsset().Load(Document(module)));

        Assert.Equal("emitters[0].modules[0]." + message, error.Message);
    }

    [Theory]
    [InlineData("", "max_particle: is not a key of a particle effect.")]
    [InlineData("emitters[0]", "emitters[0].max_particle: is not a key of an emitter.")]
    [InlineData("emitters[0].subemitters[0]", "emitters[0].subemitters[0].max_particle: is not a key of this object.")]
    public void AKeyOfTheEffectThatWouldBeLost_IsRefused(string where, string message)
    {
        JObject document = Document(new JObject { ["type"] = "rate" });
        var emitter = (JObject)document.SelectToken("emitters[0]")!;
        emitter["subemitters"] = new JArray(new JObject { ["event"] = "Birth", ["target_emitter_id"] = Guid.NewGuid().ToString(), ["count"] = 1 });
        ((JObject)(where.Length == 0 ? document : document.SelectToken(where)!))["max_particle"] = 50;

        var error = Assert.Throws<JsonSerializationException>(() => new ParticleEffectAsset().Load(document));

        Assert.Equal(message, error.Message);
    }

    // The index is the one of the file, whatever modules are switched off before the wrong one.
    [Theory]
    [InlineData("{\"type\":\"vortex\",\"axis\":{\"x\":0,\"y\":0,\"z\":0}}", "emitters[0].modules[3] (vortex) axis cannot be zero.")]
    [InlineData("{\"type\":\"ground\",\"ground_height\":0,\"restitution\":2}", "emitters[0].modules[3]: restitution must be in [0, 1].")]
    [InlineData("{\"type\":\"ribbon\",\"width\":0}", "emitters[0].modules[3].width must be finite and greater than zero.")]
    [InlineData("{\"type\":\"mesh_rotation\",\"angular_damping\":1}", "emitters[0].modules[3]: mesh_angular_damping requires Mesh render mode.")]
    [InlineData("{\"type\":\"draw\",\"render_mode\":\"Mesh\"}", "emitters[0].modules[3]: Mesh rendering requires a static model asset.")]
    public void AValueTheEmitterDoesNotAccept_IsRefusedWithTheIndexOfItsModule(string module, string message)
    {
        JObject document = Document(new JObject { ["type"] = "rate" });
        var emitter = (JObject)document.SelectToken("emitters[0]")!;
        emitter["simulation_space"] = "World";
        emitter["modules"] = new JArray(
            new JObject { ["type"] = "rate" },
            new JObject { ["type"] = "gravity" },
            new JObject { ["type"] = "orbit", ["enabled"] = false, ["strength"] = new JObject { ["min"] = 1, ["max"] = 1 } },
            JObject.Parse(module));

        var error = Assert.Throws<JsonSerializationException>(() => new ParticleEffectAsset().Load(document));

        Assert.Equal(message, error.Message);
    }

    [Fact]
    public void AnEmptyCurveOfAnOlderFile_IsSavedAsOneThatReadsTheSameAndCanBeReadBack()
    {
        var older = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Older",
            ["version"] = 3,
            ["emitters"] = new JArray(new JObject { ["simulation"] = new JObject { ["size_over_lifetime"] = new JObject { ["keys"] = new JArray() } } }),
        };
        var asset = new ParticleEffectAsset();
        asset.Load(older);

        var saved = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, saved);
        var loaded = new ParticleEffectAsset();
        loaded.Load(saved);

        Assert.Equal(0f, loaded.Emitters[0].FindModule<SizeOverLifeModule>().Curve.Evaluate(0.5f));
    }

    [Fact]
    public void AnEmptyCurveSetByCode_IsNotWritten()
    {
        var asset = new ParticleEffectAsset();
        asset.Load(Document(new JObject { ["type"] = "size_over_life" }));
        asset.Emitters[0].FindModule<SizeOverLifeModule>().Curve.Clear();

        Assert.Throws<InvalidOperationException>(() => ParticleEffectAssetJsonWriter.Save(asset, new JObject()));
    }

    // The runtime refuses such a stack with a message; the bounds must not fail before it does.
    [Fact]
    public void TheBoundsOfAnEffectWhoseParticleModuleWasRemovedByCode_DoNotFail()
    {
        var asset = new ParticleEffectAsset();
        asset.Load(Document(new JObject { ["type"] = "rate" }));
        var component = new ParticleSystemComponent();
        component.SetParticleEffectAsset(asset);

        asset.Emitters[0].Modules.RemoveAll(static module => module is ParticleModule);
        component.GetBoundingBox();

        var error = Assert.Throws<ArgumentException>(() => component.SetParticleEffectAsset(asset));
        Assert.Contains("the particle module is missing", error.Message);
    }

    private static JObject Document(JObject module)
        => new()
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "Document",
            ["version"] = ParticleEffectAsset.CurrentVersion,
            ["emitters"] = new JArray(new JObject { ["modules"] = new JArray(module) }),
        };
}
