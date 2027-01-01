using CasaEngine.Core.Logging;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Input;
using CasaEngine.EditorServices.Dialogue;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Dialogue;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// <c>ShowDialogue</c> and <c>CloseDialogue</c> while they play (ADR-0569), in a headless game: real worlds, views and boxes, on the clock
/// of the world and on one the game advances.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DialogueCutsceneActionTests : IDisposable
{
    private readonly HeadlessGameRig _rig = new();
    private readonly CapturingLogger _log = new();
    private readonly World _world;
    private readonly List<string> _events = [];
    private readonly List<CutsceneRuntimeState> _ends = [];

    public DialogueCutsceneActionTests()
    {
        _rig.Manager.ViewManager.ViewAdded += static view => view.UIView = new DialogueBoxesTests.FakeUi();
        _rig.Manager.ViewManager.ViewRemoved += static view => view.UIView?.Dispose();
        SetInputMapping(new ButtonsMapping { Name = "ui" });
        Logs.AddLogger(_log);
        _world = Install("First");
        Listen(_world.CutsceneDirector);
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        Logs.RemoveLogger(_log);
    }

    private DialogueBoxesTests.FakeUi Ui => (DialogueBoxesTests.FakeUi)_rig.Manager.ViewManager.ActiveView.UIView;

    private DialogueBoxes Boxes => _world.DialogueBoxes;

    // ---- the wait ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALineThatWaits_ShowsWhole_ThenEndsTheAction_AndLeavesTheBoxOpen(bool isManualClock)
    {
        var (director, step) = Clock(isManualClock);
        ShowDialogueCutsceneActionData show = Show("left", "Guide: A long line.");
        show.CharactersPerSecond = 10f;
        director.Play(Asset(show, Event("next"), new WaitCutsceneActionData { Seconds = 100f }));
        step(3);
        DialogueScreen box = Boxes.Find("left");
        Assert.True(box.AcceptsInput);
        Assert.True(box.BlocksPlayer);
        Assert.True(box.IsRevealing);

        Assert.True(box.HandleSubmit());
        step(3);
        Assert.False(box.IsRevealing);
        Assert.Empty(_events);

        Assert.True(box.HandleSubmit());
        Assert.False(box.AcceptsInput);
        step(2);
        Assert.Equal(["next"], _events);
        Assert.Same(box, Boxes.Find("left"));
        Assert.True(box.BlocksPlayer);

        // The box takes no key any more, whatever the player presses.
        box.HandleSubmit();
        step(1);
        Assert.Equal(["next"], _events);
        Assert.True(director.IsPlaying);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALineThatDoesNotWait_EndsAtOnce_AndTheEndOfThePlayClosesItsBox(bool isManualClock)
    {
        var (director, step) = Clock(isManualClock);
        ShowDialogueCutsceneActionData show = Show("left", "Come.", acceptsInput: false);
        show.BlocksPlayer = false;
        (show.X, show.Y, show.Width, show.Height) = (8, 9, 140, 100);
        director.Play(Asset(show, Event("next"), new WaitCutsceneActionData { Seconds = 0.1f }));
        step(1);

        Assert.Equal(["next"], _events);
        DialogueScreen box = Boxes.Find("left");
        Assert.Equal(new Rectangle(8, 9, 140, 100), box.Placement);
        Assert.False(box.AcceptsInput);
        Assert.False(box.BlocksPlayer);

        step(12);
        Assert.Equal([CutsceneRuntimeState.Completed], _ends);
        Assert.Null(Boxes.Find("left"));
        Assert.Empty(Ui.Stack.Screens);
    }

    [Fact]
    public void TwoBoxesOfAParallel_TakeOnePressEach_AndACountdownGoesOn()
    {
        _world.DialogueBoxes.Values.Set("clock", 61);
        Play(Parallel(
            Show("clock", "[value=clock format=time/]", acceptsInput: false),
            Sequence(Show("left", "First."), Event("left read")),
            Sequence(Show("right", "Second."), Event("right read"))), Event("both"));
        Step(3);
        Assert.Equal(3, Ui.Stack.Screens.Count);

        _world.DialogueBoxes.Values.Set("clock", 60);
        Press();
        Assert.Contains("01:00", Boxes.Find("clock").LineTextForTests);
        Assert.Equal(["right read"], _events);
        Press();
        Assert.Equal(["right read", "left read", "both"], _events);
    }

    [Fact]
    public void TheNextLineOfABox_TakesNothingFromTheOneBefore()
    {
        ShowDialogueCutsceneActionData first = Show("left", "First.");
        first.CharactersPerSecond = 5f;
        (first.X, first.Y, first.Width, first.Height) = (8, 9, 140, 100);
        Play(first, Show("left", "Second."), Event("end"));
        Step(2);
        DialogueScreen box = Boxes.Find("left");

        Press();
        Press();

        Assert.Same(box, Boxes.Find("left"));
        Assert.Equal("Second.", box.LineTextForTests);
        Assert.False(box.IsRevealing);
        Assert.Null(box.Placement);
        Assert.True(box.AcceptsInput);
        Assert.Empty(_events);
        Press();
        Assert.Equal(["end"], _events);
    }

    [Fact]
    public void WithoutItsOwnSpeedOrPlace_ALineTakesTheOnesOfTheWorld()
    {
        Boxes.DefaultOptions = new DialogueBoxOptions { CharactersPerSecond = 12f, Placement = new Rectangle(1, 2, 200, 90) };
        ShowDialogueCutsceneActionData own = Show("right", "Line.", acceptsInput: false);
        own.CharactersPerSecond = 0f;
        Play(Show("left", "Line.", acceptsInput: false), own, new WaitCutsceneActionData { Seconds = 1f });
        Step(1);

        Assert.Equal(12f, Boxes.Find("left").CharactersPerSecond);
        Assert.Equal(new Rectangle(1, 2, 200, 90), Boxes.Find("left").Placement);
        Assert.Equal(0f, Boxes.Find("right").CharactersPerSecond);
    }

    [Theory]
    [InlineData("closed")]
    [InlineData("closing")]
    [InlineData("taken off its view")]
    [InlineData("another line of the game")]
    public void ALineThatIsNoLongerShown_EndsItsAction(string reason)
    {
        if (reason == "closing")
        {
            Boxes.DefaultOptions = new DialogueBoxOptions { CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 5 } };
        }

        Play(Show("left", "Line."), Event("next"), new WaitCutsceneActionData { Seconds = 100f });
        Step(3);
        Assert.Empty(_events);

        switch (reason)
        {
            case "taken off its view":
                Ui.RemoveScreen(Boxes.Find("left"));
                break;
            case "another line of the game":
                Boxes.Show("left", "Not of the cutscene.");
                break;
            default:
                Boxes.Close("left");
                break;
        }

        Step(2);
        Assert.Equal(["next"], _events);
        Assert.True(_world.CutsceneDirector.IsPlaying);
    }

    [Fact]
    public void ALineThatAnotherBranchReplaces_EndsItsAction_AndTheNewOneKeepsTheKeys()
    {
        Play(Parallel(
            Sequence(Show("left", "First."), Event("first over")),
            Sequence(new WaitCutsceneActionData { Seconds = 0.1f }, Show("left", "Second."), Event("second over"))));
        Step(10);

        Assert.Equal(["first over"], _events);
        Assert.True(Boxes.Find("left").AcceptsInput);
        Press();
        Assert.Equal(["first over", "second over"], _events);
    }

    [Fact]
    public void AWorldThatSleepsDuringTheWait_GoesOnWithoutTheBox_WhenItResumes()
    {
        Play(Show("left", "Line."), Event("next"));
        Step(3);

        _world.Sleep();
        World other = Install("Other");
        _rig.UpdateWorld();
        Assert.Empty(_events);
        Assert.Empty(Ui.Stack.Screens);

        _rig.Manager.ResumeWorld(_world);
        Step(4);
        Assert.Equal(["next"], _events);
        Assert.Equal([CutsceneRuntimeState.Completed], _ends);
        other.Clear();
    }

    // ---- without a UI input mapping, or without a view ----

    [Fact]
    public void WithoutAUIInputMapping_ALineThatWaits_FailsThePlay_AndOneThatDoesNotIsShown()
    {
        SetInputMapping(null);
        Play(Show("left", "Line.", acceptsInput: false), Event("shown"), Show("right", "Line."), Event("never"));
        Step(2);

        Assert.Equal(["shown"], _events);
        Assert.Equal([CutsceneRuntimeState.Failed], _ends);
        Assert.Contains("ShowDialogue: the box 'right' waits for the player, but the project has no UIInputMapping", Failure);
        Assert.Null(Boxes.Find("left"));
        Assert.Null(Boxes.Find("right"));
    }

    [Fact]
    public void WithoutAView_NothingWaits()
    {
        _rig.Manager.ViewManager.Clear();
        Play(Show("left", "Line."), Event("next"));
        Step(3);

        Assert.Equal(["next"], _events);
        Assert.Contains(_log.Warnings, warning => warning.Contains("'left' is not shown", StringComparison.Ordinal));
    }

    // ---- the boxes of a play ----

    [Theory]
    [InlineData("stop")]
    [InlineData("failure")]
    [InlineData("other play")]
    [InlineData("end")]
    public void TheEndOfAPlay_ClosesItsBoxes_AndThemAlone(string reason)
    {
        DialogueScreen script = Boxes.Show("script", "Mine.");
        CutsceneActionData last = reason switch
        {
            "failure" => new SequenceCutsceneActionData { Actions = { new WaitCutsceneActionData { Seconds = 0.2f }, new SetVisibleCutsceneActionData { EntityName = "nobody", Visible = false } } },
            "end" => new WaitCutsceneActionData { Seconds = 0.2f },
            _ => Show("right", "Line."),
        };
        Play(Show("left", "Line.", acceptsInput: false), last);
        Step(2);
        Assert.NotNull(Boxes.Find("left"));

        if (reason == "stop")
        {
            _world.CutsceneDirector.Stop();
        }
        else if (reason == "other play")
        {
            Play(new WaitCutsceneActionData { Seconds = 100f });
        }

        Step(20);
        Assert.Equal(
            reason switch { "failure" => CutsceneRuntimeState.Failed, "end" => CutsceneRuntimeState.Completed, _ => CutsceneRuntimeState.Stopped },
            Assert.Single(_ends));
        Assert.Same(script, Assert.Single(Ui.Stack.Screens));
        Assert.True(script.AcceptsInput);
    }

    [Fact]
    public void AFailureElsewhere_EndsTheWait_AndClosesTheBox()
    {
        Play(Parallel(Show("left", "Line."), Sequence(new WaitCutsceneActionData { Seconds = 0.1f }, Show(" x", "Line.", acceptsInput: false), CloseOf("script"))));
        Boxes.Show("script", "Mine.");
        Step(12);

        Assert.Equal([CutsceneRuntimeState.Failed], _ends);
        Assert.Contains("CloseDialogue: the box 'script' is open and was not opened by this play.", Failure);
        Assert.Same(Boxes.Find("script"), Assert.Single(Ui.Stack.Screens));
    }

    [Fact]
    public void ExitOnInput_StopsThePlay_AndClosesItsBoxes()
    {
        var keyboard = new KeyboardManager();
        var skip = new InputMapping { Name = "Skip", ButtonBehavior = ButtonBehaviors.DigitalInput, AlternativeKeyButton = new KeyButton(), KeyButton = new KeyButton(Keys.Enter) };
        CutsceneDirector director = _world.CutsceneDirector;
        director.ExitOnInputResolver = _ => (
            new CutsceneInputWatch(director, [skip], keyboard, new MouseManager(), new GamePadManager(), Asset(Event("skipped"))), null);
        Play(new ExitOnInputCutsceneActionData { Mapping = "m", Inputs = { "Skip" }, NextCutscene = "next" }, Show("left", "Line."), Event("never"));
        keyboard.Update(default);
        Step(3);
        Assert.NotNull(Boxes.Find("left"));

        keyboard.Update(new KeyboardState(Keys.Enter));
        Step(4);

        Assert.Equal(["skipped"], _events);
        Assert.Equal([CutsceneRuntimeState.Stopped, CutsceneRuntimeState.Completed], _ends);
        Assert.Empty(Ui.Stack.Screens);
    }

    [Fact]
    public void AWorldThatIsCleared_ClosesTheBoxesOfItsPlay()
    {
        Play(Show("left", "Line."));
        Step(2);
        DialogueBoxesTests.FakeUi ui = Ui;

        _world.Clear();

        Assert.Empty(ui.Stack.Screens);
        Assert.Equal([CutsceneRuntimeState.Stopped], _ends);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABoxOfAScript_OrOfAnotherPlay_IsNotTaken(bool isOfAPlay)
    {
        if (isOfAPlay)
        {
            CutsceneDirector other = _world.RuntimeSystems.CreateCutsceneDirector(60);
            other.Play(Asset(Show("left", "Theirs."), new WaitCutsceneActionData { Seconds = 100f }));
            other.Step();
        }
        else
        {
            Boxes.Show("left", "Theirs.");
        }

        Play(Show("left", "Mine."));
        Step(2);

        Assert.Equal([CutsceneRuntimeState.Failed], _ends);
        Assert.Contains("ShowDialogue: the box 'left' is open and was not opened by this play.", Failure);
        Assert.Equal("Theirs.", Boxes.Find("left").LineTextForTests);
    }

    [Fact]
    public void ABoxTheGameClosedAndOpenedAgain_IsNoLongerTheOneOfThePlay()
    {
        Play(Show("left", "Line.", acceptsInput: false), new WaitCutsceneActionData { Seconds = 0.2f });
        Step(2);
        Boxes.Close("left");
        DialogueScreen script = Boxes.Show("left", "Mine.");
        Step(15);

        Assert.Equal([CutsceneRuntimeState.Completed], _ends);
        Assert.Same(script, Boxes.Find("left"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABoxTheGameOpenedAgain_IsNotTakenByTheNextActionOfThePlay(bool closes)
    {
        Play(
            Show("left", "Line.", acceptsInput: false),
            new WaitCutsceneActionData { Seconds = 0.05f },
            closes ? CloseOf("left") : Show("left", "Next.", acceptsInput: false));
        Step(1);
        Boxes.Close("left");
        DialogueScreen script = Boxes.Show("left", "Mine.");
        Step(8);

        Assert.Equal([CutsceneRuntimeState.Failed], _ends);
        Assert.Contains("the box 'left' is open and was not opened by this play.", Failure);
        Assert.Same(script, Boxes.Find("left"));
        Assert.Equal("Mine.", script.LineTextForTests);
    }

    [Fact]
    public void CloseDialogue_ClosesTheBox_AndOnlyWarnsWithoutOne()
    {
        Play(Show("left", "Line.", acceptsInput: false), CloseOf("left"), CloseOf("left"), Event("next"), Show("left", "Again."));
        Step(2);

        Assert.Equal(["next"], _events);
        Assert.Contains("CloseDialogue: no dialogue box 'left' is open.", Assert.Single(_log.Warnings));
        Assert.Equal("Again.", Assert.IsType<DialogueScreen>(Assert.Single(Ui.Stack.Screens)).LineTextForTests);
    }

    [Fact]
    public void AHandlerOfAClosedBox_CanStartTheNextPlay()
    {
        Play(Show("left", "Line.", acceptsInput: false), new WaitCutsceneActionData { Seconds = 0.05f });
        Step(1);
        Boxes.Find("left").Closed += (_, _) => Play(Show("left", "Next.", acceptsInput: false), Event("next play"), new WaitCutsceneActionData { Seconds = 100f });
        Step(8);

        Assert.Equal([CutsceneRuntimeState.Completed], _ends);
        Assert.Equal(["next play"], _events);
        Assert.True(_world.CutsceneDirector.IsPlaying);
        Assert.Equal("Next.", Boxes.Find("left").LineTextForTests);
    }

    [Fact]
    public void AHandlerOfAClosedBoxThatThrows_DoesNotKeepTheOtherBoxesOpen()
    {
        Play(Show("left", "Line.", acceptsInput: false), Show("right", "Line.", acceptsInput: false), new WaitCutsceneActionData { Seconds = 100f });
        Step(1);
        Boxes.Find("left").Closed += (_, _) => throw new InvalidOperationException("Left.");
        Boxes.Find("right").Closed += (_, _) => throw new InvalidOperationException("Right.");

        _world.CutsceneDirector.Stop();

        Assert.Empty(Ui.Stack.Screens);
        Assert.Equal([CutsceneRuntimeState.Stopped], _ends);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHandlerThatThrows_WhenCloseDialogueClosesItsBox_DoesNotEndThePlay(bool isManualClock)
    {
        var (director, step) = Clock(isManualClock);
        director.Play(Asset(
            Show("left", "Line.", acceptsInput: false),
            Show("right", "Line.", acceptsInput: false),
            new WaitCutsceneActionData { Seconds = 0.05f },
            CloseOf("left"),
            Event("next"),
            new WaitCutsceneActionData { Seconds = 0.05f }));
        step(1);
        Boxes.Find("left").Closed += (_, _) => throw new InvalidOperationException("Left.");
        step(12);

        Assert.Equal(["next"], _events);
        Assert.Equal([CutsceneRuntimeState.Completed], _ends);
        Assert.Empty(Ui.Stack.Screens);
    }

    [Theory]
    [InlineData("action")]
    [InlineData("stop")]
    [InlineData("cleared world")]
    [InlineData("other world")]
    [InlineData("interface")]
    public void AHandlerOfTheEndOfADialogueThatThrows_LeavesNoBoxBehind(string reason)
    {
        Play(
            Show("left", "Line.", acceptsInput: false),
            Show("right", "Line.", acceptsInput: false),
            new WaitCutsceneActionData { Seconds = 0.05f },
            CloseOf("left"),
            CloseOf("right"),
            new WaitCutsceneActionData { Seconds = 100f });
        Step(1);
        string[] names = reason is "action" or "stop" ? ["left", "right"] : ["left", "right", "script", "other script"];
        foreach (string name in names)
        {
            DialogueScreen box = Boxes.Find(name) ?? Boxes.Show(name, "Line.");
            box.Presenter.PresentationChanged += (_, e) =>
            {
                if (e.CurrentState == DialogueRuntimeState.Closed)
                {
                    throw new InvalidOperationException(name);
                }
            };
        }

        DialogueBoxesTests.FakeUi ui = Ui;
        MGWindow[] windows = [.. names.Select(name => Boxes.Find(name).WindowForTests)];
        switch (reason)
        {
            case "action":
                Step(8);
                Assert.True(_world.CutsceneDirector.IsPlaying);
                break;
            case "stop":
                _world.CutsceneDirector.Stop();
                break;
            case "cleared world":
                _world.Clear();
                break;
            case "other world":
                Install("Other");
                break;
            case "interface":
                ui.Dispose();
                break;
        }

        Assert.Empty(ui.Stack.Screens);
        Assert.All(names, name => Assert.Null(Boxes.Find(name)));
        Assert.All(windows, window => Assert.DoesNotContain(window, ui.Desktop.Windows));
        Assert.Equal(reason is "stop" or "cleared world" ? [CutsceneRuntimeState.Stopped] : [], _ends);
    }

    // ---- the lines of an asset ----

    [Fact]
    public void ALineOfAnAsset_IsReadFromItsFile_AndAMissingOneFailsThePlay()
    {
        string directory = Directory.CreateTempSubdirectory("dialogue-play-").FullName;
        string previous = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            _rig.Assets.RegisterAssetLoader(typeof(DialogueAsset), new CasaEngine.Framework.Assets.Loaders.DialogueAssetLoader());
            var id = Guid.NewGuid();
            var node = new JObject();
            DialogueAssetJsonWriter.Save(DialogueAsset.FromCompiledProgram("bridge", "Start", [], new Dictionary<string, string> { ["line:hurry"] = "Guide: Hurry up!" }), node);
            node["id"] = id.ToString();
            File.WriteAllText(Path.Combine(directory, "bridge.dialogue"), node.ToString());
            AssetCatalog.AddInternal(new AssetInfo(id) { Name = "bridge", FileName = "bridge.dialogue" });

            Play(
                new ShowDialogueCutsceneActionData { Box = "left", Dialogue = "bridge", Line = "line:hurry", AcceptsInput = false },
                Event("shown"),
                new WaitCutsceneActionData { Seconds = 0.1f },
                new ShowDialogueCutsceneActionData { Box = "left", Dialogue = "bridge", Line = "line:gone" });
            Step(1);
            Assert.Equal(["shown"], _events);
            Assert.Equal("Guide", Boxes.Find("left").Presenter.CurrentLine.Speaker);

            Step(10);
            Assert.Equal([CutsceneRuntimeState.Failed], _ends);
            Assert.Contains("ShowDialogue: dialogue 'bridge' has no line 'line:gone'.", Failure);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previous;
            Directory.Delete(directory, recursive: true);
        }
    }

    // ---- a host that answers in place of the player ----

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void AHostThatReads_EndsTheLineAfterItsTyping_WithoutAKeyNorAMapping(bool isManualClock, bool hasView)
    {
        SetInputMapping(null);
        if (!hasView)
        {
            _rig.Manager.ViewManager.Clear();
        }

        var (director, step) = Clock(isManualClock);
        director.EffectHost = new ReadingHost();
        double endedAt = -1d;
        director.ActionEnded += (in CutsceneActionNotification notification)
            => endedAt = notification.Action is ShowDialogueCutsceneActionData ? notification.ElapsedSeconds : endedAt;

        // 4 characters at 10 per second and a pause of 0.3 s, then 0.5 s.
        ShowDialogueCutsceneActionData show = Show("left", "Lin[pause=0.3/]e");
        show.CharactersPerSecond = 10f;
        director.Play(Asset(show, new WaitCutsceneActionData { Seconds = 100f }));
        step(1);
        Assert.Equal(hasView, Boxes.Find("left") is { AcceptsInput: false });
        step(55);
        Assert.Equal(-1d, endedAt);
        step(20);
        Assert.InRange(endedAt, 1.2 - 0.001, 1.2 + 0.0201);
        Assert.Empty(_ends);
    }

    // ---- helpers ----

    private string Failure => _world.CutsceneDirector.GetDebugSnapshot().ActiveActionStopReason;

    /// <summary>The director of the world, or one the game advances at 50 steps per second: the frames of the rig last 20 ms.</summary>
    private (CutsceneDirector Director, Action<int> Step) Clock(bool isManual)
    {
        if (!isManual)
        {
            return (_world.CutsceneDirector, Step);
        }

        CutsceneDirector director = _world.RuntimeSystems.CreateCutsceneDirector(50);
        Listen(director);
        return (director, count =>
        {
            for (int index = 0; index < count; index++)
            {
                Frame();
                director.Step();
            }
        });
    }

    private void Listen(CutsceneDirector director)
    {
        director.EventRaised += (in CutsceneEventNotification notification) => _events.Add(notification.Name);
        director.Ended += (_, e) => _ends.Add(e.State);
    }

    private void Play(params CutsceneActionData[] actions) => _world.CutsceneDirector.Play(Asset(actions));

    private void Step(int count)
    {
        for (int index = 0; index < count; index++)
        {
            Frame();
            _rig.UpdateWorld();
        }
    }

    private void Frame()
    {
        if (_rig.Manager.ViewManager.ActiveView?.UIView is DialogueBoxesTests.FakeUi ui)
        {
            ui.Frames(1);
        }
    }

    /// <summary>One press of Submit, given to the box that takes the keys, then two updates.</summary>
    private void Press()
    {
        Assert.True(Assert.IsType<DialogueScreen>(Ui.Stack.SubmitScreen).HandleSubmit());
        Step(2);
    }

    private World Install(string name)
    {
        World world = HeadlessGameRig.NewWorld(name, "Camera");
        _rig.Manager.SetWorldToLoad(world);
        _rig.UpdateWorld();
        return world;
    }

    private void SetInputMapping(ButtonsMapping mapping) => _rig.Set(typeof(CasaEngineGame), "<UIInputMapping>k__BackingField", mapping);

    private static CutsceneAsset Asset(params CutsceneActionData[] actions) => new() { Name = "Talk", RootAction = Sequence(actions) };

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static ParallelCutsceneActionData Parallel(params CutsceneActionData[] actions)
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.AddRange(actions);
        return parallel;
    }

    private static ShowDialogueCutsceneActionData Show(string box, string text, bool acceptsInput = true)
        => new() { Box = box, Text = text, AcceptsInput = acceptsInput };

    private static CloseDialogueCutsceneActionData CloseOf(string box) => new() { Box = box };

    private static EventCutsceneActionData Event(string name) => new() { Name = name };

    private sealed class ReadingHost : ICutsceneEffectHost
    {
        public AudioService Audio => null;
        public ScreenEffectService ScreenEffects => null;
        public bool AllowGameRequest(CutsceneActionData action) => false;
        public float? GetDialogueReadSeconds(ShowDialogueCutsceneActionData action) => 0.5f;
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = [];

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
