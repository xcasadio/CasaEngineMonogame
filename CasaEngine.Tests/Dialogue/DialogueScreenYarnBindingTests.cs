using CasaEngine.Compiler.Dialogue;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

/// <summary>The dialogue box driving a Yarn dialogue through <see cref="DialogueScreenYarnBinding"/> (ADR-0364).</summary>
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
