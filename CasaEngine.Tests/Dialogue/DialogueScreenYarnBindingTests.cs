using CasaEngine.Compiler.Dialogue;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

/// <summary>The dialogue box driving a Yarn dialogue through <see cref="DialogueScreenYarnBinding"/> (ADR-0446).</summary>
public sealed class DialogueScreenYarnBindingTests
{
    private const string TwoLines = """
        title: Start
        ---
        First line.
        Second line.
        ===
        """;

    private readonly MGDesktop _desktop;
    private readonly DialogueService _service = new();
    private int _closeRequests;

    public DialogueScreenYarnBindingTests()
    {
        (_desktop, _) = HeadlessUiTestHarness.NewDesktop();
    }

    [Fact]
    public void ARequestToGoOn_ShowsTheNextLine_ThenClosesTheBoxAtTheEnd()
    {
        var runner = new YarnDialogueRunner(_service);
        var screen = Open();
        using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
        runner.Start(Compile(TwoLines));
        Assert.Equal("First line.", _service.CurrentLine.Text);

        screen.HandleSubmit();
        Assert.Equal("Second line.", _service.CurrentLine.Text);
        Assert.Equal(0, _closeRequests);

        screen.HandleSubmit();
        Assert.False(runner.IsRunning);
        Assert.Equal(1, _closeRequests);
    }

    [Fact]
    public void AtTheEnd_TheBoxClosesWithItsAnimation_OnItsLastLine()
    {
        var runner = new YarnDialogueRunner(_service);
        var screen = Open();
        screen.CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.2, Scale = 0.5f, Opacity = 0f };
        using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
        runner.Start(Compile(TwoLines));
        screen.HandleSubmit();

        screen.HandleSubmit();

        Assert.False(_service.IsOpen);
        Assert.True(screen.IsClosing);
        Assert.Equal("Second line.", screen.LineTextForTests);
        Assert.Equal(0, _closeRequests);
    }

    [Fact]
    public void ABoxTheGameRemovesWhenTheDialogueEnds_IsNotClosedAgain()
    {
        var runner = new YarnDialogueRunner(_service);
        var screen = Open();
        _service.StateChanged += (_, args) =>
        {
            if (args.CurrentState == DialogueRuntimeState.Closed)
            {
                screen.Hide();
            }
        };
        using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
        runner.Start(Compile(TwoLines));
        screen.HandleSubmit();

        screen.HandleSubmit();

        Assert.False(screen.IsClosing);
        Assert.Equal(0, _closeRequests);
    }

    [Fact]
    public void WithARunnerThatIsNotRunning_ARequestClosesTheBox()
    {
        var runner = new YarnDialogueRunner(_service);
        var screen = Open();
        using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
        _service.ShowLine(new DialogueLine("Hello."));

        screen.HandleSubmit();

        Assert.Equal(1, _closeRequests);
    }

    [Fact]
    public void Disposed_TheBindingNoLongerContinues()
    {
        var runner = new YarnDialogueRunner(_service);
        var screen = Open();
        IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
        runner.Start(Compile(TwoLines));
        binding.Dispose();
        binding.Dispose();

        // No subscriber left: the request closes the box, the runner stays on its first line.
        screen.HandleSubmit();

        Assert.Equal("First line.", _service.CurrentLine.Text);
        Assert.Equal(1, _closeRequests);
    }

    [Fact]
    public void ABoxTheGameCloses_StopsItsRunner()
    {
        var runner = new YarnDialogueRunner(_service);
        var screen = Open();
        using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
        runner.Start(Compile(TwoLines));

        screen.Close();

        Assert.False(runner.IsRunning);
        Assert.False(_service.IsOpen);
    }

    [Fact]
    public void ABoxRemovedForAMoment_KeepsItsRunner_AndABoxWhoseViewIsGone_StopsIt()
    {
        var runner = new YarnDialogueRunner(_service);
        var stack = new ScreenStack(null, _desktop);
        var screen = Open();
        stack.PushBuilt(screen);
        using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
        runner.Start(Compile(TwoLines));

        stack.Remove(screen);
        Assert.True(runner.IsRunning);
        stack.PushBuilt(screen);
        screen.Show();
        Assert.Equal("First line.", screen.LineTextForTests);
        screen.HandleSubmit();
        Assert.Equal("Second line.", _service.CurrentLine.Text);

        stack.CloseView();
        Assert.Empty(stack.Screens);
        Assert.False(runner.IsRunning);
        Assert.False(_service.IsOpen);
    }

    [Fact]
    public void ARunnerGivenToAnotherBox_IsNotStoppedByTheFirstOne()
    {
        var runner = new YarnDialogueRunner(_service);
        var first = Open();
        using IDisposable firstBinding = DialogueScreenYarnBinding.ContinueWith(first, runner);
        runner.Start(Compile(TwoLines));
        var second = Open();
        using IDisposable secondBinding = DialogueScreenYarnBinding.ContinueWith(second, runner);

        first.Close();
        first.Dispose();
        Assert.True(runner.IsRunning);

        second.Close();
        Assert.False(runner.IsRunning);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADialogueStartedWhileTheBoxOfTheLastOneCloses_IsNotStopped(bool isInterrupted)
    {
        var runner = new YarnDialogueRunner(_service);
        var screen = Open();
        screen.CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.05 };
        using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
        runner.Start(Compile(TwoLines));
        if (isInterrupted)
        {
            screen.Close();
        }
        else
        {
            screen.HandleSubmit();
            screen.HandleSubmit();
        }

        Assert.True(screen.IsClosing);
        runner.Start(Compile(TwoLines));
        screen.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1)));

        Assert.Equal(1, _closeRequests);
        Assert.True(runner.IsRunning);
    }

    [Fact]
    public void ADialogueStartedByTheCloseAction_IsNotStopped()
    {
        var runner = new YarnDialogueRunner(_service);
        DialogueAsset next = Compile(TwoLines);
        var screen = Open(() => runner.Start(next));
        using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
        runner.Start(Compile(TwoLines));

        screen.Close();

        Assert.True(runner.IsRunning);
        Assert.Equal("First line.", _service.CurrentLine.Text);
    }

    [Fact]
    public void ARunnerGivenBackToItsFirstBox_StopsWithIt()
    {
        var runner = new YarnDialogueRunner(_service);
        var first = Open();
        using IDisposable firstBinding = DialogueScreenYarnBinding.ContinueWith(first, runner);
        runner.Start(Compile(TwoLines));
        IDisposable secondBinding = DialogueScreenYarnBinding.ContinueWith(Open(), runner);
        secondBinding.Dispose();

        first.Close();

        Assert.False(runner.IsRunning);
        Assert.False(_service.IsOpen);
    }

    [Fact]
    public void ARunnerWhoseSecondBoxHasClosed_StopsWithTheFirstOne()
    {
        var runner = new YarnDialogueRunner(_service);
        var first = Open();
        using IDisposable firstBinding = DialogueScreenYarnBinding.ContinueWith(first, runner);
        var second = Open();
        using IDisposable secondBinding = DialogueScreenYarnBinding.ContinueWith(second, runner);
        runner.Start(Compile(TwoLines));
        second.Close();
        Assert.False(runner.IsRunning);
        runner.Start(Compile(TwoLines));

        first.Close();

        Assert.False(runner.IsRunning);
    }

    [Theory]
    [InlineData("runner")]
    [InlineData("box")]
    [InlineData("command")]
    [InlineData("last line")]
    public void ADialogueStartedByAHandlerOfTheEnd_Lives_AndEachEndIsToldOnce(string stoppedBy)
    {
        var runner = new YarnDialogueRunner(_service);
        var screen = Open();
        using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
        int ends = 0;
        DialogueAsset next = Compile(TwoLines);
        _service.PresentationChanged += (_, e) =>
        {
            if (e.CurrentState == DialogueRuntimeState.Closed && ++ends == 1)
            {
                Assert.True(runner.Start(next));
            }
        };
        runner.AddCommandHandler("leave", _ => runner.Stop());
        runner.Start(Compile($"""
            title: Start
            ---
            Only line.
            {(stoppedBy == "command" ? "<<leave>>" : string.Empty)}
            ===
            """));

        switch (stoppedBy)
        {
            case "runner":
                runner.Stop();
                break;
            case "box":
                screen.Close();
                break;
            default:
                screen.HandleSubmit();
                Assert.Equal(0, _closeRequests);
                break;
        }

        Assert.Equal(1, ends);
        Assert.True(runner.IsRunning);
        Assert.Equal("First line.", _service.CurrentLine.Text);
        Assert.True(runner.Continue());
        Assert.Equal("Second line.", _service.CurrentLine.Text);

        runner.Stop();
        Assert.Equal(2, ends);
        Assert.False(runner.IsRunning);
    }

    [Fact]
    public void ADialogueStartedByAHandlerOfTheEnd_WinsOverTheOneBeingStarted()
    {
        var runner = new YarnDialogueRunner(_service);
        int ends = 0;
        DialogueAsset fromHandler = Compile(TwoLines);
        DialogueAsset asked = Compile("""
            title: Start
            ---
            Asked line.
            ===
            """);
        _service.PresentationChanged += (_, e) =>
        {
            if (e.CurrentState == DialogueRuntimeState.Closed && ++ends == 1)
            {
                runner.Start(fromHandler);
            }
        };
        runner.Start(Compile(TwoLines));

        Assert.False(runner.Start(asked));

        Assert.Equal(1, ends);
        Assert.True(runner.IsRunning);
        Assert.Equal("First line.", _service.CurrentLine.Text);
    }

    private DialogueScreen Open(Action onClose)
    {
        var screen = new DialogueScreen(_service, onClose);
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        screen.Show();
        return screen;
    }

    private DialogueScreen Open()
    {
        var screen = new DialogueScreen(_service, () => _closeRequests++);
        screen.BuildWindow(_desktop);
        _desktop.Windows.Add(screen.WindowForTests);
        screen.Show();
        return screen;
    }

    private static DialogueAsset Compile(string source)
    {
        YarnDialogueCompilationResult result = new YarnDialogueCompiler().CompileString(source, "binding.yarn");
        Assert.True(result.Success);
        return DialogueAsset.FromCompiledProgram("Binding", "Start", result.ProgramBytes, result.LineTexts);
    }
}
