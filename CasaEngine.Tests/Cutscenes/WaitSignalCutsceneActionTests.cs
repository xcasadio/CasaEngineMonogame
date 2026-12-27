using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The WaitSignal action and <see cref="CutsceneDirector.Signal"/> (ADR-0344): the game holds a sequence and lets it go, a
/// signal sent early is kept for the play, a delay ends the wait without failing, on both clocks.
/// </summary>
public sealed class WaitSignalCutsceneActionTests
{
    private const float Step = 0.1f;
    private long _frame;

    // ---- JSON and validation ----

    [Fact]
    public void SaveLoad_RoundTripsTheNameAndTheTimeout()
    {
        var action = Assert.IsType<WaitSignalCutsceneActionData>(RoundTrip(new WaitSignalCutsceneActionData { Name = "answered", TimeoutSeconds = 2.5f }));

        Assert.Equal("answered", action.Name);
        Assert.Equal(2.5f, action.TimeoutSeconds);
        Assert.Empty(action.FormatErrors);
    }

    [Fact]
    public void Save_WithoutATimeout_WritesNoTimeoutKey()
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = new WaitSignalCutsceneActionData { Name = "go" } }, node);

        Assert.Null(node["root_action"]!["timeout_seconds"]);
    }

    [Theory]
    [InlineData("{\"type\":\"WaitSignal\"}", "WaitSignal.name is required.")]
    [InlineData("{\"type\":\"WaitSignal\",\"name\":\" \"}", "WaitSignal.name must be a non-empty string")]
    [InlineData("{\"type\":\"WaitSignal\",\"name\":3}", "WaitSignal.name must be a non-empty string")]
    [InlineData("{\"type\":\"WaitSignal\",\"name\":\"go\",\"timeout_seconds\":0}", "WaitSignal.timeout_seconds must be greater than zero, but is 0.")]
    [InlineData("{\"type\":\"WaitSignal\",\"name\":\"go\",\"timeout_seconds\":-1}", "WaitSignal.timeout_seconds must be greater than zero, but is -1.")]
    [InlineData("{\"type\":\"WaitSignal\",\"name\":\"go\",\"timeout_seconds\":\"1\"}", "WaitSignal.timeout_seconds must be a number")]
    public void Validate_RefusesAMalformedWait(string json, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse(json)));

        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_AcceptsAWaitWithOrWithoutATimeout()
    {
        Assert.Empty(ValidateAction(JObject.Parse("{\"type\":\"WaitSignal\",\"name\":\"go\"}")));
        Assert.Empty(ValidateAction(JObject.Parse("{\"type\":\"WaitSignal\",\"name\":\"go\",\"timeout_seconds\":0.5}")));
    }

    // ---- Playing on the world's clock ----

    [Fact]
    public void TheSequence_WaitsUntilTheSignal_ThenGoesOn()
    {
        var world = new World();
        var marker = new EventCutsceneActionData { Name = "after" };
        var events = Record(world);
        Play(world, new SequenceCutsceneActionData { Actions = { Wait("answered"), marker } });

        Advance(world, 5);
        Assert.Empty(events);
        Assert.True(world.CutsceneDirector.IsWaitingForSignal("answered"));
        Assert.False(world.CutsceneDirector.IsWaitingForSignal("other"));
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));

        world.CutsceneDirector.Signal("answered");
        Advance(world, 1);

        Assert.Equal(["after"], events);
        Assert.False(world.CutsceneDirector.IsWaitingForSignal("answered"));
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void ASignalSentBeforeTheWaitIsReached_IsKept_AndTheWaitEndsInTheSameUpdate()
    {
        var world = new World();
        var events = Record(world);
        Play(world, new SequenceCutsceneActionData
        {
            Actions = { new WaitCutsceneActionData { Seconds = 0.25f }, Wait("go"), new EventCutsceneActionData { Name = "after" } },
        });
        Advance(world, 1);

        world.CutsceneDirector.Signal("go");
        Advance(world, 3);

        Assert.Equal(["after"], events);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void ASignal_FromAnEventHandlerThatAnswersAtOnce_DoesNotHoldTheSequence()
    {
        var world = new World();
        var events = new List<string>();
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification notification) =>
        {
            events.Add(notification.Name);
            if (notification.Name == "ask")
            {
                world.CutsceneDirector.Signal("answered");
            }
        };
        Play(world, new SequenceCutsceneActionData
        {
            Actions = { new EventCutsceneActionData { Name = "ask" }, Wait("answered"), new EventCutsceneActionData { Name = "after" } },
        });

        Advance(world, 1);

        Assert.Equal(["ask", "after"], events);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void TwoSignals_ReleaseTwoWaits_AndOneSignalReleasesOnlyOne()
    {
        var world = new World();
        var events = Record(world);
        Play(world, new SequenceCutsceneActionData
        {
            Actions = { Wait("go"), new EventCutsceneActionData { Name = "first" }, Wait("go"), new EventCutsceneActionData { Name = "second" } },
        });
        Advance(world, 1);

        world.CutsceneDirector.Signal("go");
        Advance(world, 3);
        Assert.Equal(["first"], events);
        Assert.True(world.CutsceneDirector.IsWaitingForSignal("go"));

        world.CutsceneDirector.Signal("go");
        Advance(world, 1);
        Assert.Equal(["first", "second"], events);
    }

    [Fact]
    public void ASignalOfAnotherName_IsIgnored()
    {
        var world = new World();
        Play(world, Wait("go"));
        Advance(world, 1);

        world.CutsceneDirector.Signal("Go");
        world.CutsceneDirector.Signal("other");
        Advance(world, 3);

        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void ASignalWithoutAPlay_IsForgotten()
    {
        var world = new World();
        world.CutsceneDirector.Signal("go");

        Play(world, Wait("go"));
        Advance(world, 3);

        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void APlay_ForgetsTheSignalsOfThePreviousOne()
    {
        var world = new World();
        Play(world, Wait("never"));
        Advance(world, 1);
        world.CutsceneDirector.Signal("go");

        Play(world, Wait("go"));
        Advance(world, 3);

        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
    }

    [Fact]
    public void Stop_DuringTheWait_EndsThePlay_AndForgetsTheWait()
    {
        var world = new World();
        Play(world, Wait("go"));
        Advance(world, 2);

        world.CutsceneDirector.Stop();

        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
        Assert.False(world.CutsceneDirector.IsWaitingForSignal("go"));
        world.CutsceneDirector.Signal("go");
        Advance(world, 1);
        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
    }

    [Fact]
    public void TheTimeout_EndsTheWaitWithoutFailing_AndTheSnapshotSaysWhy()
    {
        var world = new World();
        var events = Record(world);
        Play(world, new SequenceCutsceneActionData
        {
            Actions = { Wait("go", timeoutSeconds: 0.35f), new EventCutsceneActionData { Name = "after" } },
        });

        Advance(world, 2);
        var waiting = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneActionTypes.WaitSignal, waiting.ActiveActionType);
        Assert.Equal("go", waiting.ActiveActionSignalName);
        Assert.Equal("Waiting", waiting.ActiveActionState);
        Assert.Empty(events);

        Advance(world, 4);

        Assert.Equal(["after"], events);
        var ended = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Completed, ended.State);
        Assert.Equal("TimedOut", ended.ActiveActionState);
        Assert.Equal("Timeout", ended.ActiveActionStopReason);
    }

    [Fact]
    public void TheSnapshot_SaysWhenTheSignalEndedTheWait()
    {
        var world = new World();
        Play(world, new SequenceCutsceneActionData { Actions = { Wait("go"), Wait("never") } });
        Advance(world, 1);

        world.CutsceneDirector.Signal("go");
        Advance(world, 1);

        var snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal("never", snapshot.ActiveActionSignalName);
        Assert.Equal("Waiting", snapshot.ActiveActionState);
    }

    [Fact]
    public void BranchesOfAParallel_WaitForTheirOwnSignals()
    {
        var world = new World();
        var events = Record(world);
        Play(world, new SequenceCutsceneActionData
        {
            Actions =
            {
                new ParallelCutsceneActionData
                {
                    Actions =
                    {
                        new SequenceCutsceneActionData { Actions = { Wait("left"), new EventCutsceneActionData { Name = "left done" } } },
                        new SequenceCutsceneActionData { Actions = { Wait("right"), new EventCutsceneActionData { Name = "right done" } } },
                    },
                },
                new EventCutsceneActionData { Name = "both" },
            },
        });
        Advance(world, 2);

        world.CutsceneDirector.Signal("right");
        Advance(world, 2);
        Assert.Equal(["right done"], events);

        world.CutsceneDirector.Signal("left");
        Advance(world, 3);
        Assert.Equal(["right done", "left done", "both"], events);
    }

    [Fact]
    public void Signal_RefusesABlankName()
    {
        var world = new World();

        Assert.Throws<ArgumentException>(() => world.CutsceneDirector.Signal(" "));
        Assert.Throws<ArgumentException>(() => world.CutsceneDirector.Signal(null!));
    }

    // ---- Game-driven clock ----

    [Fact]
    public void OnAGameDrivenClock_TheWaitIsAllowed_AndTheTimeoutLastsExactSteps()
    {
        var world = new World();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(10);
        var events = new List<string>();
        director.EventRaised += (in CutsceneEventNotification notification) => events.Add(notification.Name);
        director.Play(new CutsceneAsset
        {
            Name = "Manual",
            RootAction = new SequenceCutsceneActionData { Actions = { Wait("go", timeoutSeconds: 0.3f), new EventCutsceneActionData { Name = "after" } } },
        });
        Assert.Equal(CutsceneRuntimeState.Playing, director.GetDebugSnapshot().State);

        // The play starts on the first step; the delay of 0.3 s is 3 steps of 1/10 s, counted from the step after it starts.
        director.Step();
        director.Step();
        director.Step();
        Assert.Empty(events);
        director.Step();

        Assert.Equal(["after"], events);
    }

    [Fact]
    public void OnAGameDrivenClock_ASignalReleasesTheWaitAtTheNextStep()
    {
        var world = new World();
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(10);
        var events = new List<string>();
        director.EventRaised += (in CutsceneEventNotification notification) => events.Add(notification.Name);
        director.Play(new CutsceneAsset
        {
            Name = "Manual",
            RootAction = new SequenceCutsceneActionData { Actions = { Wait("go"), new EventCutsceneActionData { Name = "after" } } },
        });
        director.Step();
        director.Step();

        director.Signal("go");
        Assert.Empty(events);
        director.Step();

        Assert.Equal(["after"], events);
    }

    // ---- Helpers ----

    private static WaitSignalCutsceneActionData Wait(string name, float? timeoutSeconds = null)
        => new() { Name = name, TimeoutSeconds = timeoutSeconds };

    private static List<string> Record(World world)
    {
        var events = new List<string>();
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification notification) => events.Add(notification.Name);
        return events;
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private static void Play(World world, CutsceneActionData root)
        => world.CutsceneDirector.Play(new CutsceneAsset { Name = "Signals", RootAction = root });

    private void Advance(World world, int updates)
    {
        for (int index = 0; index < updates; index++)
        {
            world.Update(FrameTime.FromElapsedTime(Step, ++_frame));
        }
    }

    private static CutsceneActionData RoundTrip(CutsceneActionData action)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = action }, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);
        return loaded.RootAction!;
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.Validate().Messages;
    }
}
