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

/// <summary>The forces of an emitter in a version 8 file and their validation (ADR-0439).</summary>
public sealed class ParticleForceFormatTests
{
    private static JObject Save(ParticleEffectAsset asset)
    {
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        return node;
    }

    private static ParticleEffectAsset Asset(params ParticleForce[] forces)
    {
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(new ParticleEmitterDefinition());
        asset.Emitters.Add(new ParticleEmitterDefinition { Name = "Ring" });
        asset.Emitters[1].Simulation.Forces.AddRange(forces);
        return asset;
    }

    [Theory]
    [InlineData(ParticleForceType.Attraction, "attraction")]
    [InlineData(ParticleForceType.Vortex, "vortex")]
    [InlineData(ParticleForceType.Orbit, "orbit")]
    [InlineData(ParticleForceType.Radial, "radial")]
    public void EachType_WithEveryKey_IsReadBack(ParticleForceType type, string name)
    {
        bool from = type is ParticleForceType.Attraction or ParticleForceType.Radial;
        JObject saved = Save(Asset(new ParticleForce
        {
            Type = type, Center = new Vector3(1, 2, 3), Axis = new Vector3(0, 0, -2), Strength = new FloatRange(-3f, 4f),
            From = from ? ParticleForceOrigin.Axis : ParticleForceOrigin.Point, OverLifetime = FloatCurve.EaseOut(),
        }));
        Assert.Equal(8, (int)saved["version"]!);
        JToken node = saved.SelectToken("emitters[1].simulation.forces[0]")!;
        Assert.Equal(name, (string)node["type"]!);
        Assert.Equal(from ? "axis" : null, (string?)node["from"]);

        var loaded = new ParticleEffectAsset();
        loaded.Load(saved);
        ParticleForce force = Assert.Single(loaded.Emitters[1].Simulation.Forces);
        Assert.Equal(type, force.Type);
        Assert.Equal(new Vector3(1, 2, 3), force.Center);
        Assert.Equal(new Vector3(0, 0, -2), force.Axis);
        Assert.Equal(new FloatRange(-3f, 4f), force.Strength);
        Assert.Equal(FloatCurve.EaseOut().Keys, force.OverLifetime.Keys);
        Assert.Empty(loaded.Validate());
        Assert.True(JToken.DeepEquals(saved, Save(loaded)));
    }

    [Fact]
    public void DefaultValues_AreNotWritten_AndTheOrderIsKept()
    {
        JObject saved = Save(Asset(new ParticleForce { Type = ParticleForceType.Orbit, Strength = FloatRange.Constant(90f) },
            new ParticleForce { Type = ParticleForceType.Radial }));

        var forces = (JArray)saved.SelectToken("emitters[1].simulation.forces")!;
        Assert.Equal(new[] { "type", "strength" }, ((JObject)forces[0]).Properties().Select(property => property.Name));
        Assert.Equal("radial", (string)forces[1]["type"]!);
        Assert.Null(saved.SelectToken("emitters[0].simulation.forces"));
    }

    [Fact]
    public void WithoutAForce_TheFileKeepsItsVersion()
        => Assert.Equal(ParticleEffectAsset.LegacyWriteVersion, (int)Save(Asset())["version"]!);

    [Theory]
    [InlineData("version", "emitters[1].simulation.forces: requires particle version 8.")]
    [InlineData("array", "emitters[1].simulation.forces: expected an array of forces.")]
    [InlineData("type", "emitters[1].simulation.forces[0].type: must be attraction, vortex, orbit, radial, but is \"spin\".")]
    [InlineData("no type", "emitters[1].simulation.forces[0].type: must be attraction, vortex, orbit, radial, but is missing.")]
    [InlineData("center", "emitters[1].simulation.forces[0].center.y: expected a finite single-precision number.")]
    [InlineData("strength", "emitters[1].simulation.forces[0].strength.max: expected a finite single-precision number.")]
    [InlineData("range", "emitters[1].simulation.forces[0].strength: min must not be above max.")]
    [InlineData("curve", "emitters[1].simulation.forces[0].over_lifetime: expected an object with at least one key.")]
    [InlineData("from", "emitters[1].simulation.forces[0].from: is only read by attraction and radial; orbit turns around its axis.")]
    [InlineData("axis", "emitters[1].simulation.forces[0] (orbit) axis cannot be zero.")]
    public void ABadForce_IsRefusedWithItsPath(string change, string message)
    {
        JObject node = Save(Asset(new ParticleForce { Type = ParticleForceType.Orbit, Center = Vector3.One }));
        var simulation = (JObject)node.SelectToken("emitters[1].simulation")!;
        JToken force = simulation["forces"]![0]!;
        switch (change)
        {
            case "version": node["version"] = 7; break;
            case "array": simulation["forces"] = new JObject(); break;
            case "type": force["type"] = "spin"; break;
            case "no type": force["type"]!.Parent!.Remove(); break;
            case "center": force["center"]!["y"] = double.PositiveInfinity; break;
            case "strength": force["strength"]!["max"]!.Parent!.Remove(); break;
            case "range": force["strength"]!["min"] = 2f; break;
            case "curve": force["over_lifetime"] = new JObject { ["keys"] = new JArray() }; break;
            case "from": force["from"] = "axis"; break;
            case "axis": force["axis"] = new JObject { ["x"] = 0, ["y"] = 0, ["z"] = 0 }; break;
        }

        Assert.Equal(message, Assert.Throws<JsonSerializationException>(() => new ParticleEffectAsset().Load(node)).Message);
    }

    [Fact]
    public void AZeroAxis_IsNamedByTheValidation_AndRefusedByTheRuntime()
    {
        ParticleEffectAsset asset = Asset(new ParticleForce(), new ParticleForce { Type = ParticleForceType.Orbit, Axis = Vector3.Zero });

        Assert.Equal("Emitter 'Ring' forces[1] (orbit) axis cannot be zero.", Assert.Single(asset.Validate()));
        Assert.Contains("forces[1] (orbit) axis cannot be zero.",
            Assert.Throws<ArgumentException>(() => new ParticleEmitterRuntime(asset.Emitters[1])).Message);
    }
}
