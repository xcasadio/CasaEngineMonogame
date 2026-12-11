using CasaEngine.Framework.Cutscenes;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The branches of a Parallel on a clock the game advances (ADR-0306).</summary>
public sealed class ManualClockParallelTests
{
    private const int Rate = 15;
    private const string Pending = "Fails until the branches of a Parallel start on its step (ADR-0306, task T1.2).";

    [Theory(Skip = Pending)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(7)]
    [InlineData(40)]
    public void TheHeadOfABranch_RunsOnTheParallelsFirstStep_AndAWaitOfNStepsEndsOnStepN(int steps)
    {
        var root = new ParallelCutsceneActionData
        {
            Actions =
            {
                Event("a"),
                new SequenceCutsceneActionData { Actions = { new WaitFramesCutsceneActionData { Frames = steps }, Event("b") } },
            },
        };

        Assert.Equal(new[] { "a@0", $"b@{steps}" }, EventSteps(root));
    }

    [Fact(Skip = Pending)]
    public void AnAtOfNSteps_InAParallel_RaisesItsEventOnStepN_ForNFrom1To400()
    {
        for (int steps = 1; steps <= 400; steps++)
        {
            var root = new ParallelCutsceneActionData
            {
                Actions = { new AtCutsceneActionData { Seconds = (float)steps / Rate, Actions = { Event("c") } } },
            };

            Assert.Equal(new[] { $"c@{steps}" }, EventSteps(root));
        }
    }

    [Theory(Skip = Pending)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(30)]
    public void AParallel_EndsOnTheStepItsLastBranchEnds(int steps)
    {
        var root = new SequenceCutsceneActionData
        {
            Actions =
            {
                new ParallelCutsceneActionData
                {
                    Actions = { new WaitFramesCutsceneActionData { Frames = steps }, new WaitFramesCutsceneActionData { Frames = 1 } },
                },
                Event("d"),
            },
        };

        Assert.Equal(new[] { $"d@{steps}" }, EventSteps(root));
    }

    [Fact(Skip = Pending)]
    public void ANestedParallel_FollowsTheSameRules()
    {
        var root = new ParallelCutsceneActionData
        {
            Actions =
            {
                new ParallelCutsceneActionData
                {
                    Actions =
                    {
                        Event("e"),
                        new SequenceCutsceneActionData { Actions = { new WaitFramesCutsceneActionData { Frames = 6 }, Event("f") } },
                    },
                },
                new SequenceCutsceneActionData
                {
                    Actions =
                    {
                        new ParallelCutsceneActionData { Actions = { new WaitFramesCutsceneActionData { Frames = 3 } } },
                        Event("g"),
                    },
                },
            },
        };

        Assert.Equal(new[] { "e@0", "g@3", "f@6" }, EventSteps(root));
    }

    [Fact(Skip = Pending)]
    public void AParallelOfOneBranch_RaisesItsEventsOnTheStepsOfTheSameSequence()
    {
        static SequenceCutsceneActionData Track() => new()
        {
            Actions =
            {
                Event("start"),
                new WaitFramesCutsceneActionData { Frames = 4 },
                Event("ramp"),
                new AtCutsceneActionData { Seconds = 9f / Rate, Actions = { Event("impact") } },
                Event("end"),
            },
        };

        List<string> alone = EventSteps(Track());
        List<string> wrapped = EventSteps(new ParallelCutsceneActionData { Actions = { Track() } });

        Assert.Equal(new[] { "start@0", "ramp@4", "impact@13", "end@13" }, alone);
        Assert.Equal(alone, wrapped);
    }

    [Fact]
    public void Step_WithAParallelPlaying_DoesNotAllocate()
    {
        var world = new World();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.Play(new CutsceneAsset
        {
            Name = "Parallel",
            RootAction = new ParallelCutsceneActionData
            {
                Actions =
                {
                    new WaitFramesCutsceneActionData { Frames = 5000 },
                    new SequenceCutsceneActionData { Actions = { new WaitFramesCutsceneActionData { Frames = 4000 }, Event("x") } },
                },
            },
        });
        for (int index = 0; index < 20; index++)
        {
            director.Step();
        }

        var before = AllocationWindow.Start();
        for (int index = 0; index < 1000; index++)
        {
            director.Step();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(director.IsPlaying);
    }

    [Fact(Skip = Pending)]
    public void AnEndlessRepeatOfAParallelThatTakesNoStep_Fails_LikeTheSameRepeatOfASequence()
    {
        string Run(CutsceneActionData lap)
        {
            var world = new World();
            CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
            director.Play(new CutsceneAsset { Name = "Loop", RootAction = new RepeatCutsceneActionData { Count = 0, Actions = { lap } } });
            for (int index = 0; index < 10; index++)
            {
                director.Step();
            }

            CutsceneDebugSnapshot snapshot = director.GetDebugSnapshot();
            Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
            return snapshot.ActiveActionStopReason;
        }

        string sequence = Run(new SequenceCutsceneActionData { Actions = { Event("x") } });
        string parallel = Run(new ParallelCutsceneActionData { Actions = { Event("x") } });

        Assert.StartsWith("Repeat:", sequence);
        Assert.Equal(sequence, parallel);
    }

    [Fact(Skip = Pending)]
    public void AnEndlessRepeatOfAParallelOfOneStep_PlaysOneLapPerStep()
    {
        var root = new RepeatCutsceneActionData
        {
            Count = 0,
            Actions =
            {
                new ParallelCutsceneActionData
                {
                    Actions = { Event("lap"), new WaitCutsceneActionData { Seconds = 1f / Rate } },
                },
            },
        };

        List<string> trace = EventSteps(root, 6);

        Assert.Equal(new[] { "lap@0", "lap@1", "lap@2", "lap@3", "lap@4", "lap@5" }, trace);
    }

    [Fact(Skip = Pending)]
    public void APlayStartedByAHandlerDuringAStep_StartsOnTheNextStep()
    {
        var world = new World();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var trace = new List<string>();
        int step = -1;
        var next = new CutsceneAsset
        {
            Name = "Next",
            RootAction = new ParallelCutsceneActionData { Actions = { Event("next") } },
        };
        director.EventRaised += (in CutsceneEventNotification notification) =>
        {
            trace.Add($"{notification.Name}@{step}");
            if (notification.Name == "first")
            {
                director.Play(next);
            }
        };
        director.Ended += (_, args) =>
        {
            trace.Add($"ended:{args.Asset.Name}@{step}");
        };

        director.Play(new CutsceneAsset { Name = "First", RootAction = Event("first") });
        for (step = 0; step < 4; step++)
        {
            director.Step();
        }

        Assert.Equal("first@0", trace[0]);
        Assert.Contains("next@1", trace);
        Assert.DoesNotContain("next@0", trace);
    }

    /// <summary>Plays <paramref name="root"/> on a director of <see cref="Rate"/> steps per second and returns "name@frames" for each event raised, until the play ends or <paramref name="maxSteps"/> steps.</summary>
    private static List<string> EventSteps(CutsceneActionData root, int maxSteps = 1000)
    {
        var world = new World();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var trace = new List<string>();
        director.EventRaised += (in CutsceneEventNotification notification) => trace.Add($"{notification.Name}@{notification.ElapsedFrames}");
        director.Play(new CutsceneAsset { Name = "Measure", RootAction = root });
        for (int index = 0; index < maxSteps && director.IsPlaying; index++)
        {
            director.Step();
        }

        return trace;
    }

    private static EventCutsceneActionData Event(string name) => new() { Name = name };
}
