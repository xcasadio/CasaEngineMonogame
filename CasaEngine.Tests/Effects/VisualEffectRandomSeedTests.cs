using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>A new seed at each play of an effect (ADR-0416): drawn when the asset asks for one and the play gives none.</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private const uint LargestDrawnSeed = 1u << 24;

    private static VisualEffectAsset RandomBolt()
    {
        VisualEffectAsset effect = Effect(3.0, Beam(At(1f), At(9f)));
        effect.RandomSeed = true;
        effect.Seed = 42u;
        return effect;
    }

    private static uint PlaySeed(CutsceneDirector director, VisualEffectAsset effect, float? seed = null)
    {
        int id = director.PlayEffect(effect, null, null, seed is { } value ? new Dictionary<string, float> { ["seed"] = value } : null);
        Assert.True(id > 0, director.LastEffectFailure);
        return director.FindEffect(id).Seed;
    }

    private static Vector3[] BoltPoints(Fixture fixture, VisualEffectAsset effect)
    {
        var beam = (EffectBeamComponent)fixture.Elements()[^1].RootComponent!;
        var element = (VisualEffectBeamElement)effect.Elements[0];
        var points = new RibbonPoint[EffectBeamShape.GetMaxPoints(element.Segments)];
        EffectBeamPose pose = Pose(beam);
        return points[..EffectBeamShape.BuildBeam(element, in pose, points).Count].Select(point => point.Position).ToArray();
    }

    [Fact]
    public void TenPlaysOfARandomBolt_AreTenShapes_EachGivenBackByItsSeed()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        VisualEffectAsset effect = RandomBolt();
        var plays = new List<(uint Seed, Vector3[] Points)>();
        for (int play = 0; play < 10; play++)
        {
            plays.Add((PlaySeed(director, effect), BoltPoints(fixture, effect)));
        }

        Assert.Equal(10, plays.Select(play => play.Seed).Distinct().Count());
        Assert.Equal(10, plays.Select(play => play.Points[4]).Distinct().Count());
        foreach ((uint seed, Vector3[] points) in plays)
        {
            Assert.InRange(seed, 0u, LargestDrawnSeed);
            Assert.Equal(seed, PlaySeed(director, effect, seed));
            Assert.Equal(points, BoltPoints(fixture, effect));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSmallestAndTheLargestDrawnSeeds_AreGivenBackByTheParameter(bool largest)
    {
        CutsceneDirector director = new Fixture().Director();
        director.EffectSeedRandom = new EdgeRandom(largest);
        uint seed = PlaySeed(director, RandomBolt());

        Assert.Equal(largest ? LargestDrawnSeed : 0u, seed);
        Assert.Equal(seed, PlaySeed(director, RandomBolt(), seed));
    }

    [Fact]
    public void TheSeedOfThePlayWins_AndAnInvalidOneIsDrawnAgain()
    {
        CutsceneDirector director = new Fixture().Director();
        director.EffectSeedRandom = new EdgeRandom(largest: true);
        Assert.Equal(7u, PlaySeed(director, RandomBolt(), 7f));
        Assert.Equal(LargestDrawnSeed, PlaySeed(director, RandomBolt(), -1f));
        Assert.Equal(LargestDrawnSeed, PlaySeed(director, RandomBolt(), float.NaN));

        // An effect that does not ask for a new seed keeps its own.
        VisualEffectAsset fixedBolt = RandomBolt();
        fixedBolt.RandomSeed = false;
        Assert.Equal(42u, PlaySeed(director, fixedBolt));
        Assert.Equal(42u, PlaySeed(director, fixedBolt, -1f));
    }

    [Fact]
    public void ADirectorThatDrawsNoSeed_KeepsTheOneOfTheAsset_AboveTheExactFloatsToo()
    {
        CutsceneDirector director = new Fixture().Director();
        director.DrawsEffectSeeds = false;
        VisualEffectAsset effect = RandomBolt();
        effect.Seed = uint.MaxValue;
        Assert.Equal(uint.MaxValue, PlaySeed(director, effect));
        Assert.Equal(uint.MaxValue, PlaySeed(director, effect));
        Assert.Equal(7u, PlaySeed(director, effect, 7f));
    }

    [Fact]
    public void ANullSource_GivesTheSharedOneBack()
    {
        CutsceneDirector director = new Fixture().Director();
        director.EffectSeedRandom = new EdgeRandom(largest: false);
        director.EffectSeedRandom = null;
        Assert.Same(Random.Shared, director.EffectSeedRandom);
    }

    [Fact]
    public void TheDrawnSeed_IsTheOneOfTheParticlesToo()
    {
        List<Vector3> first = Sparks(out uint seed);
        List<Vector3> second = Sparks(out _);
        List<Vector3> again = Sparks(out _, seed);

        Assert.NotEmpty(first);
        Assert.NotEqual(first, second);
        Assert.Equal(first, again);

        static List<Vector3> Sparks(out uint played, float? given = null)
        {
            var fixture = new Fixture();
            CutsceneDirector director = fixture.Director();
            VisualEffectAsset effect = Effect(1.0, fixture.Particles(Emitter(rate: 12f)));
            effect.RandomSeed = true;
            played = PlaySeed(director, effect, given);
            Steps(director, 2);
            var component = (ParticleSystemComponent)Assert.Single(fixture.Elements()).RootComponent!;
            var packets = new List<ParticleRenderPacket>();
            ParticleRenderPacketExtractor.Extract(component.RuntimeInstance!, Vector3.Zero, Microsoft.Xna.Framework.Color.White, packets);
            return packets.Select(packet => packet.Position).ToList();
        }
    }

    [Fact]
    public void RandomSeed_IsWrittenOnlyWhenTrue_WithVersion15()
    {
        VisualEffectAsset effect = Effect(1.0, new VisualEffectParticlesElement { ParticleAssetId = Guid.NewGuid() });
        JObject plain = Written(effect);
        Assert.False(plain.ContainsKey("random_seed"));
        Assert.True((int)plain["version"]! < VisualEffectAsset.BeamVersion);

        effect.RandomSeed = true;
        JObject random = Written(effect);
        Assert.True((bool)random["random_seed"]!);
        Assert.Equal(VisualEffectAsset.BeamVersion, (int)random["version"]!);
        var read = new VisualEffectAsset();
        read.Load(random);
        Assert.Empty(read.LoadErrors);
        Assert.True(read.RandomSeed);

        random["version"] = 12;
        random["schema_version"] = 12;
        read.Load(random);
        Assert.Contains(read.LoadErrors, error => error.Path == "random_seed" && error.Message.Contains("version 15", StringComparison.Ordinal));

        random["version"] = 15;
        random["schema_version"] = 15;
        random["random_seed"] = 1;
        read.Load(random);
        Assert.Contains(read.LoadErrors, error => error.Path == "random_seed");
        Assert.False(read.RandomSeed);

        static JObject Written(VisualEffectAsset asset)
        {
            var node = new JObject();
            VisualEffectAssetJsonWriter.Save(asset, node);
            return node;
        }
    }

    private sealed class EdgeRandom(bool largest) : Random
    {
        public override int Next(int maxValue) => largest ? maxValue - 1 : 0;
    }
}
