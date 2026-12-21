using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The Event cutscene action: it names a moment for the game and takes no time (ADR-0302).</summary>
public sealed class EventCutsceneActionTests
{
    private const float Step = 0.1f;

    private long _frame;

    private readonly record struct Raised(string Name, string? Payload, double Seconds, long Frames);

    [Fact]
    public void SaveLoad_RoundTripsTheNameAndThePayload()
    {
        var asset = new CutsceneAsset
        {
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new EventCutsceneActionData { Name = "impact", Payload = "fire" },
                    new EventCutsceneActionData { Name = "done" },
                    new EventCutsceneActionData { Name = "empty", Payload = string.Empty },
                },
            },
        };
        var node = new JObject();

        CutsceneAssetJsonSerializer.Save(asset, node);
        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, node);

        JToken saved = node["root_action"]!["actions"]!;
        Assert.Equal("Event", saved[0]!["type"]!.ToString());
        Assert.Equal("impact", saved[0]!["name"]!.ToString());
        Assert.Equal("fire", saved[0]!["payload"]!.ToString());
        Assert.Null(saved[1]!["payload"]);
        Assert.Equal(string.Empty, saved[2]!["payload"]!.ToString());
        var actions = ((SequenceCutsceneActionData)loaded.RootAction).Actions;
        Assert.Equal(("impact", "fire"), Pair(actions[0]));
        Assert.Equal(("done", null), Pair(actions[1]));
        Assert.Equal(("empty", string.Empty), Pair(actions[2]));
        Assert.True(loaded.Validate().IsValid);
    }

    [Fact]
    public void Validate_OfAMissingOrEmptyName_IsRefused()
    {
        Assert.Equal("Event.name is required.", Assert.Single(ValidateAction(JObject.Parse("{\"type\":\"Event\"}"))).Message);
        Assert.StartsWith("Event.name must be a non-empty string", Assert.Single(ValidateAction(new JObject { ["type"] = "Event", ["name"] = JValue.CreateNull() })).Message);

        var asset = new CutsceneAsset { RootAction = new EventCutsceneActionData { Name = "  " } };
        Assert.Equal("Event.name is required.", Assert.Single(asset.Validate().Messages).Message);
    }

    [Theory]
    [InlineData("\"name\":3")]
    [InlineData("\"name\":\"\"")]
    [InlineData("\"name\":\"  \"")]
    [InlineData("\"name\":[]")]
    public void Validate_OfAMalformedName_NamesTheField(string field)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse($"{{\"type\":\"Event\",{field}}}")));

        Assert.StartsWith("Event.name must be a non-empty string", error.Message);
    }

    [Theory]
    [InlineData("\"payload\":3")]
    [InlineData("\"payload\":[]")]
    [InlineData("\"payload\":{}")]
    public void Validate_OfAMalformedPayload_NamesTheField(string field)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse($"{{\"type\":\"Event\",\"name\":\"x\",{field}}}")));

        Assert.StartsWith("Event.payload must be a string", error.Message);
    }

    [Fact]
    public void ASequenceRaisesItsEventsInOrder_AtTheClockOfEach()
    {
        var world = new World();
        List<Raised> raised = Record(world);

        Play(world, new SequenceCutsceneActionData
        {
            Actions =
            {
                new EventCutsceneActionData { Name = "first", Payload = "a" },
                new WaitCutsceneActionData { Seconds = 0.5f },
                new EventCutsceneActionData { Name = "second" },
                new EventCutsceneActionData { Name = "third", Payload = "c" },
            },
        });
        Advance(world, 12);

        Assert.Equal(["first", "second", "third"], raised.Select(item => item.Name));
        Assert.Equal(["a", null, "c"], raised.Select(item => item.Payload));
        Assert.Equal(new Raised("first", "a", 0d, 0), raised[0]);
        Assert.InRange(raised[1].Seconds, 0.49, 0.61);
        Assert.InRange(raised[1].Frames, 5, 6);
        Assert.Equal(raised[1].Seconds, raised[2].Seconds);
        Assert.Equal(raised[1].Frames, raised[2].Frames);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AnEventUnderAt_IsRaisedAtTheTimeOfThe_At()
    {
        var world = new World();
        List<Raised> raised = Record(world);

        Play(world, new ParallelCutsceneActionData
        {
            Actions =
            {
                new AtCutsceneActionData { Seconds = 0.6f, Actions = { new EventCutsceneActionData { Name = "late" } } },
                new AtCutsceneActionData { Seconds = 0.2f, Actions = { new EventCutsceneActionData { Name = "early" } } },
            },
        });
        Advance(world, 12);

        Assert.Equal(["early", "late"], raised.Select(item => item.Name));
        Assert.InRange(raised[0].Seconds, 0.19, 0.31);
        Assert.InRange(raised[1].Seconds, 0.59, 0.71);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AnEventInARepeat_IsRaisedOnEveryLap()
    {
        var world = new World();
        List<Raised> raised = Record(world);

        Play(world, new RepeatCutsceneActionData
        {
            Count = 3,
            Actions = { new EventCutsceneActionData { Name = "lap" }, new WaitCutsceneActionData { Seconds = 0.2f } },
        });
        Advance(world, 20);

        Assert.Equal(3, raised.Count);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AnEventTakesNoTime_TheNextActionRunsInTheSameUpdate()
    {
        var world = new World();
        Entity hero = AddSprite(world, "Hero");
        List<Raised> raised = Record(world);

        Play(world, new SequenceCutsceneActionData
        {
            Actions = { new EventCutsceneActionData { Name = "go" }, new HideSpriteCutsceneActionData { EntityName = "Hero" } },
        });
        Advance(world, 1);

        Assert.Single(raised);
        Assert.False(hero.IsVisible);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AnEvent_AlsoRaisesTheStartAndEndNotifications()
    {
        var world = new World();
        var kinds = new List<string>();
        world.CutsceneDirector.ActionStarted += (in CutsceneActionNotification n) => kinds.Add("start:" + n.Action.Type);
        world.CutsceneDirector.ActionEnded += (in CutsceneActionNotification n) => kinds.Add("end:" + n.Action.Type);
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification n) => kinds.Add("event:" + n.Name);

        Play(world, new EventCutsceneActionData { Name = "go" });
        Advance(world, 2);

        Assert.Equal(["start:Event", "event:go", "end:Event"], kinds);
    }

    [Fact]
    public void TheNotification_CarriesTheActionOfTheAsset()
    {
        var world = new World();
        var action = new EventCutsceneActionData { Name = "go", Payload = "x" };
        EventCutsceneActionData? seen = null;
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification n) => seen = n.Action;

        Play(world, action);
        Advance(world, 1);

        Assert.Same(action, seen);
    }

    [Fact]
    public void WithoutASubscriber_TheEventIsSkippedAndThePlayCompletes()
    {
        var world = new World();

        Play(world, new SequenceCutsceneActionData { Actions = { new EventCutsceneActionData { Name = "go" } } });
        Advance(world, 2);

        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AStoppedPlay_RaisesNoMoreEvents()
    {
        var world = new World();
        List<Raised> raised = Record(world);
        Play(world, new SequenceCutsceneActionData
        {
            Actions = { new WaitCutsceneActionData { Seconds = 0.5f }, new EventCutsceneActionData { Name = "late" } },
        });
        Advance(world, 2);

        world.CutsceneDirector.Stop();
        Advance(world, 10);

        Assert.Empty(raised);
        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
    }

    [Fact]
    public void AReplacedPlay_RaisesNoMoreEvents_AndTheNewPlayRaisesItsOwn()
    {
        var world = new World();
        List<Raised> raised = Record(world);
        Play(world, new SequenceCutsceneActionData
        {
            Actions = { new WaitCutsceneActionData { Seconds = 0.5f }, new EventCutsceneActionData { Name = "old" } },
        });
        Advance(world, 2);

        Play(world, new SequenceCutsceneActionData
        {
            Actions = { new WaitCutsceneActionData { Seconds = 0.8f }, new EventCutsceneActionData { Name = "new" } },
        });
        Advance(world, 15);

        Assert.Equal(["new"], raised.Select(item => item.Name));
    }

    [Fact]
    public void AFailedPlay_RaisesNoMoreEvents()
    {
        var world = new World();
        List<Raised> raised = Record(world);

        Play(world, new SequenceCutsceneActionData
        {
            Actions = { new HideSpriteCutsceneActionData { EntityName = "Ghost" }, new EventCutsceneActionData { Name = "never" } },
        });
        Advance(world, 5);

        Assert.Empty(raised);
        Assert.Equal(CutsceneRuntimeState.Failed, State(world));
    }

    [Fact]
    public void AnInvalidEvent_StartsNothing()
    {
        var world = new World();
        List<Raised> raised = Record(world);

        Play(world, new SequenceCutsceneActionData { Actions = { new EventCutsceneActionData { Name = null } } });
        Advance(world, 3);

        Assert.Empty(raised);
        Assert.Equal(CutsceneRuntimeState.Invalid, State(world));
    }

    [Fact]
    public void AHandlerThatStopsTheDirector_EndsThePlay_WithNothingMoreRun()
    {
        var world = new World();
        Entity hero = AddSprite(world, "Hero");
        var log = new List<string>();
        var endedStates = new List<CutsceneRuntimeState>();
        world.CutsceneDirector.Ended += (_, args) => endedStates.Add(args.State);
        world.CutsceneDirector.ActionEnded += (in CutsceneActionNotification n) => log.Add("end:" + n.Action.Type);
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification n) =>
        {
            log.Add("event:" + n.Name);
            world.CutsceneDirector.Stop();
        };

        Play(world, new SequenceCutsceneActionData
        {
            Actions =
            {
                new EventCutsceneActionData { Name = "stop-here" },
                new EventCutsceneActionData { Name = "never" },
                new HideSpriteCutsceneActionData { EntityName = "Hero" },
            },
        });
        Advance(world, 5);

        Assert.Equal(["event:stop-here"], log);
        Assert.True(hero.IsVisible);
        Assert.Equal([CutsceneRuntimeState.Stopped], endedStates);
        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
    }

    [Fact]
    public void AHandlerThatStopsTheDirector_InAParallelBranch_StopsTheOtherBranchesToo()
    {
        var world = new World();
        Entity hero = AddSprite(world, "Hero");
        var names = new List<string>();
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification n) =>
        {
            names.Add(n.Name);
            if (n.Name == "stop-here")
            {
                world.CutsceneDirector.Stop();
            }
        };

        Play(world, new ParallelCutsceneActionData
        {
            Actions =
            {
                new SequenceCutsceneActionData
                {
                    Actions = { new EventCutsceneActionData { Name = "stop-here" }, new HideSpriteCutsceneActionData { EntityName = "Hero" } },
                },
                new SequenceCutsceneActionData
                {
                    Actions = { new WaitCutsceneActionData { Seconds = 0.2f }, new EventCutsceneActionData { Name = "other" } },
                },
            },
        });
        Advance(world, 10);

        Assert.Equal(["stop-here"], names);
        Assert.True(hero.IsVisible);
        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
    }

    [Fact]
    public void AHandlerThatPlaysAgain_LeavesTheNewPlayStanding_LikeAnEndedHandler()
    {
        var world = new World();
        Entity hero = AddSprite(world, "Hero");
        var raised = new List<Raised>();
        var ended = new List<CutsceneRuntimeState>();
        var secondAsset = new CutsceneAsset
        {
            Name = "Second",
            RootAction = new SequenceCutsceneActionData
            {
                Actions = { new EventCutsceneActionData { Name = "second" }, new WaitCutsceneActionData { Seconds = 0.3f } },
            },
        };
        bool replayed = false;
        world.CutsceneDirector.Ended += (_, args) => ended.Add(args.State);
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification n) =>
        {
            raised.Add(new Raised(n.Name, n.Payload, n.ElapsedSeconds, n.ElapsedFrames));
            if (n.Name == "first" && !replayed)
            {
                replayed = true;
                world.CutsceneDirector.Play(secondAsset);
            }
        };

        Play(world, new SequenceCutsceneActionData
        {
            Actions =
            {
                new WaitCutsceneActionData { Seconds = 0.3f },
                new EventCutsceneActionData { Name = "first" },
                new EventCutsceneActionData { Name = "after" },
                new HideSpriteCutsceneActionData { EntityName = "Hero" },
            },
        });
        Advance(world, 4);

        // The replaced play ended once, as Stopped, and ran nothing after the handler.
        Assert.Equal(["first"], raised.Select(item => item.Name));
        Assert.True(hero.IsVisible);
        Assert.Equal([CutsceneRuntimeState.Stopped], ended);
        Assert.Equal(CutsceneRuntimeState.Playing, State(world));
        Assert.Equal("Second", world.CutsceneDirector.GetDebugSnapshot().AssetName);

        Advance(world, 10);

        // The new play started with its clock at zero, raised its own event, and ended normally.
        Assert.Equal(["first", "second"], raised.Select(item => item.Name));
        Assert.Equal(0d, raised[1].Seconds);
        Assert.Equal(0, raised[1].Frames);
        Assert.True(hero.IsVisible);
        Assert.Equal([CutsceneRuntimeState.Stopped, CutsceneRuntimeState.Completed], ended);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AHandlerThatPlaysTheSameAssetAgain_RestartsItOnce_WithItsClockAtZero()
    {
        var world = new World();
        var asset = new CutsceneAsset
        {
            Name = "Loop",
            RootAction = new SequenceCutsceneActionData
            {
                Actions = { new EventCutsceneActionData { Name = "go" }, new WaitCutsceneActionData { Seconds = 0.2f } },
            },
        };
        var raised = new List<Raised>();
        int ended = 0;
        world.CutsceneDirector.Ended += (_, _) => ended++;
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification n) =>
        {
            raised.Add(new Raised(n.Name, n.Payload, n.ElapsedSeconds, n.ElapsedFrames));
            if (raised.Count == 1)
            {
                world.CutsceneDirector.Play(asset);
            }
        };

        world.CutsceneDirector.Play(asset);
        Advance(world, 10);

        Assert.Equal(2, raised.Count);
        Assert.Equal(0d, raised[0].Seconds);
        Assert.Equal(0d, raised[1].Seconds);
        Assert.Equal(2, ended);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AThrowingHandler_DoesNotInterruptThePlay_AndTheOtherEventsAreStillRaised()
    {
        var world = new World();
        Entity hero = AddSprite(world, "Hero");
        var names = new List<string>();
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification n) =>
        {
            names.Add(n.Name);
            if (n.Name == "first")
            {
                throw new InvalidOperationException("handler failure");
            }
        };

        Play(world, new SequenceCutsceneActionData
        {
            Actions =
            {
                new EventCutsceneActionData { Name = "first" },
                new EventCutsceneActionData { Name = "second" },
                new HideSpriteCutsceneActionData { EntityName = "Hero" },
            },
        });
        Advance(world, 3);

        Assert.Equal(["first", "second"], names);
        Assert.False(hero.IsVisible);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AHandlerThatStops_AnEventInsideRepeatOrAt_LeavesNothingRunning()
    {
        var world = new World();
        int count = 0;
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification n) =>
        {
            count++;
            world.CutsceneDirector.Stop();
        };

        Play(world, new RepeatCutsceneActionData
        {
            Count = 0,
            Actions =
            {
                new AtCutsceneActionData { Seconds = 0.1f, Actions = { new EventCutsceneActionData { Name = "tick" } } },
            },
        });
        Advance(world, 10);

        Assert.Equal(1, count);
        Assert.False(world.CutsceneDirector.IsPlaying);
        Assert.Equal(CutsceneRuntimeState.Stopped, State(world));
    }

    [Fact]
    public void TheEditor_CreatesTheAction_UnderFlow_WithTwoEditableTextProperties_AndASummary()
    {
        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == CutsceneActionTypes.Event && kind.Category == CutsceneActionCatalog.FlowCategory);
        var action = Assert.IsType<EventCutsceneActionData>(CutsceneActionCatalog.Create(CutsceneActionTypes.Event));
        var properties = CutsceneActionPropertyEditor.GetProperties(action);
        Assert.Equal(["name", "payload"], properties.Select(property => property.Key));
        Assert.All(properties, property => Assert.Equal(typeof(string), property.ValueType));
        Assert.False(CutsceneActionPropertyEditor.IsExempt(action));

        CutsceneActionPropertyEditor.FindProperty(action, "name")!.SetValue(action, "impact");
        CutsceneActionPropertyEditor.FindProperty(action, "payload")!.SetValue(action, "fire");

        Assert.Equal(("impact", "fire"), (action.Name, action.Payload));
        Assert.Equal("Event  impact", CutsceneActionSummary.Describe(action));
        Assert.Same(action.FormatErrors, CutsceneActionPropertyEditor.GetFormatErrors(action));
    }

    private static (string?, string?) Pair(CutsceneActionData action)
    {
        var data = Assert.IsType<EventCutsceneActionData>(action);
        return (data.Name, data.Payload);
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.Validate().Messages;
    }

    private static List<Raised> Record(World world)
    {
        var raised = new List<Raised>();
        world.CutsceneDirector.EventRaised += (in CutsceneEventNotification n) =>
            raised.Add(new Raised(n.Name, n.Payload, n.ElapsedSeconds, n.ElapsedFrames));
        return raised;
    }

    private static Entity AddSprite(World world, string name)
    {
        var entity = new Entity { Name = name, RootComponent = new StaticSpriteComponent() };
        world.Entities.Add(entity);
        return entity;
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private static void Play(World world, CutsceneActionData root)
        => world.CutsceneDirector.Play(new CutsceneAsset { Name = "Events", RootAction = root });

    private void Advance(World world, int updates)
    {
        for (int index = 0; index < updates; index++)
        {
            world.Update(FrameTime.FromElapsedTime(Step, ++_frame));
        }
    }
}
