using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>Cutscene directors on a clock the game advances (ADR-0304).</summary>
public sealed class ManualClockCutsceneDirectorTests
{
    private const int Rate = 15;

    private long _frame;

    [Fact]
    public void TheWorld_NeverAdvancesAManualDirector_OnlyStepDoes()
    {
        var world = new World();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);

        director.Play(WaitAsset(5f));
        UpdateWorld(world, 10, 0.1f);

        Assert.True(director.IsManualClock);
        Assert.Equal(Rate, director.StepsPerSecond);
        Assert.Equal(0, director.PlayElapsedFrames);
        Assert.Equal(0d, director.PlayElapsedSeconds);
        Assert.True(director.IsPlaying);

        for (int index = 0; index < 3; index++)
        {
            director.Step();
        }

        Assert.Equal(3, director.PlayElapsedFrames);
        Assert.Equal(3d / Rate, director.PlayElapsedSeconds);
    }

    [Fact]
    public void Step_ThrowsOnADirectorTheWorldAdvances()
    {
        var world = new World();

        Assert.Throws<InvalidOperationException>(() => world.CutsceneDirector.Step());
        Assert.Throws<InvalidOperationException>(() => world.RuntimeSystems.CreateCutsceneDirector().Step());
        Assert.False(world.CutsceneDirector.IsManualClock);
        Assert.Equal(0, world.CutsceneDirector.StepsPerSecond);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-15)]
    public void CreateCutsceneDirector_RefusesARateThatIsNotPositive(int rate)
    {
        var world = new World();

        Assert.Throws<ArgumentOutOfRangeException>(() => world.RuntimeSystems.CreateCutsceneDirector(rate));
    }

    [Fact]
    public void ClearAndRelease_StopAManualDirector_AndRaiseStoppedOnce()
    {
        var world = new World();
        CutsceneDirector cleared = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        CutsceneDirector released = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var clearedEnds = new List<CutsceneRuntimeState>();
        var releasedEnds = new List<CutsceneRuntimeState>();
        cleared.Ended += (_, args) => clearedEnds.Add(args.State);
        released.Ended += (_, args) => releasedEnds.Add(args.State);
        cleared.Play(WaitAsset(5f));
        released.Play(WaitAsset(5f));
        cleared.Step();
        released.Step();

        world.RuntimeSystems.ReleaseCutsceneDirector(released);
        world.RuntimeSystems.Clear();

        Assert.Equal([CutsceneRuntimeState.Stopped], clearedEnds);
        Assert.Equal([CutsceneRuntimeState.Stopped], releasedEnds);
        Assert.False(cleared.IsPlaying);
        Assert.False(released.IsPlaying);
        Assert.Empty(cleared.GetDebugSnapshot().ActiveCoroutines);
    }

    [Fact]
    public void AParallelAndItsEvents_RunUnderStep_WithoutAnyWorldUpdate()
    {
        var world = new World();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        var raised = new List<(string Name, long Frames)>();
        var ends = new List<CutsceneRuntimeState>();
        director.EventRaised += (in CutsceneEventNotification notification) => raised.Add((notification.Name, notification.ElapsedFrames));
        director.Ended += (_, args) => ends.Add(args.State);
        var asset = new CutsceneAsset
        {
            Name = "Parallel",
            RootAction = new ParallelCutsceneActionData
            {
                Actions =
                {
                    new SequenceCutsceneActionData
                    {
                        Actions = { new WaitFramesCutsceneActionData { Frames = 3 }, new EventCutsceneActionData { Name = "late" } },
                    },
                    new EventCutsceneActionData { Name = "early" },
                },
            },
        };

        director.Play(asset);
        for (int index = 0; index < 10 && ends.Count == 0; index++)
        {
            director.Step();
        }

        Assert.Equal(["early", "late"], raised.ConvertAll(entry => entry.Name));
        Assert.True(raised[0].Frames < raised[1].Frames);
        Assert.Equal([CutsceneRuntimeState.Completed], ends);
    }

    [Fact]
    public void Step_DoesNotAllocate()
    {
        var world = new World();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.Play(WaitAsset(1000f));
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
    }

    [Fact]
    public void AWaitAndAnAt_OfNSteps_EndAfterExactlyNSteps_ForNFrom1To400()
    {
        for (int steps = 1; steps <= 400; steps++)
        {
            float seconds = (float)steps / Rate;
            Assert.Equal(steps, MeasureSteps(new WaitCutsceneActionData { Seconds = seconds }));

            var at = new AtCutsceneActionData { Seconds = seconds, Actions = { new EventCutsceneActionData { Name = "at" } } };
            Assert.Equal(steps, MeasureSteps(at));
        }
    }

    [Fact]
    public void AFaceEntity_OfNSteps_EndsAfterExactlyNSteps_OnItsExactValue()
    {
        for (int steps = 1; steps <= 400; steps += 7)
        {
            var world = new World();
            Entity actor = AddActor(world, "Actor", Vector3.Zero);
            AddActor(world, "Target", new Vector3(5f, 0f, 0f));
            var face = new FaceEntityCutsceneActionData { EntityName = "Actor", TowardName = "Target", Seconds = (float)steps / Rate };

            Assert.Equal(steps, MeasureSteps(world, face));
            Vector3 forward = Vector3.Transform(-Vector3.UnitZ, actor.RootComponent!.Orientation);
            Assert.InRange(forward.X, 0.9999f, 1.0001f);
        }
    }

    [Fact]
    public void PositiveDurationsBelowAThousandthOfAStep_LastOneStep_WithoutException()
    {
        const float tiny = 1e-5f;
        Assert.Equal(1, MeasureSteps(new WaitCutsceneActionData { Seconds = tiny }));
        Assert.Equal(1, MeasureSteps(new AtCutsceneActionData { Seconds = tiny, Actions = { new EventCutsceneActionData { Name = "at" } } }));

        var world = new World();
        AddActor(world, "Actor", Vector3.Zero);
        AddActor(world, "Target", new Vector3(5f, 0f, 0f));
        Assert.Equal(1, MeasureSteps(world, new FaceEntityCutsceneActionData { EntityName = "Actor", TowardName = "Target", Seconds = tiny }));
    }

    [Fact]
    public void AnEndlessRepeatOfATinyWait_KeepsPlaying()
    {
        var world = new World();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.Play(new CutsceneAsset
        {
            Name = "Loop",
            RootAction = new RepeatCutsceneActionData { Count = 0, Actions = { new WaitCutsceneActionData { Seconds = 1e-5f } } },
        });

        for (int index = 0; index < 50; index++)
        {
            director.Step();
        }

        Assert.True(director.IsPlaying);
        Assert.Equal(CutsceneRuntimeState.Playing, director.GetDebugSnapshot().State);
    }

    /// <summary>Steps from the step on which the action starts to the step on which it ends, under a manual director.</summary>
    private static int MeasureSteps(CutsceneActionData action) => MeasureSteps(new World(), action);

    private static int MeasureSteps(World world, CutsceneActionData action)
    {
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        long started = -1;
        long ended = -1;
        director.ActionStarted += (in CutsceneActionNotification notification) =>
        {
            if (ReferenceEquals(notification.Action, action))
            {
                started = notification.ElapsedFrames;
            }
        };
        director.ActionEnded += (in CutsceneActionNotification notification) =>
        {
            if (ReferenceEquals(notification.Action, action))
            {
                ended = notification.ElapsedFrames;
            }
        };

        director.Play(new CutsceneAsset { Name = "Measure", RootAction = action });
        for (int index = 0; index < 1000 && ended < 0; index++)
        {
            director.Step();
        }

        Assert.True(started >= 0 && ended >= 0, "The action did not start and end.");
        return (int)(ended - started);
    }

    private static Entity AddActor(World world, string name, Vector3 position)
    {
        var root = new TestSceneComponent { LocalPosition = position };
        var entity = new Entity { Name = name, RootComponent = root };
        world.Entities.Add(entity);
        return entity;
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }

    private static CutsceneAsset WaitAsset(float seconds)
        => new() { Name = "Wait", RootAction = new WaitCutsceneActionData { Seconds = seconds } };

    private void UpdateWorld(World world, int updates, float seconds)
    {
        for (int index = 0; index < updates; index++)
        {
            world.Update(FrameTime.FromElapsedTime(seconds, ++_frame));
        }
    }
}
