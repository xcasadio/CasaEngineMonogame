using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.World;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>Random branches and varying delays, played from a seed (ADR-0544).</summary>
public sealed class RandomCutsceneRuntimeTests
{
    [Fact]
    public void TheSameSeed_GivesTheSameBranchesAndDelays_WhateverTheClock()
    {
        const int seed = 20261226;
        List<string> branches = null;
        foreach (var (rate, manual) in new[] { (30, false), (60, false), (144, false), (30, true), (60, true) })
        {
            var root = Flicker(out var choice, out var wait, 25);
            var run = Run(root, rate, manual, director => director.RandomSeed = seed);

            var played = run.Starts.Where(start => start.Action is EventCutsceneActionData).Select(start => ((EventCutsceneActionData)start.Action).Name).ToList();
            branches ??= played;
            Assert.Equal(branches, played);
            Assert.Equal(25, played.Count);

            // The delays: each one lasts what the shared function draws, to the next update.
            var draws = CutsceneRandomDraws.Create(root, seed);
            var starts = run.Starts.Where(start => ReferenceEquals(start.Action, wait)).ToList();
            var ends = run.Ends.Where(end => ReferenceEquals(end.Action, wait)).ToList();
            for (int lap = 0; lap < starts.Count; lap++)
            {
                Assert.Equal(played[lap], ((EventCutsceneActionData)choice.Actions[draws.NextBranch(choice)]).Name);
                float expected = draws.NextSeconds(wait, wait.Seconds, wait.RandomExtraSeconds);
                Assert.InRange(expected, 0.1f, 0.4f);
                Assert.InRange(ends[lap].Seconds - starts[lap].Seconds, expected - 0.0001, expected + (1d / rate) + 0.0001);
            }
        }

        Assert.True(branches.Distinct().Count() == 3, string.Join(",", branches));
    }

    [Fact]
    public void AnotherSeed_GivesOtherDraws()
    {
        Assert.NotEqual(Branches(1), Branches(2));

        static List<string> Branches(int seed) => EventNames(Run(Flicker(out _, out _, 25), 60, true, director => director.RandomSeed = seed));
    }

    [Fact]
    public void ALoop_DrawsTheSameValues_WhateverTheOtherLoopsDo()
    {
        var alone = Names(0.05f, false);

        Assert.Equal(alone, Names(0.3f, false));
        Assert.Equal(alone, Names(0.05f, true));

        static List<string> Names(float otherWait, bool otherRuns)
        {
            var other = new RepeatCutsceneActionData { Count = otherRuns ? 40 : 2, Actions = { Choice(Event("x"), Event("y")), new WaitCutsceneActionData { Seconds = otherWait } } };
            var root = new ParallelCutsceneActionData { Actions = { other, Flicker(out _, out _, 25) } };
            return EventNames(Run(root, 60, false, director => director.RandomSeed = 7)).Where(name => name is not ("x" or "y")).ToList();
        }
    }

    [Fact]
    public void TwoDirectors_DoNotTakeEachOthersDraws()
    {
        var world = new World();
        var first = world.RuntimeSystems.CreateCutsceneDirector();
        var second = world.RuntimeSystems.CreateCutsceneDirector();
        var firstNames = Record(first);
        var secondNames = Record(second);
        first.RandomSeed = 3;
        second.RandomSeed = 3;
        first.Play(Asset(Flicker(out _, out _, 12)));
        Advance(world, 20);
        second.Play(Asset(Flicker(out _, out _, 12)));
        Advance(world, 600);

        Assert.Equal(12, firstNames.Count);
        Assert.Equal(firstNames, secondNames);
    }

    [Fact]
    public void WithoutAGivenSeed_EachPlayTakesItsOwn_WhichReplaysIt()
    {
        var world = new World();
        var director = world.CutsceneDirector;
        Assert.Null(director.RandomSeed);
        var seeds = new HashSet<int>();
        for (int play = 0; play < 5; play++)
        {
            director.Play(Asset(Flicker(out _, out _, 5)));
            seeds.Add(director.PlayRandomSeed);
        }

        Assert.True(seeds.Count > 1);

        var names = Record(director);
        Advance(world, 300);
        var first = names.ToList();
        names.Clear();
        director.RandomSeed = director.PlayRandomSeed;
        director.Play(Asset(Flicker(out _, out _, 5)));
        Advance(world, 300);

        Assert.Equal(5, first.Count);
        Assert.Equal(first, names);
    }

    [Fact]
    public void ThePlaySeed_IsTheGivenOne_AndAPlayThatStartsNothingKeepsIt()
    {
        var director = new World().CutsceneDirector;
        director.RandomSeed = 41;
        director.Play(Asset(new WaitCutsceneActionData { Seconds = 1f }));
        Assert.Equal(41, director.PlayRandomSeed);

        director.RandomSeed = 42;
        director.Play(Asset(new WaitCutsceneActionData { Seconds = -1f }));

        Assert.Equal(CutsceneRuntimeState.Invalid, director.GetDebugSnapshot().State);
        Assert.Equal(41, director.PlayRandomSeed);
    }

    [Fact]
    public void Branches_FollowTheirWeights_AndAWeightOfZeroIsNeverDrawn()
    {
        var choice = Choice(Event("a"), Event("never"), Event("b"), Event("last"));
        float[] weights = [3f, 0f, 1f, 0f];
        for (int index = 0; index < weights.Length; index++)
        {
            choice.Actions[index].Weight = weights[index];
        }

        var draws = CutsceneRandomDraws.Create(choice, 5);
        var counts = new int[4];
        for (int run = 0; run < 10000; run++)
        {
            counts[draws.NextBranch(choice)]++;
        }

        Assert.InRange(counts[0], 7300, 7700);
        Assert.Equal(0, counts[1]);
        Assert.Equal(10000 - counts[0], counts[2]);
        Assert.Equal(0, counts[3]);
        Assert.Equal(0.75d, CutsceneRandomDraws.GetShare(choice.Actions, 0));
        Assert.Equal(0d, CutsceneRandomDraws.GetShare(choice.Actions, 1));
    }

    [Fact]
    public void ADelay_StaysWithinItsBounds_AndCoversThem()
    {
        var wait = new WaitCutsceneActionData { Seconds = 1f, RandomExtraSeconds = 2f };
        var draws = CutsceneRandomDraws.Create(wait, 9);
        var seconds = Enumerable.Range(0, 10000).Select(_ => draws.NextSeconds(wait, wait.Seconds, wait.RandomExtraSeconds)).ToList();

        Assert.All(seconds, value => Assert.InRange(value, 1f, 3f));
        Assert.True(seconds.Min() < 1.01f && seconds.Max() > 2.99f);
        Assert.InRange(seconds.Average(), 1.97f, 2.03f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADelayTooLongForAFloat_StaysFinite_AndLasts(bool manual)
    {
        var wait = new WaitCutsceneActionData { Seconds = float.MaxValue, RandomExtraSeconds = float.MaxValue };
        var draws = CutsceneRandomDraws.Create(wait, 9);
        var at = new AtCutsceneActionData { Seconds = float.MaxValue, RandomExtraSeconds = float.MaxValue, Actions = { Event("late") } };

        var run = Run(new ParallelCutsceneActionData { Actions = { wait, at } }, 60, manual);

        Assert.Equal(CutsceneRuntimeState.Playing, run.State);
        Assert.Empty(run.Ends);
        Assert.Empty(EventNames(run));
        Assert.Equal(float.MaxValue, draws.FirstSeconds(wait, wait.Seconds, wait.RandomExtraSeconds));
        Assert.Equal(float.MaxValue, draws.NextSeconds(wait, wait.Seconds, wait.RandomExtraSeconds));
    }

    [Fact]
    public void AFirstDraw_IsReadWithoutCountingIt()
    {
        var root = Flicker(out var choice, out var wait, 1);
        var draws = CutsceneRandomDraws.Create(root, 11);

        int branch = draws.FirstBranch(choice);
        float seconds = draws.FirstSeconds(wait, wait.Seconds, wait.RandomExtraSeconds);

        Assert.Equal(branch, draws.FirstBranch(choice));
        Assert.Equal(branch, draws.NextBranch(choice));
        Assert.Equal(seconds, draws.NextSeconds(wait, wait.Seconds, wait.RandomExtraSeconds));
    }

    [Fact]
    public void ACutsceneWithoutRandomness_HasNoDraws()
    {
        var root = new SequenceCutsceneActionData { Actions = { new WaitCutsceneActionData { Seconds = 1f }, new AtCutsceneActionData() } };

        Assert.Null(CutsceneRandomDraws.Create(root, 1));
        Assert.False(CutsceneRandomDraws.ContainsRandom(root));
        Assert.True(CutsceneRandomDraws.ContainsRandom(Flicker(out _, out _, 1)));
    }

    [Fact]
    public void Drawing_DoesNotAllocate()
    {
        var root = Flicker(out var choice, out var wait, 1);
        var draws = CutsceneRandomDraws.Create(root, 1);
        draws.NextBranch(choice);
        draws.NextSeconds(wait, 1f, 1f);

        var before = AllocationWindow.Start();
        for (int run = 0; run < 1000; run++)
        {
            draws.NextBranch(choice);
            draws.NextSeconds(wait, 1f, 1f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void AParallel_WaitsForTheDrawnBranch_AndTheOthersNeverStart()
    {
        var choice = Choice(new WaitCutsceneActionData { Seconds = 2f }, new AtCutsceneActionData { Seconds = 1f, Weight = 0f, Actions = { Event("other") } });
        var after = Event("after");
        var run = Run(new SequenceCutsceneActionData { Actions = { new ParallelCutsceneActionData { Actions = { choice, new WaitCutsceneActionData { Seconds = 0.1f } } }, after } }, 60, false);

        Assert.DoesNotContain(run.Starts, start => start.Action is AtCutsceneActionData || ReferenceEquals(start.Action, choice.Actions[1]));
        Assert.InRange(run.Starts.Single(start => ReferenceEquals(start.Action, after)).Seconds, 2d, 2.05d);
        Assert.Contains(run.Ends, end => ReferenceEquals(end.Action, choice));
    }

    [Fact]
    public void AChoiceWithoutChildren_EndsAtOnce()
    {
        var run = Run(new SequenceCutsceneActionData { Actions = { new RandomChoiceCutsceneActionData(), Event("after") } }, 60, false);

        Assert.Equal(["after"], EventNames(run));
        Assert.Equal(CutsceneRuntimeState.Completed, run.State);
    }

    [Fact]
    public void AStopDuringTheDrawnBranch_StartsNothingMore()
    {
        var world = new World();
        var director = world.CutsceneDirector;
        var names = Record(director);
        director.Play(Asset(new SequenceCutsceneActionData
        {
            Actions = { Choice(new SequenceCutsceneActionData { Actions = { new WaitCutsceneActionData { Seconds = 1f }, Event("branch") } }), Event("after") },
        }));
        Advance(world, 5);

        director.Stop();
        Advance(world, 200);

        Assert.Empty(names);
        Assert.Equal(CutsceneRuntimeState.Stopped, director.GetDebugSnapshot().State);
    }

    [Fact]
    public void AFailureInTheDrawnBranch_FailsThePlay()
    {
        var run = Run(new SequenceCutsceneActionData { Actions = { Choice(new HideSpriteCutsceneActionData { EntityName = "nobody" }), Event("after") } }, 60, false);

        Assert.Equal(CutsceneRuntimeState.Failed, run.State);
        Assert.Empty(EventNames(run));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APlayStartedWhenARandomActionStarts_GetsEveryDrawOfItsSeed(bool manual)
    {
        var expected = EventNames(Run(Flicker(out _, out _, 8), 60, manual, director => director.RandomSeed = 13));
        var root = Flicker(out _, out _, 8);
        var world = new World();
        var director = manual ? world.RuntimeSystems.CreateCutsceneDirector(60) : world.CutsceneDirector;
        director.RandomSeed = 13;
        var asset = Asset(root);
        var names = new List<string>();
        int restarts = 0;
        director.ActionStarted += (in CutsceneActionNotification notification) =>
        {
            if (CutsceneRandomDraws.IsRandom(notification.Action) && restarts < 3)
            {
                restarts++;
                names.Clear();
                director.Play(asset);
            }
            else if (notification.Action is EventCutsceneActionData data)
            {
                names.Add(data.Name);
            }
        };
        director.Play(asset);
        for (int update = 1; update <= 600; update++)
        {
            Update(world, director, manual, 60, update);
        }

        Assert.Equal(3, restarts);
        Assert.Equal(expected, names);
    }

    [Fact]
    public void AnEndlessLoopOverAParallelOfEvents_PlaysOnTheWorldsClock()
    {
        var world = new World();
        var names = Record(world.CutsceneDirector);
        world.CutsceneDirector.Play(Asset(new RepeatCutsceneActionData { Count = 0, Actions = { Choice(new ParallelCutsceneActionData { Actions = { Event("a") } }) } }));

        Advance(world, 30);

        Assert.True(world.CutsceneDirector.IsPlaying);
        Assert.True(names.Count > 5);
    }

    [Fact]
    public void ALoopWithAVaryingWaitFromZero_AlwaysLetsAnUpdatePass()
    {
        var world = new World();
        var director = world.CutsceneDirector;
        director.Play(Asset(new RepeatCutsceneActionData { Count = 0, Actions = { new WaitCutsceneActionData { RandomExtraSeconds = 0.0001f } } }));

        Advance(world, 500);

        Assert.True(director.IsPlaying);
    }

    // ---- Helpers ----

    private sealed record Played(CutsceneActionData Action, double Seconds);

    private sealed record Trace(List<Played> Starts, List<Played> Ends, CutsceneRuntimeState State);

    /// <summary>A light that flickers: one of three events, then a wait that varies.</summary>
    private static RepeatCutsceneActionData Flicker(out RandomChoiceCutsceneActionData choice, out WaitCutsceneActionData wait, int laps)
    {
        choice = Choice(Event("a"), Event("b"), Event("c"));
        choice.Actions[0].Weight = 2f;
        wait = new WaitCutsceneActionData { Seconds = 0.1f, RandomExtraSeconds = 0.3f };
        return new RepeatCutsceneActionData { Count = laps, Actions = { choice, wait } };
    }

    private static RandomChoiceCutsceneActionData Choice(params CutsceneActionData[] actions)
    {
        var choice = new RandomChoiceCutsceneActionData();
        choice.Actions.AddRange(actions);
        return choice;
    }

    private static EventCutsceneActionData Event(string name) => new() { Name = name };

    private static CutsceneAsset Asset(CutsceneActionData root) => new() { Name = "Random", RootAction = root };

    private static List<string> EventNames(Trace trace)
        => trace.Starts.Select(start => start.Action).OfType<EventCutsceneActionData>().Select(action => action.Name).ToList();

    private static List<string> Record(CutsceneDirector director)
    {
        var names = new List<string>();
        director.EventRaised += (in CutsceneEventNotification notification) => names.Add(notification.Name);
        return names;
    }

    private static Trace Run(CutsceneActionData root, int rate, bool manual, Action<CutsceneDirector> prepare = null)
    {
        var world = new World();
        var director = manual ? world.RuntimeSystems.CreateCutsceneDirector(rate) : world.CutsceneDirector;
        var starts = new List<Played>();
        var ends = new List<Played>();
        director.ActionStarted += (in CutsceneActionNotification notification) => starts.Add(new Played(notification.Action, notification.ElapsedSeconds));
        director.ActionEnded += (in CutsceneActionNotification notification) => ends.Add(new Played(notification.Action, notification.ElapsedSeconds));
        prepare?.Invoke(director);
        director.Play(Asset(root));
        for (int update = 1; update <= rate * 20 && director.IsPlaying; update++)
        {
            Update(world, director, manual, rate, update);
        }

        return new Trace(starts, ends, director.GetDebugSnapshot().State);
    }

    private static void Update(World world, CutsceneDirector director, bool manual, int rate, int update)
    {
        if (manual)
        {
            director.Step();
        }
        else
        {
            world.Update(FrameTime.FromElapsedTime(1f / rate, update));
        }
    }

    private long _update;

    private void Advance(World world, int updates)
    {
        for (int index = 0; index < updates; index++)
        {
            world.Update(FrameTime.FromElapsedTime(1f / 60f, ++_update));
        }
    }
}
