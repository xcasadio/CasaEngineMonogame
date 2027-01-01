using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The draw order of an effect (ADR-0590): its key, its version, and the elements that receive it.</summary>
public sealed partial class VisualEffectRuntimeTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-4)]
    public void TheDrawOrder_IsGivenToTheParticlesTheTrailsAndTheBeams(int drawOrder)
    {
        var fixture = new Fixture();
        fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        VisualEffectAsset effect = Effect(1.0, fixture.Particles(Emitter(rate: 12f)), Trail(), Beam(At(1f), At(9f)));
        effect.DrawOrder = drawOrder;
        Assert.True(director.PlayEffect(effect, null, null, null) > 0, director.LastEffectFailure);

        SceneComponent[] roots = fixture.Elements().Select(element => element.RootComponent!).ToArray();
        Assert.Equal(drawOrder, Assert.Single(roots.OfType<ParticleSystemComponent>()).DrawOrder);
        Assert.Equal(drawOrder, Assert.Single(roots.OfType<EffectTrailComponent>()).DrawOrder);
        Assert.Equal(drawOrder, Assert.Single(roots.OfType<EffectBeamComponent>()).DrawOrder);
    }

    [Fact]
    public void TheDrawOrder_IsWrittenOnlyWhenItIsNotZero_WithVersion16()
    {
        VisualEffectAsset effect = Effect(1.0, new VisualEffectParticlesElement { ParticleAssetId = Guid.NewGuid() });
        JObject plain = Written(effect);
        Assert.False(plain.ContainsKey("draw_order"));
        Assert.True((int)plain["version"]! < VisualEffectAsset.DrawOrderVersion);

        effect.DrawOrder = -2;
        JObject ordered = Written(effect);
        Assert.Equal(-2, (int)ordered["draw_order"]!);
        Assert.Equal(VisualEffectAsset.DrawOrderVersion, (int)ordered["version"]!);
        var read = new VisualEffectAsset();
        read.Load(ordered);
        Assert.Empty(read.LoadErrors);
        Assert.Equal(-2, read.DrawOrder);

        // The same object read again from a file of before: no value is left behind.
        read.Load(plain);
        Assert.Empty(read.LoadErrors);
        Assert.Equal(0, read.DrawOrder);

        static JObject Written(VisualEffectAsset asset)
        {
            var node = new JObject();
            VisualEffectAssetJsonWriter.Save(asset, node);
            return node;
        }
    }

    [Theory]
    [InlineData(15, "1", "version 16")]
    [InlineData(16, "1.5", "must be an integer")]
    [InlineData(16, "\"front\"", "front")]
    [InlineData(16, "3000000000", "must be an integer")]
    public void ADrawOrderThatCannotBeRead_IsReportedUnderItsKey(int version, string value, string message)
    {
        var read = new VisualEffectAsset();
        read.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(), ["name"] = "Aura", ["version"] = version, ["schema_version"] = version,
            ["duration_seconds"] = 1.0, ["draw_order"] = JToken.Parse(value), ["elements"] = new JArray(),
        });
        Assert.Contains(read.LoadErrors, error => error.Path == "draw_order" && error.Message.Contains(message, StringComparison.Ordinal));
    }
}
