using CasaEngine.Core.Logging;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;

namespace CasaEngine.Framework.Dialogue.Yarn;

public sealed class YarnDialogueRunner
{
    private readonly IDialoguePresenter _presenter;
    private readonly Dictionary<string, Action<IReadOnlyList<string>>> _commandHandlers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _warnedUnhandledCommandNames = new(StringComparer.Ordinal);

    // Unknown nodes and lines without text, each reported once.
    private readonly HashSet<string> _warnedContent = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Delegate> _functions = new(StringComparer.Ordinal);
    private DialogueAsset _asset;
    private global::Yarn.Dialogue _dialogue;

    public YarnDialogueRunner(IDialoguePresenter presenter)
    {
        ArgumentNullException.ThrowIfNull(presenter);

        _presenter = presenter;
    }

    public bool IsRunning => _dialogue?.IsActive == true;

    /// <summary>What identifies the dialogue being played, null without one: another one started later is another object.</summary>
    internal object CurrentDialogue => _dialogue;

    /// <summary>The <see cref="DialogueScreenYarnBinding"/>s of this runner whose box has not closed, in the order they were made:
    /// only the last one stops it with its box.</summary>
    internal List<object> Bindings { get; } = new();

    /// <summary>
    /// The variable storage bound to every <see cref="global::Yarn.Dialogue"/> this runner creates.
    /// When <see langword="null"/> (the default), each <see cref="Start(DialogueAsset)"/> creates a
    /// fresh <see cref="global::Yarn.MemoryVariableStore"/>, as before this property existed.
    /// Set it once and keep it across calls to <see cref="Start(DialogueAsset)"/> so a game's Yarn
    /// variables persist from one dialogue to the next.
    /// </summary>
    public global::Yarn.IVariableStorage VariableStorage { get; set; }

    /// <summary>
    /// The BCP-47 locale tag passed to Yarn Spinner's markup parser for every line, used by the
    /// <c>plural</c> and <c>ordinal</c> built-in markers. Defaults to <c>"en"</c>.
    /// </summary>
    public string LocaleCode { get; set; } = "en";

    /// <summary>
    /// Raised when a <c>&lt;&lt;command&gt;&gt;</c> line names a command with no handler registered
    /// through <see cref="AddCommandHandler"/>. The dialogue resumes right after this event fires;
    /// it never blocks on an unknown command.
    /// </summary>
    public event EventHandler<UnhandledYarnCommandEventArgs> UnhandledCommand;

    /// <summary>
    /// Registers a handler for the named Yarn <c>&lt;&lt;command&gt;&gt;</c>. The dialogue that raised
    /// the command resumes automatically once <paramref name="handler"/> returns, unless it called
    /// <see cref="Stop"/> or started a different dialogue.
    /// </summary>
    /// <exception cref="ArgumentException">A handler is already registered for <paramref name="name"/>.</exception>
    public void AddCommandHandler(string name, Action<IReadOnlyList<string>> handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(handler);

        _commandHandlers.Add(name, handler);
    }

    /// <summary>Removes the handler registered for <paramref name="name"/>, if any.</summary>
    /// <returns><see langword="true"/> if a handler was removed.</returns>
    public bool RemoveCommandHandler(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return _commandHandlers.Remove(name);
    }

    /// <summary>
    /// Registers <paramref name="implementation"/> as the Yarn function <paramref name="name"/>
    /// (called from a line as <c>{name(args)}</c> or from a condition as <c>&lt;&lt;if name(args)&gt;&gt;</c>).
    /// It is applied to the <see cref="global::Yarn.Library"/> of every <see cref="global::Yarn.Dialogue"/>
    /// this runner creates afterwards, including across calls to <see cref="Start(DialogueAsset)"/>.
    /// For the call to compile, the same name and delegate shape must have been declared to
    /// <c>YarnDialogueCompiler</c> when the script was compiled.
    /// </summary>
    /// <exception cref="ArgumentException">A function is already registered for <paramref name="name"/>.</exception>
    public void RegisterFunction(string name, Delegate implementation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(implementation);

        _functions.Add(name, implementation);
    }

    /// <summary>The same, from the start node of the asset.</summary>
    public bool Start(DialogueAsset asset)
        => Start(asset, asset?.StartNode);

    /// <summary>
    /// Stops the dialogue being played, then plays <paramref name="asset"/> from <paramref name="startNode"/>.
    /// <para/>
    /// A handler of the end of a dialogue may call it: the dialogue it starts goes on. When the end was that of a dialogue another
    /// call was replacing, that call then starts nothing.
    /// </summary>
    /// <returns>False when nothing was started: no compiled program, no such node, or a handler of the end of the previous dialogue
    /// started another one, which logs a warning.</returns>
    public bool Start(DialogueAsset asset, string startNode)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (!asset.HasCompiledProgram)
        {
            return false;
        }

        string nodeName = string.IsNullOrWhiteSpace(startNode) ? "Start" : startNode;
        global::Yarn.Program program = global::Yarn.Program.Parser.ParseFrom(asset.ProgramBytes);
        if (program.Nodes == null || !program.Nodes.ContainsKey(nodeName))
        {
            // The requested node does not exist on this program: fail before touching the dialogue
            // currently running, or the (possibly shared) variable storage.
            WarnOnce($"YarnDialogueRunner: the dialogue '{asset.Name}' has no node '{nodeName}'.");
            return false;
        }

        global::Yarn.Dialogue dialogue = CreateDialogue(program);
        dialogue.SetProgram(program);

        Stop();
        if (_dialogue != null)
        {
            Logs.WriteWarning($"YarnDialogueRunner: the dialogue '{asset.Name}' is not started: the end of the previous one started '{_asset?.Name}'.");
            return false;
        }

        _asset = asset;
        _dialogue = dialogue;
        _dialogue.SetNode(nodeName);
        _dialogue.Continue();
        return true;
    }

    public bool Continue()
    {
        if (_dialogue == null || !_dialogue.IsActive)
        {
            return false;
        }

        _dialogue.Continue();
        return true;
    }

    public bool Stop()
    {
        global::Yarn.Dialogue dialogue = _dialogue;
        bool wasRunning = dialogue != null || _presenter.IsOpen;

        // Before the presenter tells the end: its handlers may start another dialogue.
        _dialogue = null;
        _asset = null;
        dialogue?.Stop();
        _presenter.Close();
        return wasRunning;
    }

    private global::Yarn.Dialogue CreateDialogue(global::Yarn.Program program)
    {
        global::Yarn.IVariableStorage variableStorage = VariableStorage ?? new global::Yarn.MemoryVariableStore
        {
            Program = program,
        };

        global::Yarn.Dialogue dialogue = null;
        dialogue = new global::Yarn.Dialogue(variableStorage)
        {
            LineHandler = OnLine,
            OptionsHandler = OnOptions,
            CommandHandler = OnCommand,
            DialogueCompleteHandler = () => OnDialogueComplete(dialogue),
        };

        foreach (KeyValuePair<string, Delegate> function in _functions)
        {
            dialogue.Library.RegisterFunction(function.Key, function.Value);
        }

        return dialogue;
    }

    private void OnLine(global::Yarn.Line line)
    {
        string rawText = ResolveLineText(line);
        DialogueLine parsed = YarnLineTextParser.Parse(rawText, LocaleCode);
        try
        {
            _presenter.ShowLine(parsed);
        }
        catch
        {
            // A refused line (DialogueService: invalid reveal markup) stops the dialogue, as a throwing command handler does.
            Stop();
            throw;
        }
    }

    private void OnOptions(global::Yarn.OptionSet options)
    {
        // The runner cannot present choices yet: say so and close the box rather than leave it waiting on a choice.
        Logs.WriteError($"YarnDialogueRunner: the dialogue '{_asset?.Name}' reached a choice, which the runner cannot show; the dialogue is stopped.");
        Stop();
    }

    private void OnCommand(global::Yarn.Command command)
    {
        global::Yarn.Dialogue commandDialogue = _dialogue;
        List<string> tokens = YarnCommandLine.Tokenize(command.Text);
        string name = tokens.Count > 0 ? tokens[0] : string.Empty;
        List<string> arguments = tokens.Count > 1 ? tokens.GetRange(1, tokens.Count - 1) : new List<string>();

        if (name.Length > 0 && _commandHandlers.TryGetValue(name, out Action<IReadOnlyList<string>> handler))
        {
            try
            {
                handler(arguments);
            }
            catch
            {
                Stop();
                throw;
            }
        }
        else
        {
            if (_warnedUnhandledCommandNames.Add(name))
            {
                Logs.WriteWarning(
                    name.Length > 0
                        ? $"YarnDialogueRunner: no handler registered for command '{name}'."
                        : "YarnDialogueRunner: a command line had empty text.");
            }

            UnhandledCommand?.Invoke(this, new UnhandledYarnCommandEventArgs(name, arguments));
        }

        if (ReferenceEquals(_dialogue, commandDialogue) && commandDialogue != null && commandDialogue.IsActive)
        {
            // The command completed synchronously and neither stopped this dialogue nor started
            // another one: resume immediately. Yarn Spinner is still inside the Continue() call
            // that dispatched this command (Dialogue.Continue() is reentrancy-guarded and would be
            // a no-op here), so SignalContentComplete is the documented way to resume synchronously.
            commandDialogue.SignalContentComplete();
        }
    }

    private void OnDialogueComplete(global::Yarn.Dialogue dialogue)
    {
        // Yarn also calls this from Dialogue.Stop, for a dialogue Stop already let go: Stop tells its end.
        if (!ReferenceEquals(_dialogue, dialogue))
        {
            return;
        }

        _dialogue = null;
        _asset = null;
        _presenter.Close();
    }

    private void WarnOnce(string message)
    {
        if (_warnedContent.Add(message))
        {
            Logs.WriteWarning(message);
        }
    }

    private string ResolveLineText(global::Yarn.Line line)
    {
        if (_asset == null || !_asset.LineTexts.TryGetValue(line.ID, out string text))
        {
            text = line.ID;
            WarnOnce($"YarnDialogueRunner: the dialogue '{_asset?.Name}' has no text for the line '{line.ID}'.");
        }

        return YarnLineTextParser.ExpandSubstitutions(text, line.Substitutions);
    }
}