using CasaEngine.Compiler.Dialogue;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Tests.ContentBrowser;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

[Collection(ProjectEnvironmentCollection.Name)]
public sealed class YarnDialogueRunnerTests
{
    [Fact]
    public void Start_ShowsFirstYarnLine()
    {
        DialogueAsset asset = CreateGreetingAsset();
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);

        bool started = runner.Start(asset);

        Assert.True(started);
        Assert.True(runner.IsRunning);
        Assert.True(presenter.IsOpen);
        Assert.Equal("Bonjour depuis CasaEngine.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Continue_ClosesPresenterWhenDialogueCompletes()
    {
        DialogueAsset asset = CreateGreetingAsset();
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        runner.Start(asset);

        bool continued = runner.Continue();

        Assert.True(continued);
        Assert.False(runner.IsRunning);
        Assert.False(presenter.IsOpen);
        Assert.True(presenter.CurrentLine.IsEmpty);
    }

    [Fact]
    public void Start_InjectedVariableStorage_SetAffectsSubsequentIf()
    {
        DialogueAsset asset = CompileAsset(
            "Conditional",
            """
            title: Start
            ---
            <<set $x to true>>
            <<if $x>>
            Yes.
            <<else>>
            No.
            <<endif>>
            ===
            """);
        var storage = new global::Yarn.MemoryVariableStore();
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter) { VariableStorage = storage };

        bool started = runner.Start(asset);

        Assert.True(started);
        Assert.Equal("Yes.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Start_InjectedVariableStorage_PersistsAcrossStartCalls()
    {
        DialogueAsset setAsset = CompileAsset(
            "Setter",
            """
            title: Start
            ---
            <<set $x to true>>
            Set.
            ===
            """);
        DialogueAsset checkAsset = CompileAsset(
            "Checker",
            """
            title: Start
            ---
            <<if $x>>
            Yes.
            <<else>>
            No.
            <<endif>>
            ===
            """);
        var storage = new global::Yarn.MemoryVariableStore();
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter) { VariableStorage = storage };

        runner.Start(setAsset);
        runner.Start(checkAsset);

        Assert.Equal("Yes.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Start_RefusedOnUnknownNode_LeavesCurrentDialogueRunningWithSharedStorage()
    {
        DialogueAsset assetA = CompileAsset(
            "AssetA",
            """
            title: Start
            ---
            <<set $x to true>>
            First from A.
            Second from A.
            ===
            """);
        DialogueAsset assetB = CompileAsset(
            "AssetB",
            """
            title: Start
            ---
            From B.
            ===
            """);
        var storage = new global::Yarn.MemoryVariableStore();
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter) { VariableStorage = storage };
        runner.Start(assetA);

        bool started = runner.Start(assetB, "Absent");

        Assert.False(started);
        Assert.True(runner.IsRunning);
        Assert.Equal("First from A.", presenter.CurrentLine.Text);

        runner.Continue();

        Assert.Equal("Second from A.", presenter.CurrentLine.Text);
        Assert.True(storage.TryGetValue<bool>("$x", out bool x));
        Assert.True(x);
    }

    [Fact]
    public void Start_RefusedOnUnknownNode_CurrentDialogueStillReadsItsInitialAndComputedValues()
    {
        DialogueAsset assetA = CompileAsset(
            "AssetAValues",
            """
            title: Start
            ---
            <<declare $d = 5>>
            <<declare $s = $d + 1>>
            First from A.
            A {$d} {$s}.
            ===
            """);
        DialogueAsset assetB = CompileAsset(
            "AssetBValues",
            """
            title: Start
            ---
            <<declare $d = 40>>
            From B.
            ===
            """);
        var storage = new global::Yarn.MemoryVariableStore();
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter) { VariableStorage = storage };
        runner.Start(assetA);

        bool started = runner.Start(assetB, "Absent");
        runner.Continue();

        Assert.False(started);
        Assert.Equal("A 5 6.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Start_WithoutInjectedVariableStorage_BehavesAsBefore()
    {
        DialogueAsset asset = CreateGreetingAsset();
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);

        bool started = runner.Start(asset);

        Assert.True(started);
        Assert.Null(runner.VariableStorage);
        Assert.Equal("Bonjour depuis CasaEngine.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Start_InjectedMemoryVariableStore_KeepsVisitedFunctional()
    {
        DialogueAsset asset = CompileAsset(
            "Visited",
            """
            title: Start
            ---
            <<if visited("Start")>>
            Back again.
            <<else>>
            First time.
            <<endif>>
            <<jump Start>>
            ===
            """);
        var storage = new global::Yarn.MemoryVariableStore();
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter) { VariableStorage = storage };

        runner.Start(asset);
        Assert.Equal("First time.", presenter.CurrentLine.Text);

        runner.Continue();
        Assert.Equal("Back again.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Command_RegisteredHandler_ReceivesArgumentsAndDialogueResumes()
    {
        DialogueAsset asset = CompileAsset(
            "Command",
            """
            title: Start
            ---
            <<set $n to 3>>
            <<greet "Alice" {$n}>>
            After command.
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        IReadOnlyList<string> receivedArguments = null;
        runner.AddCommandHandler("greet", args => receivedArguments = args);

        runner.Start(asset);

        Assert.NotNull(receivedArguments);
        Assert.Equal(new[] { "Alice", "3" }, receivedArguments);
        Assert.Equal("After command.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Command_Unknown_RaisesEventAndDoesNotBlock()
    {
        DialogueAsset asset = CompileAsset(
            "UnknownCommand",
            """
            title: Start
            ---
            <<mystery arg>>
            After unknown.
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        var unhandled = new List<string>();
        runner.UnhandledCommand += (_, e) => unhandled.Add(e.Name);

        runner.Start(asset);

        Assert.Equal(new[] { "mystery" }, unhandled);
        Assert.Equal("After unknown.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Command_EmptyText_RaisesEventAndDoesNotBlock()
    {
        DialogueAsset asset = CompileAsset(
            "EmptyCommand",
            """
            title: Start
            ---
            <<declare $e = "">>
            <<{$e}>>
            After empty.
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        var unhandled = new List<string>();
        runner.UnhandledCommand += (_, e) => unhandled.Add(e.Name);

        runner.Start(asset);

        Assert.Equal(new[] { string.Empty }, unhandled);
        Assert.Equal("After empty.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Command_HandlerCallsStop_ClosesPresenterWithoutThrowing()
    {
        DialogueAsset asset = CompileAsset(
            "StoppingCommand",
            """
            title: Start
            ---
            First.
            <<stopnow>>
            Never shown.
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        runner.AddCommandHandler("stopnow", _ => runner.Stop());
        runner.Start(asset);

        runner.Continue();

        Assert.False(runner.IsRunning);
        Assert.False(presenter.IsOpen);
    }

    [Fact]
    public void Command_HandlerStartsAnotherDialogue_ShowsItsFirstLineWithoutSkipping()
    {
        DialogueAsset other = CompileAsset(
            "OtherDialogue",
            """
            title: Start
            ---
            From the other dialogue.
            ===
            """);
        DialogueAsset asset = CompileAsset(
            "SwitchingCommand",
            """
            title: Start
            ---
            First.
            <<switch>>
            Never shown.
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        runner.AddCommandHandler("switch", _ => runner.Start(other));
        runner.Start(asset);

        runner.Continue();

        Assert.True(runner.IsRunning);
        Assert.Equal("From the other dialogue.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Command_HandlerThrows_ExceptionPropagatesAndRunnerStops()
    {
        DialogueAsset asset = CompileAsset(
            "ThrowingCommand",
            """
            title: Start
            ---
            First.
            <<explode>>
            Never shown.
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        runner.AddCommandHandler("explode", _ => throw new InvalidOperationException("boom"));
        runner.Start(asset);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => runner.Continue());

        Assert.Equal("boom", exception.Message);
        Assert.False(runner.IsRunning);
        Assert.False(presenter.IsOpen);
    }

    [Fact]
    public void Line_InvalidRevealMarkup_IsRefused_ExceptionPropagatesAndRunnerStops()
    {
        DialogueAsset asset = CompileAsset(
            "InvalidSpeed",
            """
            title: Start
            ---
            First.
            [speed=0]Too slow.[/speed]
            Never shown.
            ===
            """);
        var presenter = new DialogueService();
        var runner = new YarnDialogueRunner(presenter);
        runner.Start(asset);

        FormatException exception = Assert.Throws<FormatException>(() => runner.Continue());

        Assert.Contains("'speed'", exception.Message);
        Assert.False(runner.IsRunning);
        Assert.False(presenter.IsOpen);
    }

    [Fact]
    public void RegisterFunction_DeclaredFunction_ImplementationRunsInLineText()
    {
        var functionDeclarations = new global::Yarn.Library();
        functionDeclarations.RegisterFunction("upper", (Func<string, string>)(text => text.ToUpperInvariant()));
        var compiler = new YarnDialogueCompiler();
        YarnDialogueCompilationResult result = compiler.CompileString(
            "title: Start\n---\n{upper(\"hi\")}\n===",
            "Upper.yarn",
            functionDeclarations);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        DialogueAsset asset = DialogueAsset.FromCompiledProgram("Upper", "Start", result.ProgramBytes, result.LineTexts);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        runner.RegisterFunction("upper", (Func<string, string>)(text => text.ToUpperInvariant()));

        bool started = runner.Start(asset);

        Assert.True(started);
        Assert.Equal("HI", presenter.CurrentLine.Text);
    }

    [Theory]
    [InlineData(true, "Ready.")]
    [InlineData(false, "Not ready.")]
    public void RegisterFunction_DeclaredFunction_DecidesIfConditionAtRuntime(bool implementationResult, string expectedLine)
    {
        var functionDeclarations = new global::Yarn.Library();
        functionDeclarations.RegisterFunction("ready", (Func<bool>)(() => true));
        var compiler = new YarnDialogueCompiler();
        YarnDialogueCompilationResult result = compiler.CompileString(
            "title: Start\n---\n<<if ready()>>\nReady.\n<<else>>\nNot ready.\n<<endif>>\n===",
            "Ready.yarn",
            functionDeclarations);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        DialogueAsset asset = DialogueAsset.FromCompiledProgram("Ready", "Start", result.ProgramBytes, result.LineTexts);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        runner.RegisterFunction("ready", (Func<bool>)(() => implementationResult));

        runner.Start(asset);

        Assert.Equal(expectedLine, presenter.CurrentLine.Text);
    }

    [Fact]
    public void RegisterFunction_DuplicateName_ThrowsArgumentException()
    {
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        runner.RegisterFunction("upper", (Func<string, string>)(text => text));

        Assert.Throws<ArgumentException>(() => runner.RegisterFunction("upper", (Func<string, string>)(text => text)));
    }

    [Fact]
    public void Line_SelfClosingMarker_AppearsInAttributesAndIsRemovedFromText()
    {
        DialogueAsset asset = CompileAsset(
            "SelfClosingMarker",
            """
            title: Start
            ---
            Hello [br/]world.
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);

        runner.Start(asset);

        Assert.Equal("Hello world.", presenter.CurrentLine.Text);
        DialogueMarkupAttribute attribute = Assert.Single(presenter.CurrentLine.Attributes);
        Assert.Equal("br", attribute.Name);
        Assert.Equal(6, attribute.Position);
        Assert.Equal(0, attribute.Length);
    }

    [Fact]
    public void Line_RangedMarker_HasCorrectLength()
    {
        DialogueAsset asset = CompileAsset(
            "RangedMarker",
            """
            title: Start
            ---
            Hello [b]bold[/b] world.
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);

        runner.Start(asset);

        Assert.Equal("Hello bold world.", presenter.CurrentLine.Text);
        DialogueMarkupAttribute attribute = Assert.Single(presenter.CurrentLine.Attributes);
        Assert.Equal("b", attribute.Name);
        Assert.Equal(6, attribute.Position);
        Assert.Equal(4, attribute.Length);
    }

    [Fact]
    public void Line_Substitution_IsReplaced()
    {
        DialogueAsset asset = CompileAsset(
            "Substitution",
            """
            title: Start
            ---
            <<set $n to "Bob">>
            Hello {$n}.
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);

        runner.Start(asset);

        Assert.Equal("Hello Bob.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Line_CharacterPrefix_SetsSpeakerAndRemovesItFromText()
    {
        DialogueAsset asset = CompileAsset(
            "CharacterPrefix",
            """
            title: Start
            ---
            Nom: some text
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);

        runner.Start(asset);

        Assert.Equal("some text", presenter.CurrentLine.Text);
        Assert.Equal("Nom", presenter.CurrentLine.Speaker);
    }

    [Fact]
    public void Line_SelectMarker_RendersMatchingVariant()
    {
        DialogueAsset asset = CompileAsset(
            "SelectMarker",
            """
            title: Start
            ---
            You see [select value=1 1="an apple" many="apples"/].
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);

        runner.Start(asset);

        Assert.Equal("You see an apple.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Line_InvalidMarkup_IsDeliveredRawWithoutThrowing()
    {
        DialogueAsset asset = CompileAsset(
            "InvalidMarkup",
            """
            title: Start
            ---
            Hello [b foo=] world.
            ===
            """);
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);

        bool started = runner.Start(asset);

        Assert.True(started);
        Assert.True(runner.IsRunning);
        Assert.Equal("Hello [b foo=] world.", presenter.CurrentLine.Text);
    }

    [Fact]
    public void Options_WriteErrorCloseTheBoxAndLetAnotherDialogueStart()
    {
        DialogueAsset asset = CompileAsset(
            "WithChoices",
            """
            title: Start
            ---
            Question?
            -> Yes
                Never shown.
            -> No
            ===
            """);
        var log = new WarningRecorder();
        Logs.AddLogger(log);
        var presenter = new DialogueService();
        var runner = new YarnDialogueRunner(presenter);
        runner.Start(asset);

        runner.Continue();

        Assert.Contains(log.Errors, error => error.Contains("'WithChoices'") && error.Contains("choice"));
        Assert.False(runner.IsRunning);
        Assert.False(presenter.IsOpen);
        Assert.False(runner.Continue());
        Assert.True(runner.Start(CreateGreetingAsset()));
        Assert.Equal("Bonjour depuis CasaEngine.", presenter.CurrentLine.Text);
        Logs.RemoveLogger(log);
    }

    [Fact]
    public void Command_Unknown_WritesAWarning()
    {
        DialogueAsset asset = CompileAsset(
            "WarnedCommand",
            """
            title: Start
            ---
            <<warnedmystery>>
            After.
            ===
            """);
        var log = new WarningRecorder();
        Logs.AddLogger(log);
        var runner = new YarnDialogueRunner(new FakeDialoguePresenter());

        runner.Start(asset);

        Assert.Contains(log.Warnings, warning => warning.Contains("'warnedmystery'"));
        Logs.RemoveLogger(log);
    }

    [Fact]
    public void AddCommandHandler_DuplicateName_ThrowsArgumentException()
    {
        var presenter = new FakeDialoguePresenter();
        var runner = new YarnDialogueRunner(presenter);
        runner.AddCommandHandler("greet", _ => { });

        Assert.Throws<ArgumentException>(() => runner.AddCommandHandler("greet", _ => { }));
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    [Fact]
    public void AnUnknownNode_IsLoggedOnce_WithTheDialogue()
    {
        DialogueAsset asset = CreateGreetingAsset();
        var runner = new YarnDialogueRunner(new FakeDialoguePresenter());
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.False(runner.Start(asset, "Missign"));
            Assert.False(runner.Start(asset, "Missign"));

            string warning = Assert.Single(logger.Warnings);
            Assert.Contains("Greeting", warning);
            Assert.Contains("Missign", warning);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }

    [Fact]
    public void ALineWithoutText_IsLoggedOnce_WithTheDialogue()
    {
        DialogueAsset asset = CreateGreetingAsset();
        asset.LineTexts.Clear();
        var runner = new YarnDialogueRunner(new FakeDialoguePresenter());
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            runner.Start(asset);
            runner.Stop();
            runner.Start(asset);

            Assert.Contains("Greeting", Assert.Single(logger.Warnings));
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }

    private static DialogueAsset CreateGreetingAsset()
    {
        string sourceFileName = Path.Combine(FindRepositoryRoot(), "CasaEngine.Tests", "Dialogue", "Fixtures", "greeting.yarn");
        var compiler = new YarnDialogueCompiler();
        YarnDialogueCompilationResult result = compiler.CompileFile(sourceFileName);
        if (!result.Success)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        }

        return DialogueAsset.FromCompiledProgram("Greeting", "Start", result.ProgramBytes, result.LineTexts);
    }

    private static DialogueAsset CompileAsset(string name, string source)
    {
        var compiler = new YarnDialogueCompiler();
        YarnDialogueCompilationResult result = compiler.CompileString(source, name + ".yarn");
        if (!result.Success)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, result.Diagnostics.Select(diagnostic => diagnostic.Message)));
        }

        return DialogueAsset.FromCompiledProgram(name, "Start", result.ProgramBytes, result.LineTexts);
    }

    private static string FindRepositoryRoot()
    {
        string directory = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(directory, "CasaEngine.MonoGame.sln")))
        {
            DirectoryInfo parent = Directory.GetParent(directory);
            if (parent == null)
            {
                throw new InvalidOperationException("Cannot find repository root.");
            }

            directory = parent.FullName;
        }

        return directory;
    }

    private sealed class FakeDialoguePresenter : IDialoguePresenter
    {
        public DialogueRuntimeState State { get; private set; } = DialogueRuntimeState.Closed;
        public DialogueLine CurrentLine { get; private set; } = DialogueLine.Empty;
        public bool IsOpen => State == DialogueRuntimeState.Open;

        public IReadOnlyList<string> Choices => Array.Empty<string>();
        public bool HasChoices => false;

        public event EventHandler<DialoguePresentationChangedEventArgs> PresentationChanged;
        public event EventHandler<DialogueChoiceSelectedEventArgs> ChoiceSelected;

        public bool ShowLine(DialogueLine line)
        {
            ArgumentNullException.ThrowIfNull(line);

            DialogueRuntimeState previousState = State;
            State = DialogueRuntimeState.Open;
            CurrentLine = line;
            PresentationChanged?.Invoke(this, new DialoguePresentationChangedEventArgs(previousState, State, CurrentLine));
            return true;
        }

        public bool ShowChoices(IReadOnlyList<string> labels) => throw new NotSupportedException("Not used by YarnDialogueRunnerTests.");

        public bool SelectChoice(int index) => throw new NotSupportedException("Not used by YarnDialogueRunnerTests.");

        public bool Close()
        {
            if (!IsOpen)
            {
                return false;
            }

            DialogueRuntimeState previousState = State;
            State = DialogueRuntimeState.Closed;
            CurrentLine = DialogueLine.Empty;
            PresentationChanged?.Invoke(this, new DialoguePresentationChangedEventArgs(previousState, State, CurrentLine));
            return true;
        }
    }
}