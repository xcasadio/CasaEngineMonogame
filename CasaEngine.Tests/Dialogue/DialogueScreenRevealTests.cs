using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

/// <summary>The dialogue box types its line in characters per second (ADR-0391), on a headless desktop.</summary>
public sealed class DialogueScreenRevealTests
{
    private const string ThirtyCharacters = "abcdefghijklmnopqrstuvwxyz0123";

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly DialogueService _service = new();
    private int _elapsedMs;

    public DialogueScreenRevealTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(640, 480);
    }

    [Fact]
    public void ByDefault_TheWholeLineIsVisibleAtTheFirstFrame_AndTheRevealIsOver()
    {
        var screen = Open();
        int completed = 0;
        screen.RevealCompleted += (_, _) => completed++;

        _service.ShowLine(new DialogueLine(ThirtyCharacters, "Bob"));
        Frame(screen, 16);

        Assert.False(screen.IsRevealing);
        Assert.Null(screen.VisibleCharacterLimitForTests);
        Assert.Equal(1, completed);
    }

    [Fact]
    public void AtSixtyCharactersPerSecond_FifteenCharactersShowAfterAQuarterOfASecond_TheSpeakerFromTheStart()
    {
        var screen = Open(60f);

        _service.ShowLine(new DialogueLine(ThirtyCharacters, "Bob"));
        Assert.True(screen.IsRevealing);
        Assert.Equal(3, screen.VisibleCharacterLimitForTests);

        Advance(screen, TimeSpan.FromSeconds(0.25));

        Assert.Equal(3 + 15, screen.VisibleCharacterLimitForTests);
        Assert.True(screen.IsRevealing);
    }

    [Fact]
    public void TheCount_IsTheSameAtTheSameInstants_At60And144UpdatesPerSecond()
    {
        // 7.3 characters per second puts no character on an instant k / 12, where the frames of the two rates meet.
        const float speed = 7.3f;
        var slow = Open(speed);
        var fast = OpenOn(new DialogueService(), speed, out var fastService);
        _service.ShowLine(new DialogueLine(ThirtyCharacters));
        fastService.ShowLine(new DialogueLine(ThirtyCharacters));

        for (int instant = 1; instant <= 30; instant++)
        {
            // 1/12 s is 5 frames at 60 per second and 12 at 144.
            Steps(slow, 5, 1d / 60d);
            Steps(fast, 12, 1d / 144d);

            Assert.Equal(slow.VisibleCharacterLimitForTests, fast.VisibleCharacterLimitForTests);
            Assert.Equal(Math.Min(30, (int)(instant / 12d * speed)), slow.VisibleCharacterLimitForTests ?? 30);
        }
    }

    [Fact]
    public void TheBoxKeepsTheSizeOfTheWholeLine_WhileItIsTyped()
    {
        var screen = Open(20f);
        _service.ShowLine(new DialogueLine("A line long enough to wrap on two lines of the dialogue box, and a few words more to be sure of it."));
        Frame(screen, 16);
        int height = screen.WindowForTests.WindowHeight;
        int width = screen.WindowForTests.WindowWidth;

        screen.CompleteReveal();
        Frame(screen, 16);

        Assert.Equal(height, screen.WindowForTests.WindowHeight);
        Assert.Equal(width, screen.WindowForTests.WindowWidth);
    }

    [Fact]
    public void CompletingTheReveal_ShowsEverything_AndSignalsItOnce()
    {
        var screen = Open(20f);
        int completed = 0;
        screen.RevealCompleted += (_, _) => completed++;
        _service.ShowLine(new DialogueLine(ThirtyCharacters));
        Advance(screen, TimeSpan.FromSeconds(0.5));

        screen.CompleteReveal();
        screen.CompleteReveal();
        Advance(screen, TimeSpan.FromSeconds(5));

        Assert.False(screen.IsRevealing);
        Assert.Null(screen.VisibleCharacterLimitForTests);
        Assert.Equal(1, completed);
    }

    [Fact]
    public void TheRevealThatReachesItsEnd_IsSignalledOnce()
    {
        var screen = Open(60f);
        int completed = 0;
        screen.RevealCompleted += (_, _) => completed++;
        _service.ShowLine(new DialogueLine(ThirtyCharacters));

        Advance(screen, TimeSpan.FromSeconds(1));
        Advance(screen, TimeSpan.FromSeconds(1));

        Assert.False(screen.IsRevealing);
        Assert.Null(screen.VisibleCharacterLimitForTests);
        Assert.Equal(1, completed);
    }

    [Fact]
    public void ANewLine_StartsTheRevealAgain()
    {
        var screen = Open(60f);
        _service.ShowLine(new DialogueLine(ThirtyCharacters));
        Advance(screen, TimeSpan.FromSeconds(1));

        _service.ShowLine(new DialogueLine("Another line."));

        Assert.True(screen.IsRevealing);
        Assert.Equal(0, screen.VisibleCharacterLimitForTests);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(30f)]
    public void AnInvalidSpeed_IsRefusedBeforeTheBoxSeesIt_WhateverTheSpeedOfTheBox(float charactersPerSecond)
    {
        var screen = Open(charactersPerSecond);
        var first = new DialogueLine(ThirtyCharacters);
        _service.ShowLine(first);
        screen.CompleteReveal();

        var error = Assert.Throws<FormatException>(() => _service.ShowLine(YarnLineTextParser.Parse("[speed=0]abc[/speed]")));

        Assert.Contains("'speed'", error.Message);
        Assert.Contains("'0'", error.Message);
        Assert.Same(first, _service.CurrentLine);
        Assert.False(screen.IsRevealing);
        Assert.Null(screen.VisibleCharacterLimitForTests);
    }

    [Fact]
    public void AnInvalidLineFromAnotherPresenter_IsShownWhole_WithoutThrowing()
    {
        var presenter = new UncheckedPresenter();
        var screen = new DialogueScreen(presenter, static () => { }) { CharactersPerSecond = 30f };
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        screen.Show();
        int completed = 0;
        screen.RevealCompleted += (_, _) => completed++;

        presenter.Present(YarnLineTextParser.Parse("[speed=0]abc[/speed]"));

        Assert.False(screen.IsRevealing);
        Assert.Null(screen.VisibleCharacterLimitForTests);
        Assert.Equal(1, completed);
    }

    [Fact]
    public void APause_HoldsTheReveal()
    {
        var screen = Open(10f);
        _service.ShowLine(YarnLineTextParser.Parse("ab[pause=0.5/]cd"));

        Advance(screen, TimeSpan.FromSeconds(0.2));
        Assert.Equal(2, screen.VisibleCharacterLimitForTests);

        Advance(screen, TimeSpan.FromSeconds(0.55));
        Assert.Equal(2, screen.VisibleCharacterLimitForTests);

        Advance(screen, TimeSpan.FromSeconds(0.05));
        Assert.Equal(3, screen.VisibleCharacterLimitForTests);
    }

    [Fact]
    public void ANegativeSpeed_IsRefused()
    {
        var screen = new DialogueScreen(_service, static () => { });

        Assert.Throws<ArgumentOutOfRangeException>(() => screen.CharactersPerSecond = -1f);
        Assert.Throws<ArgumentOutOfRangeException>(() => screen.CharactersPerSecond = float.NaN);
    }

    [Fact]
    public void AnUpdateWhileTyping_AllocatesNothing()
    {
        var screen = Open(5f);
        _service.ShowLine(new DialogueLine(ThirtyCharacters));
        var frame = new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16));
        screen.Update(frame);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            screen.Update(frame);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(screen.IsRevealing);
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void APauseAtTheEnd_HoldsTheEndOfTheReveal()
    {
        var screen = Open(10f);
        int completed = 0;
        screen.RevealCompleted += (_, _) => completed++;
        _service.ShowLine(YarnLineTextParser.Parse("abc[pause=1/]"));

        Advance(screen, TimeSpan.FromSeconds(0.5));
        Assert.True(screen.IsRevealing);
        Assert.Equal(3, screen.VisibleCharacterLimitForTests);
        Assert.Equal(0, completed);

        Advance(screen, TimeSpan.FromSeconds(0.8));
        Assert.False(screen.IsRevealing);
        Assert.Equal(1, completed);
    }

    [Fact]
    public void ASpeakerWithATab_IsCountedAsTheTextBlockCountsIt()
    {
        var screen = Open(60f);

        _service.ShowLine(new DialogueLine(ThirtyCharacters, "A\tB"));

        Assert.Equal(2 + DialogueRevealSchedule.TabCharacters, screen.VisibleCharacterLimitForTests);
    }

    [Fact]
    public void ShowingTheBoxAgainOnTheSameLine_StartsTheRevealAgain_AtTheSpeedSetMeanwhile()
    {
        var screen = Open(60f);
        _service.ShowLine(new DialogueLine(ThirtyCharacters));
        Advance(screen, TimeSpan.FromSeconds(1));
        Assert.False(screen.IsRevealing);

        screen.Hide();
        screen.CharactersPerSecond = 10f;
        screen.Show();

        Assert.True(screen.IsRevealing);
        Assert.Equal(0, screen.VisibleCharacterLimitForTests);
        Advance(screen, TimeSpan.FromSeconds(0.25));
        Assert.Equal(2, screen.VisibleCharacterLimitForTests);
    }

    [Fact]
    public void ASpaceOfTheYarnLine_ReachesTheTextBlock_AsItsSpaceTag_AndTypesNoCharacter()
    {
        var screen = Open(60f);

        DialogueLine line = YarnLineTextParser.Parse("Hi[space=8/]there");
        _service.ShowLine(line);

        Assert.Equal("Hithere", line.Text);
        Assert.Equal("Hi[space=8]there", screen.LineTextForTests);
        Advance(screen, TimeSpan.FromSeconds(6.5 / 60d));
        Assert.Equal(6, screen.VisibleCharacterLimitForTests);
        Advance(screen, TimeSpan.FromSeconds(1 / 60d));
        Assert.False(screen.IsRevealing);
    }

    [Fact]
    public void ASpaceAfterABackslash_IsPutBeforeIt_SoTheBackslashDoesNotEscapeTheTag()
    {
        var screen = Open();
        var space = new DialogueMarkupAttribute("space", 2, 0, new Dictionary<string, object> { ["space"] = 12 });

        _service.ShowLine(new DialogueLine("a\\b", string.Empty, new[] { space }));

        Assert.Equal("a[space=12]\\b", screen.LineTextForTests);
    }

    [Fact]
    public void SpacesAtTheEndAndAtTheSamePlace_AreAllPassedOn_InTheirOrder()
    {
        var screen = Open();
        var attributes = new[]
        {
            new DialogueMarkupAttribute("space", 1, 0, new Dictionary<string, object> { ["space"] = 3 }),
            new DialogueMarkupAttribute("space", 1, 0, new Dictionary<string, object> { ["space"] = 4 }),
            new DialogueMarkupAttribute("space", 2, 0, new Dictionary<string, object> { ["space"] = 5 }),
        };

        _service.ShowLine(new DialogueLine("ab", "Bob", attributes));

        Assert.Equal("[b]Bob[/b]\na[space=3][space=4]b[space=5]", screen.LineTextForTests);
    }

    private DialogueScreen Open(float charactersPerSecond = 0f) => OpenOn(_service, charactersPerSecond, out _);

    private DialogueScreen OpenOn(DialogueService service, float charactersPerSecond, out DialogueService used)
    {
        used = service;
        var screen = new DialogueScreen(service, static () => { }) { CharactersPerSecond = charactersPerSecond };
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        screen.Show();
        return screen;
    }

    private void Frame(DialogueScreen screen, int milliseconds)
    {
        _elapsedMs += milliseconds;
        HeadlessUiTestHarness.AdvanceFrame(_runtime, _desktop, _elapsedMs);
        screen.Update(new GameTime(TimeSpan.FromMilliseconds(_elapsedMs), TimeSpan.FromMilliseconds(milliseconds)));
    }

    private static void Advance(DialogueScreen screen, TimeSpan elapsed)
        => screen.Update(new GameTime(TimeSpan.Zero, elapsed));

    private static void Steps(DialogueScreen screen, int count, double seconds)
    {
        for (int i = 0; i < count; i++)
        {
            Advance(screen, TimeSpan.FromSeconds(seconds));
        }
    }

    /// <summary>A presenter that shows any line, checked or not, as a game's own presenter may.</summary>
    private sealed class UncheckedPresenter : IDialoguePresenter
    {
        public DialogueRuntimeState State { get; private set; } = DialogueRuntimeState.Closed;
        public DialogueLine CurrentLine { get; private set; } = DialogueLine.Empty;
        public bool IsOpen => State != DialogueRuntimeState.Closed;
        public IReadOnlyList<string> Choices => Array.Empty<string>();
        public bool HasChoices => false;

        public event EventHandler<DialoguePresentationChangedEventArgs> PresentationChanged;

        public event EventHandler<DialogueChoiceSelectedEventArgs> ChoiceSelected { add { } remove { } }

        public void Present(DialogueLine line)
        {
            DialogueRuntimeState previous = State;
            State = DialogueRuntimeState.Open;
            CurrentLine = line;
            PresentationChanged?.Invoke(this, new DialoguePresentationChangedEventArgs(previous, State, line));
        }

        public bool ShowLine(DialogueLine line)
        {
            Present(line);
            return true;
        }

        public bool ShowChoices(IReadOnlyList<string> labels) => throw new NotSupportedException();

        public bool SelectChoice(int index) => throw new NotSupportedException();

        public bool Close() => throw new NotSupportedException();
    }
}
