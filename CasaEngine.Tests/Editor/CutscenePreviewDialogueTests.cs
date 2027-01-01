using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.Dialogue;
using CasaEngine.Tests.EditorServices.Cutscenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The dialogue boxes of the preview of a cutscene (ADR-0569): it reads in place of the player, on its own clock, and opens the real
/// boxes in the view it is given. Without a device: the view is a headless desktop, updated with the time the preview gives.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutscenePreviewDialogueTests : IDisposable
{
    // 20 characters at 20 per second, then the second left to read them.
    private const string Text = "abcdefghijklmnopqrst";
    private const double BarSeconds = 2.0;
    private const double Step = CutscenePreviewTransport.StepSeconds;

    private readonly CapturingLogger _log = new();
    private readonly DialogueBoxesTests.FakeUi _ui = new();
    private readonly HostedEditorGameAdapter _runtime = CutscenePreviewRandomSeedTests.CreateRuntime();
    private readonly CutscenePreviewSession _session;
    private TimeSpan _total;

    public CutscenePreviewDialogueTests()
    {
        Logs.AddLogger(_log);
        _session = new CutscenePreviewSession(_runtime) { InterfaceView = () => _ui };

        // Every step of a seek is made in one update, whatever the machine does.
        ((CutscenePreviewTransport)Field("_transport")).BudgetMilliseconds = 60_000;
        Assert.True(_session.SetNeutralWorld(), _session.Error);
    }

    public void Dispose()
    {
        _session.Dispose();
        Logs.RemoveLogger(_log);
    }

    private DialogueBoxes Boxes => _session.World!.DialogueBoxes;

    private IUIRootDriver Driver => (IUIRootDriver)Field("_dialogues");

    private static int? Typed(DialogueScreen box) => box.VisibleCharacterLimitForTests;

    // ---- the wait ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALineThatWaits_GoesOnByItself_AtTheEndOfItsBar_WithOrWithoutAView(bool hasView)
    {
        if (!hasView)
        {
            _session.InterfaceView = null;
        }

        ShowDialogueCutsceneActionData line = Line("talk", Text);
        double bar = new CutsceneDialogueTiming(static _ => null).GetBarSeconds(line)!.Value;
        Assert.Equal(BarSeconds, bar, 3);
        CutsceneAsset asset = Cutscene(line, new WaitCutsceneActionData { Seconds = 1f });

        Assert.True(_session.Play(asset), _session.Error);
        Frame();
        Assert.Equal(hasView, Boxes.Find("talk") != null);
        PlayToTheEnd();

        Assert.Equal(CutsceneRuntimeState.Completed, _session.State);
        Assert.InRange(_session.Timings.Durations[line], bar - Step, bar + 2 * Step);
        Assert.Empty(_log.Warnings);
    }

    [Theory]
    [InlineData(1.9)]
    [InlineData(2.2)]
    public void AMoveOfThePlayhead_IsWhereThePlayIsAtThatTime(double seconds)
    {
        CutsceneAsset asset = Cutscene(Line("first", Text), Line("second", Text), new WaitCutsceneActionData { Seconds = 1f });
        Assert.True(_session.Play(asset), _session.Error);
        while (_session.ElapsedSeconds < seconds - Step / 2)
        {
            Frame();
        }

        string played = Open();
        Assert.Equal(seconds < BarSeconds ? "first" : "first second", played);

        // From the end of the play, then from where it already is.
        PlayToTheEnd();
        Assert.True(_session.Seek(asset, seconds), _session.Error);
        Frame();
        Assert.Equal(played, Open());
        Assert.True(_session.Seek(asset, seconds + Step), _session.Error);
        Frame();
        Assert.True(_session.Seek(asset, seconds), _session.Error);
        Frame();
        Assert.Equal(played, Open());
    }

    [Fact]
    public void AfterAMoveOfThePlayhead_TheOpenLinesAreWhole_AndThePlayTypesTheNextOnes()
    {
        CutsceneAsset asset = Cutscene(Line("first", Text), Line("second", Text));

        Assert.True(_session.Seek(asset, 0.3), _session.Error);
        Frame();
        DialogueScreen first = Boxes.Find("first");
        Assert.False(first.IsRevealing);
        Assert.False(first.IsOpening);
        Assert.Null(Typed(first));

        _session.Resume();
        while (Boxes.Find("second") == null)
        {
            Assert.True(_session.IsPlaying);
            Frame();
        }

        Frames(6);
        Assert.InRange(Typed(Boxes.Find("second"))!.Value, 1, Text.Length - 1);
    }

    [Fact]
    public void TheFirstInstant_ShowsItsLinesWhole()
    {
        Assert.True(_session.Seek(Cutscene(Line("first", Text)), 0), _session.Error);
        Frame();

        Assert.False(Boxes.Find("first").IsRevealing);
    }

    // ---- the clock ----

    [Fact]
    public void TheTyping_StopsInPause_AndFollowsTheSpeed()
    {
        CutsceneAsset asset = Cutscene(Line("talk", new string('a', 200)));

        Assert.True(_session.Play(asset), _session.Error);
        Frames(30);
        int normal = Typed(Boxes.Find("talk"))!.Value;
        Assert.InRange(normal, 9, 11);

        _session.Pause();
        Frames(60);
        Assert.Equal(normal, Typed(Boxes.Find("talk")));

        // One frame of the timeline at a time.
        _session.StepFrames(6);
        Frame();
        int stepped = Typed(Boxes.Find("talk"))!.Value;
        Assert.InRange(stepped, normal + 1, normal + 3);

        Assert.True(_session.TrySetSpeed(2f));
        _session.Resume();
        Frames(30);
        Assert.InRange(Typed(Boxes.Find("talk"))!.Value, stepped + 19, stepped + 21);

        Assert.True(_session.TrySetSpeed(0.5f));
        int fast = Typed(Boxes.Find("talk"))!.Value;
        Frames(30);
        Assert.InRange(Typed(Boxes.Find("talk"))!.Value, fast + 4, fast + 6);
    }

    // ---- the view ----

    [Fact]
    public void TheDesignResolution_IsTheOneOfTheWorldInTheGame()
    {
        VirtualResolutionSettings project = new() { Width = 320, Height = 180, ScaleUI = true };
        var dialogues = new CutscenePreviewDialogues(static () => null, () => project);
        IUIRootDriver driver = dialogues;

        dialogues.Attach(new World());
        Assert.Equal(new Point(320, 180), driver.DesignResolution);
        dialogues.Attach(new World { VirtualResolution = new VirtualResolutionSettings { Width = 640, Height = 480 } });
        Assert.Equal(new Point(640, 480), driver.DesignResolution);
        dialogues.Attach(new World { UsesWindowResolution = true });
        Assert.Null(driver.DesignResolution);

        // A project edited while the document is open.
        dialogues.Attach(new World());
        project = new VirtualResolutionSettings { Width = 320, Height = 180, ScaleUI = false };
        Assert.Null(driver.DesignResolution);
        project = null;
        Assert.Null(driver.DesignResolution);
    }

    [Fact]
    public void ABoxOfThePreview_TakesNoKeyOfTheEditor()
    {
        Assert.True(_session.Play(Cutscene(Line("talk", Text))), _session.Error);
        Frames(3);

        DialogueScreen box = Boxes.Find("talk");
        Assert.False(box.AcceptsInput);
        Assert.False(_ui.IsKeyboardCaptured);
        Assert.False(_ui.HasModalInput);
        Assert.Null(_ui.Stack.SubmitScreen);
        int typed = Typed(box)!.Value;
        foreach (Keys key in new[] { Keys.Enter, Keys.Space, Keys.Escape })
        {
            _ui.Frame(new KeyboardState(key));
            _ui.Frame(default);
        }

        Assert.Same(box, Boxes.Find("talk"));
        Assert.True(box.IsRevealing);
        Assert.InRange(Typed(box)!.Value, typed, typed + 4);
    }

    // ---- the draws ----

    [Fact]
    public void ABranchDrawnAtRandom_OpensTheSameBox_AfterAMoveOfThePlayhead()
    {
        var choice = new RandomChoiceCutsceneActionData();
        for (int index = 0; index < 8; index++)
        {
            choice.Actions.Add(Line($"box{index}", Text));
        }

        var asset = new CutsceneAsset { RootAction = choice };
        var drawn = new HashSet<string>();
        for (int launch = 0; launch < 12; launch++)
        {
            Assert.True(_session.Restart(asset), _session.Error);
            Frames(2);
            string played = Open();
            drawn.Add(played);
            Assert.True(_session.Seek(asset, 1.0), _session.Error);
            Frame();
            Assert.Equal(played, Open());
            Assert.True(_session.Seek(asset, 0.2), _session.Error);
            Frame();
            Assert.Equal(played, Open());
        }

        Assert.True(drawn.Count > 1, string.Join(", ", drawn));
    }

    // ---- the end ----

    [Fact]
    public void Stop_ClosesTheBoxes_AtOnce()
    {
        Assert.True(_session.Play(Cutscene(Line("talk", Text))), _session.Error);
        Frames(3);
        Assert.Single(_ui.Stack.Screens);

        _session.Stop();
        Assert.Empty(_ui.Stack.Screens);
        Assert.Equal(string.Empty, Open());
    }

    [Theory]
    [InlineData("document")]
    [InlineData("world")]
    [InlineData("play")]
    public void TheEndOfTheWorldOfThePreview_TakesTheBoxesOff(string reason)
    {
        CutsceneAsset asset = Cutscene(Line("talk", Text));
        Assert.True(_session.Play(asset), _session.Error);
        Frames(3);
        IUIScreen box = Assert.Single(_ui.Stack.Screens);

        switch (reason)
        {
            case "document":
                _session.Dispose();
                break;
            case "world":
                _session.SetNeutralWorld();
                break;
            default:
                Assert.True(_session.Play(asset), _session.Error);
                break;
        }

        Assert.DoesNotContain(box, _ui.Stack.Screens);
        Assert.Equal(TimeSpan.Zero, Driver.TakeElapsedTime());
    }

    // ---- the values ----

    [Fact]
    public void AValueWithoutAProvider_ShowsItsName()
    {
        Assert.True(_session.Seek(Cutscene(Line("talk", "Left: [value=clock/]")), 0.5), _session.Error);
        Frame();

        Assert.Contains("clock", Boxes.Find("talk").LineTextForTests);
    }

    // ---- helpers ----

    private static ShowDialogueCutsceneActionData Line(string box, string text)
        => new() { Box = box, Text = text, CharactersPerSecond = 20f };

    private static CutsceneAsset Cutscene(params CutsceneActionData[] actions)
    {
        var root = new SequenceCutsceneActionData();
        root.Actions.AddRange(actions);
        return new CutsceneAsset { RootAction = root };
    }

    private object Field(string name)
        => typeof(CutscenePreviewSession).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_session)!;

    /// <summary>The open boxes, in the order of their names.</summary>
    private string Open()
        => string.Join(" ", new[] { "first", "second", "talk" }.Concat(Enumerable.Range(0, 8).Select(index => $"box{index}"))
            .Where(name => Boxes.Find(name) != null));

    /// <summary>One frame of the editor: the steps of the preview, then the interface of its view.</summary>
    private void Frame()
    {
        _total += TimeSpan.FromSeconds(Step);
        _session.Tick(new GameTime(_total, TimeSpan.FromSeconds(Step)));
        UIRoot.RunFrame(_ui.Desktop, null, _ui.Stack, new GameTime(_total, Driver.TakeElapsedTime()));
    }

    private void Frames(int count)
    {
        for (int frame = 0; frame < count; frame++)
        {
            Frame();
        }
    }

    private void PlayToTheEnd()
    {
        for (int frame = 0; frame < 1200 && _session.IsPlaying; frame++)
        {
            Frame();
        }

        Assert.False(_session.IsPlaying);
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
