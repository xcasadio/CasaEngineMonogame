#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Remote;

/// <summary>
/// Remote commands on the handles of a component (ADR-0398). A drag is three commands, so that a client can capture the view while
/// it is open. Every answer is immediate. The commands that edit are refused during Play.
/// </summary>
internal static class EditorRemoteHandleCommands
{
    public const string ListMethod = "viewport.handles";
    public const string SelectMethod = "viewport.handle_select";
    public const string BeginMethod = "viewport.handle_drag_begin";
    public const string MoveMethod = "viewport.handle_drag_move";
    public const string EndMethod = "viewport.handle_drag_end";
    public const string ActionMethod = "viewport.handle_action";

    private const string ComponentProperties =
        "\"entity_id\":{\"type\":\"string\",\"description\":\"GUID\"},\"component_id\":{\"type\":\"string\",\"description\":\"GUID\"}";

    private const string HandleProperties =
        "\"kind\":{\"type\":\"string\",\"description\":\"Kind given by viewport.handles, for instance 'point'.\"},\"index\":{\"type\":\"integer\",\"minimum\":0}";

    private const string VectorSchema = "{\"type\":\"array\",\"items\":{\"type\":\"number\"},\"minItems\":3,\"maxItems\":3";

    private const int MaxNameLength = 64;

    public static void Register(EditorRemoteCommandRegistry registry, IEditorRemoteHost host, IEditorRemoteHandleHost handles)
    {
        registry.Register(new EditorRemoteCommand(
            ListMethod,
            "Lists the viewport handles of a component, such as the points of a curve, and its actions with their availability.",
            Schema(ComponentProperties, "\"entity_id\",\"component_id\""),
            readOnly: true,
            destructive: false,
            call => List(call, host, handles)));

        registry.Register(new EditorRemoteCommand(
            SelectMethod,
            "Selects a component and one of its handles. Without kind and index, no handle stays selected.",
            Schema(ComponentProperties + "," + HandleProperties, "\"entity_id\",\"component_id\""),
            readOnly: false,
            destructive: false,
            call => Select(call, host, handles)));

        registry.Register(new EditorRemoteCommand(
            BeginMethod,
            "Starts dragging a handle. Follow with viewport.handle_drag_move and viewport.handle_drag_end; the drag is cancelled after 30 seconds without a drag command, or by a press of the left button in the view.",
            Schema(ComponentProperties + "," + HandleProperties, "\"entity_id\",\"component_id\",\"kind\",\"index\""),
            readOnly: false,
            destructive: false,
            call => Begin(call, host, handles)));

        registry.Register(new EditorRemoteCommand(
            MoveMethod,
            "Moves the dragged handle to a world position, or by a total world delta counted from the start of the drag. Give one of the two.",
            Schema(
                "\"position\":" + VectorSchema + ",\"description\":\"World position.\"},\"delta\":" + VectorSchema
                    + ",\"description\":\"Total world delta since viewport.handle_drag_begin.\"}",
                string.Empty),
            readOnly: false,
            destructive: false,
            call => Move(call, host, handles)));

        registry.Register(new EditorRemoteCommand(
            EndMethod,
            "Ends the drag: commit true keeps it as one undoable entry, commit false puts the start back.",
            Schema("\"commit\":{\"type\":\"boolean\"}", "\"commit\""),
            readOnly: false,
            destructive: false,
            call => End(call, host, handles)));

        registry.Register(new EditorRemoteCommand(
            ActionMethod,
            "Runs an action listed by viewport.handles, such as 'insert_after' or 'delete', on a handle or on the selected one. Undoable.",
            Schema(ComponentProperties + ",\"action\":{\"type\":\"string\"}," + HandleProperties, "\"entity_id\",\"component_id\",\"action\""),
            readOnly: false,
            destructive: false,
            call => RunAction(call, host, handles)));
    }

    private static void List(EditorRemoteCall call, IEditorRemoteHost host, IEditorRemoteHandleHost handles)
    {
        RequireOnly(call, "entity_id", "component_id");
        EntityComponent component = RequireComponent(call, host);
        var handleList = new List<EditorRemoteHandle>();
        var actionList = new List<EditorRemoteHandleAction>();
        if (!handles.TryDescribeHandles(component, handleList, actionList, out ViewportHandleId? selected, out string error))
        {
            throw Refused(RemoteErrorReasons.NotFound, error);
        }

        call.Succeed(new
        {
            handles = handleList.ConvertAll(item => new
            {
                kind = item.Handle.Id.Kind,
                index = item.Handle.Id.Index,
                label = EditorRemoteWorldModel.Truncate(item.Label),
                world_position = ToJson(item.Handle.WorldPosition),
                screen_position = item.ScreenPosition is { } screen ? new[] { screen.X, screen.Y } : null,
                can_move = item.Handle.CanMove,
            }),
            actions = actionList.ConvertAll(item => new { id = item.Id, label = item.Label, enabled = item.IsEnabled, reason = item.Reason }),
            selected = ToJson(selected),
        });
    }

    private static void Select(EditorRemoteCall call, IEditorRemoteHost host, IEditorRemoteHandleHost handles)
    {
        RequireEditable(host);
        RequireOnly(call, "entity_id", "component_id", "kind", "index");
        EntityComponent component = RequireComponent(call, host);
        ViewportHandleId? handle = ReadOptionalHandle(call);
        if (!handles.TrySelectHandle(component, handle, out string error))
        {
            throw Refused(RemoteErrorReasons.NotFound, error);
        }

        call.Succeed(new { selected = ToJson(handle) });
    }

    private static void Begin(EditorRemoteCall call, IEditorRemoteHost host, IEditorRemoteHandleHost handles)
    {
        RequireEditable(host);
        RequireOnly(call, "entity_id", "component_id", "kind", "index");
        EntityComponent component = RequireComponent(call, host);
        ViewportHandleId handle = ReadHandle(call);
        if (!handles.TryBeginHandleDrag(component, handle, out Vector3 start, out string error))
        {
            throw Refused(RemoteErrorReasons.InvalidArgument, error);
        }

        call.Succeed(new { start_position = ToJson(start) });
    }

    private static void Move(EditorRemoteCall call, IEditorRemoteHost host, IEditorRemoteHandleHost handles)
    {
        RequireEditable(host);
        RequireOnly(call, "position", "delta");
        if (call.HasArgument("position") == call.HasArgument("delta"))
        {
            throw new EditorRemoteArgumentException("Give either 'position' or 'delta'.");
        }

        bool isDelta = call.HasArgument("delta");
        Vector3 value = ReadVector(call, isDelta ? "delta" : "position");
        RequireDrag(handles);
        Vector3 delta = isDelta ? value : value - handles.HandleDragStart;
        if (!IsFinite(delta))
        {
            throw new EditorRemoteArgumentException("The position is too far from the start of the drag.");
        }

        if (!handles.TryMoveHandleDrag(delta, out Vector3 reached, out string error))
        {
            throw Refused(RemoteErrorReasons.Failed, error);
        }

        call.Succeed(new { world_position = ToJson(reached) });
    }

    private static void End(EditorRemoteCall call, IEditorRemoteHost host, IEditorRemoteHandleHost handles)
    {
        RequireEditable(host);
        RequireOnly(call, "commit");
        call.GetArgument("commit");
        bool commit = call.GetOptionalBool("commit", false);
        RequireDrag(handles);
        bool changed = handles.EndHandleDrag(commit, out string description);
        if (changed)
        {
            host.RefreshWorldViews();
        }

        call.Succeed(new { changed, description = EditorRemoteWorldModel.Truncate(description) });
    }

    private static void RunAction(EditorRemoteCall call, IEditorRemoteHost host, IEditorRemoteHandleHost handles)
    {
        RequireEditable(host);
        RequireOnly(call, "entity_id", "component_id", "action", "kind", "index");
        EntityComponent component = RequireComponent(call, host);
        string action = call.GetString("action", MaxNameLength);
        ViewportHandleId? handle = ReadOptionalHandle(call);
        bool changed = handles.TryExecuteHandleAction(component, action, handle, out ViewportHandleId? newSelection, out string error);
        if (!changed && !string.IsNullOrEmpty(error))
        {
            throw Refused(RemoteErrorReasons.InvalidArgument, error);
        }

        if (changed)
        {
            host.RefreshWorldViews();
        }

        call.Succeed(new { changed, selected = ToJson(newSelection) });
    }

    private static string Schema(string properties, string required)
        => "{\"type\":\"object\",\"properties\":{" + properties + "}"
            + (required.Length == 0 ? string.Empty : ",\"required\":[" + required + "]")
            + ",\"additionalProperties\":false}";

    private static void RequireEditable(IEditorRemoteHost host)
    {
        if (host.IsPlaySessionActive)
        {
            throw Refused(RemoteErrorReasons.PlayModeActive, "The editor is in play mode: call play.stop first.");
        }
    }

    private static void RequireDrag(IEditorRemoteHandleHost handles)
    {
        if (!handles.IsRemoteHandleDragOpen)
        {
            throw Refused(RemoteErrorReasons.NotFound, $"No handle drag is open, or it was cancelled: call {BeginMethod} first.");
        }
    }

    // A misspelt argument would otherwise be ignored, and 'delta' or 'kind' would silently take another meaning.
    private static void RequireOnly(EditorRemoteCall call, params string[] names)
    {
        if (call.Request.Params is not { ValueKind: JsonValueKind.Object } parameters)
        {
            return;
        }

        foreach (JsonProperty property in parameters.EnumerateObject())
        {
            if (Array.IndexOf(names, property.Name) < 0)
            {
                throw new EditorRemoteArgumentException($"Unknown argument '{EditorRemoteWorldModel.Truncate(property.Name)}'.");
            }
        }
    }

    private static EntityComponent RequireComponent(EditorRemoteCall call, IEditorRemoteHost host)
    {
        Guid entityId = call.GetGuid("entity_id");
        Guid componentId = call.GetGuid("component_id");
        Entity entity = EditorRemoteReadCommands.RequireEntity(host, entityId);
        return EditorRemoteWorldModel.FindComponent(entity, componentId)
            ?? throw Refused(RemoteErrorReasons.NotFound, $"No component {componentId} on entity {entityId}.");
    }

    private static ViewportHandleId? ReadOptionalHandle(EditorRemoteCall call)
        => call.HasArgument("kind") || call.HasArgument("index") ? ReadHandle(call) : null;

    private static ViewportHandleId ReadHandle(EditorRemoteCall call)
        => new(call.GetString("kind", MaxNameLength), (int)call.GetLong("index", 0, int.MaxValue));

    private static Vector3 ReadVector(EditorRemoteCall call, string name)
    {
        JsonElement value = call.GetArgument(name);
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3)
        {
            throw new EditorRemoteArgumentException($"Argument '{name}' must be [x, y, z].");
        }

        return new Vector3(ReadFloat(value[0], name), ReadFloat(value[1], name), ReadFloat(value[2], name));
    }

    private static float ReadFloat(JsonElement value, string name)
    {
        // A number too large for a float is read as infinity.
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetSingle(out float number) || !float.IsFinite(number))
        {
            throw new EditorRemoteArgumentException($"Argument '{name}' must hold three finite numbers.");
        }

        return number;
    }

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    private static float[] ToJson(Vector3 value) => [value.X, value.Y, value.Z];

    private static object? ToJson(ViewportHandleId? handle) => handle is { } id ? new { kind = id.Kind, index = id.Index } : null;

    private static EditorRemoteRefusedException Refused(string reason, string message) => new(reason, message);
}
