using CasaEngine.Core.Time;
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
    private const uint LargestDrawnSeed = (1u << 24) - 1u;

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

    [Fact]
    public void EveryDrawnSeed_IsGivenBackByTheParameter()
    {
        CutsceneDirector director = new Fixture().Director();
        for (int seed = 0; seed < 2000; seed++)
        {
            uint drawn = CutsceneRandomDraws.GetEffectSeed(seed, seed % 7);
            Assert.InRange(drawn, 0u, LargestDrawnSeed);
            Assert.Equal(drawn, (uint)(float)drawn);
        }

        Assert.Equal(LargestDrawnSeed, PlaySeed(director, RandomBolt(), LargestDrawnSeed));
    }

    [Fact]
    public void TheSeedParameterWins_AndAnInvalidOneIsDrawnAgain()
    {
        CutsceneDirector director = new Fixture().Director();
        director.RandomSeed = 5;
        uint[] drawn = [PlaySeed(director, RandomBolt()), PlaySeed(director, RandomBolt()), PlaySeed(director, RandomBolt())];
        Assert.DoesNotContain(42u, drawn);
        director.RandomSeed = 5;
        Assert.Equal(7u, PlaySeed(director, RandomBolt(), 7f));
        Assert.Equal(drawn[1], PlaySeed(director, RandomBolt(), -1f));
        Assert.Equal(drawn[2], PlaySeed(director, RandomBolt(), float.NaN));

        // An effect that does not ask for a new seed keeps its own.
        VisualEffectAsset fixedBolt = RandomBolt();
        fixedBolt.RandomSeed = false;
        fixedBolt.Seed = uint.MaxValue;
        Assert.Equal(uint.MaxValue, PlaySeed(director, fixedBolt));
        Assert.Equal(uint.MaxValue, PlaySeed(director, fixedBolt, -1f));
    }

    [Fact]
    public void TheSeedOfTheDirector_GivesASequenceOfEffectsOutsideACutscene_StartedAgainWhenItIsSet()
    {
        CutsceneDirector director = new Fixture().Director();
        uint[] first = Ten(5);
        Assert.Equal(10, first.Distinct().Count());
        Assert.Equal(first, Ten(5));
        Assert.Empty(first.Intersect(Ten(6)));
        Assert.Empty(Ten(null).Intersect(Ten(null)));

        uint[] Ten(int? seed)
        {
            director.RandomSeed = seed;
            return Enumerable.Range(0, 10).Select(_ => PlaySeed(director, RandomBolt())).ToArray();
        }
    }

    [Fact]
    public void AnEffectOutsideACutscene_DoesNotMoveTheDrawsOfTheCutscene_NorTheOtherWayRound()
    {
        (string Effects, string Events) alone = RunStorm(3, 30);
        Assert.Equal(alone, RunStorm(3, 30, effectsBefore: 4));

        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        director.RandomSeed = 3;
        uint[] expected = [PlaySeed(director, RandomBolt()), PlaySeed(director, RandomBolt())];
        director.RandomSeed = 3;
        uint before = PlaySeed(director, RandomBolt());
        director.Play(new CutsceneAsset { Name = "storm", RootAction = Storm(fixture, withEffects: true) });
        Steps(director, 6);
        Assert.Equal(expected, new[] { before, PlaySeed(director, RandomBolt()) });
        Assert.DoesNotContain(expected[0].ToString(), alone.Effects, StringComparison.Ordinal);
    }

    // Three bolts, one of them in a loop, next to a loop whose laps depend on the draws.
    private static CutsceneActionData Storm(Fixture fixture, bool withEffects)
    {
        Guid bolt = fixture.Add(RandomBolt(), "bolt");
        VisualEffectAsset fixedBolt = RandomBolt();
        fixedBolt.RandomSeed = false;
        PlayEffectCutsceneActionData Play(Guid id) => new() { EffectAssetId = id, Wait = false };
        var loop = new RepeatCutsceneActionData { Count = 4, Actions = { new WaitCutsceneActionData { Seconds = 0.2f, RandomExtraSeconds = 0.6f } } };
        var choice = new RandomChoiceCutsceneActionData { Actions = { new EventCutsceneActionData { Name = "a" }, new EventCutsceneActionData { Name = "b" }, new EventCutsceneActionData { Name = "c" } } };
        loop.Actions.Add(choice);
        var root = new ParallelCutsceneActionData();
        if (withEffects)
        {
            root.Actions.Add(Play(bolt));
            root.Actions.Add(Play(fixture.Add(fixedBolt, "fixed")));
            loop.Actions.Insert(0, Play(bolt));
        }

        root.Actions.Add(loop);
        return root;
    }

    // The seeds of the effects by action, in the order each one started them, and the events.
    private static (string Effects, string Events) RunStorm(int? seed, int rate, bool withEffects = true, bool worldClock = false, int effectsBefore = 0)
    {
        var fixture = new Fixture();
        CutsceneDirector director = worldClock ? fixture.World.RuntimeSystems.CreateCutsceneDirector() : fixture.World.RuntimeSystems.CreateCutsceneDirector(rate);
        director.RandomSeed = seed;
        var actions = new List<CutsceneActionData>();
        var seeds = new Dictionary<CutsceneActionData, List<uint>>();
        var events = new List<string>();
        int started = effectsBefore;
        for (int index = 0; index < effectsBefore; index++)
        {
            PlaySeed(director, RandomBolt());
        }

        director.EventRaised += (in CutsceneEventNotification notification) => events.Add(notification.Name);
        director.ActionEnded += (in CutsceneActionNotification notification) =>
        {
            if (notification.Action is PlayEffectCutsceneActionData)
            {
                if (!seeds.TryGetValue(notification.Action, out List<uint> played))
                {
                    seeds[notification.Action] = played = [];
                    actions.Add(notification.Action);
                }

                played.Add(director.FindEffect(++started).Seed);
            }
        };
        director.Play(new CutsceneAsset { Name = "storm", RootAction = Storm(fixture, withEffects) });
        for (int update = 1; update <= rate * 10 && director.IsPlaying; update++)
        {
            if (worldClock)
            {
                fixture.World.Update(FrameTime.FromElapsedTime(1f / rate, update));
            }
            else
            {
                director.Step();
            }
        }

        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
        return (string.Join(" | ", actions.Select(action => string.Join(",", seeds[action]))), string.Join(",", events));
    }

    [Fact]
    public void TheSeedOfACutscene_GivesTheOnesOfItsEffects_WhateverTheClock()
    {
        (string Effects, string Events) first = RunStorm(20261227, 15);
        foreach ((int rate, bool worldClock) in new[] { (30, false), (60, false), (30, true), (144, true) })
        {
            Assert.Equal(first, RunStorm(20261227, rate, worldClock: worldClock));
        }

        // The bolt alone, the one that keeps the seed of its file, the four of the loop: all others differ.
        string[] byAction = first.Effects.Split(" | ");
        Assert.Equal(3, byAction.Length);
        Assert.Equal("42", byAction[1]);
        string[] drawn = [byAction[0], .. byAction[2].Split(',')];
        Assert.Equal(5, drawn.Distinct().Count());

        Assert.NotEqual(first.Effects, RunStorm(20261228, 15).Effects);
        Assert.NotEqual(RunStorm(null, 15).Effects, RunStorm(null, 15).Effects);
    }

    [Fact]
    public void TheEffectsOfACutscene_ChangeNeitherItsBranchesNorItsDelays()
        => Assert.Equal(RunStorm(3, 30, withEffects: false).Events, RunStorm(3, 30).Events);

    [Fact]
    public void ThePlaySeed_ReplaysTheEffectsOfAPlayThatTookItsOwn()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        var asset = new CutsceneAsset { Name = "bolt", RootAction = new PlayEffectCutsceneActionData { EffectAssetId = fixture.Add(RandomBolt(), "bolt"), Wait = false } };
        int id = 0;
        uint first = Play();
        uint second = Play();
        Assert.NotEqual(first, second);
        director.RandomSeed = director.PlayRandomSeed;
        Assert.Equal(second, Play());

        uint Play()
        {
            director.Play(asset);
            uint seed = 0u;
            director.ActionEnded += Read;
            Steps(director, 2);
            director.ActionEnded -= Read;
            return seed;

            void Read(in CutsceneActionNotification notification) => seed = director.FindEffect(++id).Seed;
        }
    }

    [Fact]
    public void AnEffectPlayedAfterTheCutsceneWasReplaced_StartsNothing_AndTheNewPlayKeepsItsDraws()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        director.RandomSeed = 9;
        var asset = new CutsceneAsset { Name = "bolt", RootAction = new PlayEffectCutsceneActionData { EffectAssetId = fixture.Add(RandomBolt(), "bolt") } };
        int restarts = 0;
        director.ActionStarted += (in CutsceneActionNotification _) =>
        {
            if (restarts++ == 0)
            {
                director.Play(asset);
            }
        };
        director.Play(asset);
        Steps(director, 3);

        Assert.Equal(2, restarts);
        Assert.Equal(1, director.EffectCount);
        uint seed = director.FindEffect(1).Seed;
        director.Play(asset);
        Steps(director, 3);
        Assert.Equal(seed, director.FindEffect(2).Seed);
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
}
