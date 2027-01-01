using System.Globalization;
using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;

namespace CasaEngine.Editor.Cli;

public enum CliVerb
{
    Help,
    Targets,
    Commands,
    Call,
    Run,
}

/// <summary>Parsed command line of <c>casa-editor</c>. Parsing never throws: an error is reported in <see cref="Error"/>.</summary>
public sealed class CliArguments
{
    public const string Usage =
        """
        casa-editor: drives a running CasaEngine editor (--remote, or Tools > Remote Control) or game (CASAENGINE_DEBUG_REMOTE=1).

        Usage:
          casa-editor targets                         List the editors and games serving remote control.
          casa-editor commands [options]              List the commands of the target and their arguments.
          casa-editor call <command> [json] [options] Call one command; json is its argument object.
          casa-editor run <script.json> [options]     Call a list of commands in order; stops at the first error.

        Options:
          --target <kind>   editor (default) or game.
          --pid <id>        Process id, needed when several programs of the kind serve.
          --timeout <s>     Seconds to wait for each answer (default 120, 300 for input.replay).

        A script is a JSON array: [{"command": "entity.create", "params": {"name": "Player"}}, ...]
        Output is JSON on stdout. Exit code: 0 success, 1 the editor refused a command, 2 usage error, 3 no editor,
        4 not answered within --timeout.
        """;

    public CliVerb Verb { get; private init; } = CliVerb.Help;

    public string? Command { get; private init; }

    public JsonElement? Params { get; private init; }

    public string? ScriptPath { get; private init; }

    public int? ProcessId { get; private init; }

    public string Target { get; private init; } = RemoteDiscovery.EditorKind;

    public TimeSpan Timeout { get; private init; } = TimeSpan.FromSeconds(120);

    public string? Error { get; private init; }

    /// <summary>The wait asked with <c>--timeout</c>, or null.</summary>
    private TimeSpan? AskedTimeout { get; init; }

    /// <summary>
    /// How long to wait for the answer of <paramref name="command"/>: <see cref="Timeout"/>, but without <c>--timeout</c> an
    /// input replay is waited for longer than it may last, so that the client does not report a failure while it still plays.
    /// </summary>
    public TimeSpan TimeoutFor(string command)
        => AskedTimeout == null && command == "input.replay" ? TimeSpan.FromSeconds(300) : Timeout;

    public static CliArguments Parse(IReadOnlyList<string> args)
    {
        var positional = new List<string>();
        int? processId = null;
        TimeSpan timeout = TimeSpan.FromSeconds(120);
        TimeSpan? asked = null;
        string target = RemoteDiscovery.EditorKind;

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            if (arg is "--pid" or "--timeout" or "--target")
            {
                if (i + 1 >= args.Count)
                {
                    return Fail($"{arg} needs a value.");
                }

                string value = args[++i];
                if (arg == "--target")
                {
                    if (value is not (RemoteDiscovery.EditorKind or RemoteDiscovery.GameKind))
                    {
                        return Fail($"--target expects editor or game, got '{value}'.");
                    }

                    target = value;
                }
                else if (arg == "--pid")
                {
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int pid) || pid <= 0)
                    {
                        return Fail($"--pid expects a process id, got '{value}'.");
                    }

                    processId = pid;
                }
                else
                {
                    if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) || seconds <= 0 || seconds > 3600)
                    {
                        return Fail($"--timeout expects seconds from 0 to 3600, got '{value}'.");
                    }

                    timeout = TimeSpan.FromSeconds(seconds);
                    asked = timeout;
                }
            }
            else if (arg is "-h" or "--help" or "help")
            {
                return new CliArguments();
            }
            else if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                return Fail($"Unknown option '{arg}'.");
            }
            else
            {
                positional.Add(arg);
            }
        }

        if (positional.Count == 0)
        {
            return new CliArguments();
        }

        switch (positional[0])
        {
            case "targets" when positional.Count == 1:
                return new CliArguments { Verb = CliVerb.Targets, ProcessId = processId, Target = target, Timeout = timeout, AskedTimeout = asked };
            case "commands" when positional.Count == 1:
                return new CliArguments { Verb = CliVerb.Commands, ProcessId = processId, Target = target, Timeout = timeout, AskedTimeout = asked };
            case "call" when positional.Count is 2 or 3:
                JsonElement? parameters = null;
                if (positional.Count == 3)
                {
                    if (!TryParseObject(positional[2], out JsonElement parsed, out string? error))
                    {
                        return Fail(error!);
                    }

                    parameters = parsed;
                }

                return new CliArguments { Verb = CliVerb.Call, Command = positional[1], Params = parameters, ProcessId = processId, Target = target, Timeout = timeout, AskedTimeout = asked };
            case "run" when positional.Count == 2:
                return new CliArguments { Verb = CliVerb.Run, ScriptPath = positional[1], ProcessId = processId, Target = target, Timeout = timeout, AskedTimeout = asked };
            default:
                return Fail($"Unexpected arguments: {string.Join(' ', positional)}");
        }
    }

    internal static bool TryParseObject(string json, out JsonElement value, out string? error)
    {
        value = default;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = "The command arguments must be a JSON object.";
                return false;
            }

            value = document.RootElement.Clone();
            error = null;
            return true;
        }
        catch (JsonException ex)
        {
            error = "The command arguments are not valid JSON: " + ex.Message;
            return false;
        }
    }

    private static CliArguments Fail(string error) => new() { Verb = CliVerb.Help, Error = error };
}
