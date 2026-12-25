using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices.DebugTools;
using CasaEngine.Framework.DebugTools;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Remote;

/// <summary>
/// The debug tools of the hosted game over the remote commands. They change nothing of the edited world, so they are served
/// during a play session too; the registry checks every value, as for the menu and the panel.
/// </summary>
internal static class EditorRemoteDebugCommands
{
    private const string FrameToolId = "time.frame";
    private const double RunTimeoutSeconds = 60;
    private const int CloseIdentifierCount = 3;

    private const string ListSchema = """
        {"type":"object","properties":{"search":{"type":"string"},"category":{"type":"string"}},"additionalProperties":false}
        """;

    private const string GetSchema = """
        {"type":"object","properties":{"tool":{"type":"string"}},"required":["tool"],"additionalProperties":false}
        """;

    private const string SetSchema = """
        {"type":"object","properties":{"tool":{"type":"string"},"value":{}},"required":["tool","value"],"additionalProperties":false}
        """;

    private const string RunSchema = """
        {"type":"object","properties":{"tool":{"type":"string"},"count":{"type":"integer","minimum":1}},"required":["tool"],"additionalProperties":false}
        """;

    public static void Register(EditorRemoteCommandRegistry registry, IEditorRemoteHost host)
    {
        registry.Register(new EditorRemoteCommand(
            "debug.list",
            "Lists the debug tools of the game (physics volumes, pause, step, speed, free camera, and those the game adds during play), each with its kind, bounds or options, value and, when it cannot be used now, the reason. search filters on the id and the title, category on the category.",
            ListSchema,
            readOnly: true,
            destructive: false,
            call => List(call, Tools(host))));

        registry.Register(new EditorRemoteCommand(
            "debug.get",
            "One debug tool, described as by debug.list.",
            GetSchema,
            readOnly: true,
            destructive: false,
            call =>
            {
                var tools = Tools(host);
                call.Succeed(Describe(tools, Find(call, tools)));
            }));

        registry.Register(new EditorRemoteCommand(
            "debug.set",
            "Sets a debug tool: true or false for a toggle, a number, the name of an option for a choice, [x, y, z] for a vector. What it changes is given back when play mode stops.",
            SetSchema,
            readOnly: false,
            destructive: false,
            call => Set(call, Tools(host))));

        registry.Register(new EditorRemoteCommand(
            "debug.run",
            "Runs a debug action, count times (1 by default), and answers once it is done, with the number of the last simulated frame. time.step pauses, then runs that many frames.",
            RunSchema,
            readOnly: false,
            destructive: false,
            call => Run(call, Tools(host))));
    }

    private static DebugToolRegistry Tools(IEditorRemoteHost host)
        => host.DebugTools
           ?? throw new EditorRemoteRefusedException(RemoteErrorReasons.Failed, "The game is not initialized.");

    private static DebugTool Find(EditorRemoteCall call, DebugToolRegistry tools)
    {
        string id = call.GetString("tool", 256);
        if (tools.TryFind(id, out var tool))
        {
            return tool;
        }

        var close = tools.Tools
            .Select(candidate => (candidate.Id, Distance: EditDistance(id, candidate.Id)))
            .Where(candidate => candidate.Distance <= Math.Max(3, id.Length / 3))
            .OrderBy(candidate => candidate.Distance)
            .Take(CloseIdentifierCount)
            .Select(candidate => candidate.Id)
            .ToArray();
        string hint = close.Length > 0 ? $" Close identifiers: {string.Join(", ", close)}." : " debug.list gives them all.";
        throw new EditorRemoteRefusedException(RemoteErrorReasons.NotFound, $"No debug tool '{id}'.{hint}");
    }

    private static void List(EditorRemoteCall call, DebugToolRegistry tools)
    {
        string search = call.GetOptionalString("search", 256) ?? string.Empty;
        string category = call.GetOptionalString("category", 256);
        var described = new List<Dictionary<string, object>>();
        foreach (var tool in tools.Tools)
        {
            if ((tool.Id.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || tool.Title.Contains(search, StringComparison.OrdinalIgnoreCase))
                && (category == null || string.Equals(tool.Category, category, StringComparison.OrdinalIgnoreCase)))
            {
                described.Add(Describe(tools, tool));
            }
        }

        call.Succeed(new { tools = described });
    }

    private static Dictionary<string, object> Describe(DebugToolRegistry tools, DebugTool tool)
    {
        var described = new Dictionary<string, object>
        {
            ["id"] = tool.Id,
            ["title"] = tool.Title,
            ["category"] = tool.Category,
            ["kind"] = tool.Kind.ToString().ToLowerInvariant(),
            ["help"] = tool.Help,
        };

        switch (tool)
        {
            case DebugNumber number:
                described["minimum"] = number.Minimum;
                described["maximum"] = number.Maximum;
                described["unit"] = number.Unit;
                break;
            case DebugChoice choice:
                described["options"] = choice.Options;
                break;
            case DebugAction action:
                described["maximum_count"] = action.MaximumCount;
                break;
        }

        if (tool.Kind != DebugToolKind.Action)
        {
            described["value"] = Value(tools, tool);
        }

        string reason = tools.UnavailableReason(tool);
        described["available"] = reason == null;
        if (reason != null)
        {
            described["reason"] = reason;
        }

        return described;
    }

    // A tool that throws reads as a text that says so.
    private static object Value(DebugToolRegistry tools, DebugTool tool)
    {
        var value = tools.Read(tool);
        return value.Kind switch
        {
            DebugToolKind.Toggle => value.AsBool(),
            DebugToolKind.Number => float.IsFinite(value.AsNumber()) ? value.AsNumber() : null,
            DebugToolKind.Choice => tool is DebugChoice choice && value.AsChoice() >= 0 && value.AsChoice() < choice.Options.Count
                ? choice.Options[value.AsChoice()]
                : null,
            DebugToolKind.Vector => new[] { value.AsVector().X, value.AsVector().Y, value.AsVector().Z },
            DebugToolKind.Readout => value.AsText(),
            _ => null,
        };
    }

    private static void Set(EditorRemoteCall call, DebugToolRegistry tools)
    {
        var tool = Find(call, tools);
        var result = tools.TrySet(tool, ReadValue(call.GetArgument("value"), tools, tool));
        if (!result.Succeeded)
        {
            throw new EditorRemoteRefusedException(RemoteErrorReasons.InvalidArgument, result.Error);
        }

        call.Succeed(Describe(tools, tool));
    }

    // A tool that cannot be set is left to the registry, which says why.
    private static DebugToolValue ReadValue(JsonElement value, DebugToolRegistry tools, DebugTool tool)
    {
        switch (tool)
        {
            case DebugToggle when value.ValueKind is JsonValueKind.True or JsonValueKind.False:
                return DebugToolValue.Toggle(value.GetBoolean());
            case DebugNumber when value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out float number):
                return DebugToolValue.Number(number);
            case DebugChoice choice when value.ValueKind == JsonValueKind.String:
                // An unknown name is an index out of the options, which the registry refuses with the list of them.
                return DebugToolValue.Choice(choice.Options.ToList().IndexOf(value.GetString()));
            case DebugVector when TryReadVector(value, out var vector):
                return DebugToolValue.Vector(vector);
            case DebugToggle:
                throw Invalid(tools, tool, "true or false");
            case DebugNumber number:
                throw Invalid(tools, tool, string.Create(CultureInfo.InvariantCulture, $"a number from {number.Minimum} to {number.Maximum}"));
            case DebugChoice choice:
                throw Invalid(tools, tool, $"one of the names {string.Join(", ", choice.Options)}");
            case DebugVector:
                throw Invalid(tools, tool, "an array of three numbers");
            default:
                return default;
        }
    }

    private static EditorRemoteRefusedException Invalid(DebugToolRegistry tools, DebugTool tool, string allowed)
        => new(RemoteErrorReasons.InvalidArgument,
            $"'{tool.Id}' takes {allowed}; its value is {JsonSerializer.Serialize(Value(tools, tool))}.");

    private static bool TryReadVector(JsonElement value, out Vector3 vector)
    {
        vector = default;
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3)
        {
            return false;
        }

        Span<float> parts = stackalloc float[3];
        for (int i = 0; i < parts.Length; i++)
        {
            if (value[i].ValueKind != JsonValueKind.Number || !value[i].TryGetSingle(out parts[i]))
            {
                return false;
            }
        }

        vector = new Vector3(parts[0], parts[1], parts[2]);
        return true;
    }

    private static void Run(EditorRemoteCall call, DebugToolRegistry tools)
    {
        var tool = Find(call, tools);
        int count = call.GetOptionalInt("count", 1, 1, int.MaxValue);
        int interruptions = tool is DebugAction asked ? EditorDebugToolState.Interruptions(tools, asked) : 0;
        var result = tools.TryRun(tool, count);
        if (!result.Succeeded)
        {
            throw new EditorRemoteRefusedException(RemoteErrorReasons.InvalidArgument, result.Error);
        }

        var action = (DebugAction)tool;
        call.Defer(
            deferred =>
            {
                if (EditorDebugToolState.IsPending(tools, action, out string error))
                {
                    return false;
                }

                if (error != null)
                {
                    throw new EditorRemoteRefusedException(RemoteErrorReasons.Failed, error);
                }

                if (EditorDebugToolState.Interruptions(tools, action) != interruptions)
                {
                    throw new EditorRemoteRefusedException(RemoteErrorReasons.Failed,
                        $"'{action.Id}' was abandoned before it was over: the game was resumed, a pause on an error or on request dropped its steps, or play mode ended.");
                }

                var described = Describe(tools, action);
                if (tools.TryFind(FrameToolId, out var frame) && long.TryParse(
                        Value(tools, frame) as string, NumberStyles.Integer, CultureInfo.InvariantCulture, out long number))
                {
                    described["frame"] = number;
                }

                deferred.Succeed(described);
                return true;
            },
            RunTimeoutSeconds);
    }

    // Levenshtein, on two rows: the identifiers are short.
    private static int EditDistance(string left, string right)
    {
        var previous = new int[right.Length + 1];
        var current = new int[right.Length + 1];
        for (int j = 0; j <= right.Length; j++)
        {
            previous[j] = j;
        }

        for (int i = 1; i <= left.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= right.Length; j++)
            {
                int substitution = previous[j - 1] + (left[i - 1] == right[j - 1] ? 0 : 1);
                current[j] = Math.Min(substitution, Math.Min(previous[j], current[j - 1]) + 1);
            }

            (previous, current) = (current, previous);
        }

        return previous[right.Length];
    }
}
