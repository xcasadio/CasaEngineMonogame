using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using CasaEngine.Core.Serialization;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Assets;
using CasaEngine.Remote;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using static CasaEngine.Editor.Remote.EditorRemoteGuards;

namespace CasaEngine.Editor.Remote;

/// <summary>
/// The commands of a material graph (design D15 of the material graph): they make the gestures of its document, by the ids
/// and the names of its file.
/// </summary>
internal static class EditorRemoteMaterialGraphCommands
{
    private const string GraphArgument = "{\"type\":\"string\",\"description\":\"Project-relative .materialgraph file.\"}";
    private const string NodeArgument = "{\"type\":\"string\",\"description\":\"Node id, as material_graph.get gives it.\"}";
    // The one type of asset that is not in the catalog.
    private const string GraphType = "materialgraph";

    public static void Register(RemoteCommandRegistry registry, IEditorRemoteHost host)
    {
        void Add(string name, string description, string properties, string required, bool readOnly, Action<RemoteCall> run)
            => registry.Register(new RemoteCommand(
                name,
                description,
                "{\"type\":\"object\",\"properties\":{" + properties + "},\"required\":[" + required + "],\"additionalProperties\":false}",
                readOnly: readOnly,
                destructive: false,
                run));

        string graph = "\"graph\":" + GraphArgument;

        Add("material_graph.create",
            "Creates <folder>/<name>.materialgraph holding the surface node only and adds it to the asset catalog. Never overwrites a file or reuses a catalogued name.",
            "\"name\":{\"type\":\"string\"},\"folder\":{\"type\":\"string\",\"description\":\"Existing project folder, '' for the root.\"}",
            "\"name\",\"folder\"",
            readOnly: false,
            call =>
            {
                RequireEditable(host);
                RemoteNewAssetFile file = EditorRemoteAssetCreation.Prepare(host.ProjectDirectory, call.GetString("folder", 260), call.GetString("name", 64), GraphType);
                GameEditor.CreateMaterialGraphFile(file.FullPath, file.RelativeFile);
                call.Succeed(new { graph = file.RelativeFile.Replace('\\', '/') });
            });

        Add("material_graph.get",
            "Opens a material graph and reads it: the graph as its file writes it (with unsaved changes), its errors and warnings, its cost (added_instructions is null before a compilation), whether it has unsaved changes and why it is read only.",
            graph,
            "\"graph\"",
            readOnly: true,
            call =>
            {
                MaterialGraphPanel panel = Open(call, host, out string fullPath);
                panel.Update();
                using var document = JsonDocument.Parse(MaterialGraphJsonSerializer.Save(panel.ToGraph()));
                bool modified = host.TryGetMaterialGraphHistoryContext(fullPath, out EditorHistoryContext context)
                    && EditorDirtyStateService.Current.IsDirty(context);
                call.Succeed(new
                {
                    graph = document.RootElement.Clone(),
                    messages = panel.Messages,
                    cost = Cost(panel),
                    modified,
                    read_only = panel.ReadOnlyReason,
                });
            });

        Add("material_graph.add_node",
            "Adds a node of a type (uv, time, vertex_color, world_position, fresnel, number, color, texture, panner, noise, add, subtract, multiply, lerp, invert, saturate, step, smoothstep, split, combine) and returns its id. A setting gets its name and its key. One entry in the graph history.",
            graph + ",\"type\":{\"type\":\"string\"},\"position\":{\"type\":\"array\",\"items\":{\"type\":\"number\"},\"minItems\":2,\"maxItems\":2}",
            "\"graph\",\"type\"",
            readOnly: false,
            call =>
            {
                RequireEditable(host);
                Vector2? position = ReadPosition(call);
                MaterialGraphPanel panel = Open(call, host, out _);
                Require(panel.TryAddNode(call.GetString("type", 64), position ?? panel.PositionBelowTheNodes(), out string node, out string error), error);
                call.Succeed(new { node });
            });

        Add("material_graph.remove_node",
            "Removes a node and its wires; the surface node cannot be removed. One entry in the graph history.",
            graph + ",\"node\":" + NodeArgument,
            "\"graph\",\"node\"",
            readOnly: false,
            call =>
            {
                RequireEditable(host);
                MaterialGraphPanel panel = Open(call, host, out _);
                Require(panel.TryRemoveNode(call.GetString("node", 64), out string error), error);
                call.Succeed(new { removed = true });
            });

        Add("material_graph.connect",
            "Wires an output to an input, by the stable names of the ports ('value', 'color', 'uv'... as the file writes them). 'output' can be left out when the node has one. A second wire on an input replaces the first one. A wire the graph cannot generate is refused. One entry in the graph history.",
            graph + ",\"from\":" + NodeArgument + ",\"output\":{\"type\":\"string\"},\"to\":" + NodeArgument + ",\"input\":{\"type\":\"string\"}",
            "\"graph\",\"from\",\"to\",\"input\"",
            readOnly: false,
            call =>
            {
                RequireEditable(host);
                MaterialGraphPanel panel = Open(call, host, out _);
                Require(panel.TryConnect(call.GetString("from", 64), call.GetOptionalString("output", 64), call.GetString("to", 64), call.GetString("input", 64), out string error), error);
                call.Succeed(new { connected = true });
            });

        Add("material_graph.disconnect",
            "Removes the wire that feeds an input. One entry in the graph history.",
            graph + ",\"to\":" + NodeArgument + ",\"input\":{\"type\":\"string\"}",
            "\"graph\",\"to\",\"input\"",
            readOnly: false,
            call =>
            {
                RequireEditable(host);
                MaterialGraphPanel panel = Open(call, host, out _);
                Require(panel.TryDisconnect(call.GetString("to", 64), call.GetString("input", 64), out string error), error);
                call.Succeed(new { disconnected = true });
            });

        Add("material_graph.set_value",
            "Sets a value of a node, written as in the file. property: name, default (a number, or {r,g,b,a} for a colour), min, max, empty_texture, filter, wrap, surface, two_sided (surface node) or input.<port> for a typed value. A null value removes a bound or a typed value. One entry in the graph history.",
            graph + ",\"node\":" + NodeArgument + ",\"property\":{\"type\":\"string\"},\"value\":{}",
            "\"graph\",\"node\",\"property\",\"value\"",
            readOnly: false,
            call =>
            {
                RequireEditable(host);
                JToken value = ReadValue(call);
                MaterialGraphPanel panel = Open(call, host, out _);
                Require(panel.TrySetValue(call.GetString("node", 64), call.GetString("property", 128), value, out string error), error);
                call.Succeed(new { set = true });
            });

        Add("material_graph.apply",
            "Compiles the graph for its preview and waits: applied is false when the graph cannot be compiled, and messages tell why. Writes no file of the project.",
            graph,
            "\"graph\"",
            readOnly: false,
            call =>
            {
                RequireEditable(host);
                MaterialGraphPanel panel = Open(call, host, out _);
                var before = panel.AppliedBuild;
                bool applied = panel.Apply();
                panel.CompleteApply();
                call.Succeed(new { applied = applied && !ReferenceEquals(before, panel.AppliedBuild), messages = panel.Messages, cost = Cost(panel) });
            });

        Add("material_graph.save",
            "Saves the graph, waits for its effect and answers what was written. Nothing is asked: generated files changed by hand are kept and listed in edited_by_hand, refusal tells why files of another graph were left, errors why the graph does not compile.",
            graph,
            "\"graph\"",
            readOnly: false,
            call =>
            {
                RequireEditable(host);
                MaterialGraphPanel panel = Open(call, host, out _);
                if (!host.SaveMaterialGraph(panel, out string error))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.Failed, error ?? "The graph was not saved.");
                }

                MaterialGraphGeneration generation = panel.LastGeneration;
                call.Succeed(new
                {
                    saved = true,
                    written = generation?.Result.Written.Select(file => file.Replace('\\', '/')) ?? [],
                    edited_by_hand = generation?.Result.EditedByHand.Select(file => file.Replace('\\', '/')) ?? [],
                    refusal = generation?.Result.Refusal,
                    errors = (generation?.Build.Errors.Select(problem => problem.Message) ?? [])
                        .Concat(panel.GenerationFailure is { } failure ? [failure] : Array.Empty<string>()),
                });
            });
    }

    /// <summary>The full path of a graph file of the project, which must be there.</summary>
    public static string ResolveGraph(IEditorRemoteHost host, string reference)
    {
        if (string.IsNullOrWhiteSpace(host.ProjectDirectory))
        {
            throw new RemoteRefusedException(RemoteErrorReasons.NotFound, "No project is open.");
        }

        if (!EditorRemoteValidation.TryResolveInsideProject(host.ProjectDirectory, reference.Replace('\\', '/'), out string fullPath, out string linkPath))
        {
            throw linkPath != null
                ? EditorRemoteValidation.LinkRefusal(reference, linkPath)
                : new RemoteArgumentException($"'{reference}' is not a file inside the project.");
        }

        if (!fullPath.EndsWith(Constants.FileNameExtensions.MaterialGraph, StringComparison.OrdinalIgnoreCase))
        {
            throw new RemoteArgumentException($"'{reference}' is not a .materialgraph file.");
        }

        return File.Exists(fullPath)
            ? fullPath
            : throw new RemoteRefusedException(RemoteErrorReasons.NotFound, $"'{reference}' does not exist.");
    }

    private static MaterialGraphPanel Open(RemoteCall call, IEditorRemoteHost host, out string fullPath)
    {
        string reference = call.GetString("graph", 260);
        fullPath = ResolveGraph(host, reference);
        return host.OpenMaterialGraph(fullPath)
            ?? throw new RemoteRefusedException(RemoteErrorReasons.Failed, $"'{reference}' could not be opened: see logs.read.");
    }

    private static void Require(bool done, string error)
    {
        if (!done)
        {
            throw new RemoteArgumentException(error);
        }
    }

    private static object Cost(MaterialGraphPanel panel) => new
    {
        added_instructions = panel.AppliedBuild?.AddedInstructions,
        textures = panel.TextureCount,
        settings = panel.SettingCount,
    };

    private static Vector2? ReadPosition(RemoteCall call)
    {
        if (!call.HasArgument("position"))
        {
            return null;
        }

        JsonElement position = call.GetArgument("position");
        if (position.ValueKind != JsonValueKind.Array || position.GetArrayLength() != 2
            || position.EnumerateArray().Any(part => part.ValueKind != JsonValueKind.Number || !float.IsFinite((float)part.GetDouble())))
        {
            throw new RemoteArgumentException("'position' is [x, y].");
        }

        return new Vector2((float)position[0].GetDouble(), (float)position[1].GetDouble());
    }

    // Null when the argument is null or left out.
    private static JToken ReadValue(RemoteCall call)
    {
        if (!call.HasArgument("value"))
        {
            return JValue.CreateNull();
        }

        string raw = call.GetArgument("value").GetRawText();
        if (Encoding.UTF8.GetByteCount(raw) > EditorRemoteValidation.MaxPropertyTextLength)
        {
            throw new RemoteArgumentException($"A value is limited to {EditorRemoteValidation.MaxPropertyTextLength} characters.");
        }

        return JsonHelper.ParseToken(raw);
    }
}
