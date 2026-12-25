#nullable enable
using System.Text.Json;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Editor.ViewportHandles;
using Microsoft.Xna.Framework;
using Xunit;
using CasaEngine.Remote;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>ADR-0398: the arguments, answers and refusals of the handle commands, with a stand-in for the viewport.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorRemoteHandleCommandsTests
{
    private readonly RemoteTestHost _host;
    private readonly HandleHost _handles = new();
    private readonly RemoteDispatcher _dispatcher;
    private readonly RemoteCommandRegistry _registry = new();
    private readonly Entity _entity;
    private readonly FakeHandleComponent _component = new();

    public EditorRemoteHandleCommandsTests()
    {
        var world = new World { Name = "Level" };
        _entity = new Entity { Name = "Curve", RootComponent = _component };
        world.AddEntity(_entity);
        world.Update(0f);
        _host = new RemoteTestHost { CurrentWorld = world };
        EditorRemoteHandleCommands.Register(_registry, _host, _handles);
        _dispatcher = new RemoteDispatcher(_registry);
    }

    private sealed class HandleHost : IEditorRemoteHandleHost
    {
        public List<string> Calls { get; } = new();

        public string? Error { get; set; }

        public bool Changes { get; set; } = true;

        public bool IsRemoteHandleDragOpen { get; set; }

        public Vector3 HandleDragStart { get; } = new(1f, 2f, 3f);

        public bool TryDescribeHandles(
            EntityComponent component, List<EditorRemoteHandle> handles, List<EditorRemoteHandleAction> actions, out ViewportHandleId? selected, out string error)
        {
            selected = FakeHandleTarget.Point(1);
            error = Error ?? string.Empty;
            handles.Add(new EditorRemoteHandle(new ViewportHandle(FakeHandleTarget.Point(0), new Vector3(1f, 2f, 3f), ViewportHandleStyle.Primary, true), "Point 0", new Vector2(10f, 20f)));
            handles.Add(new EditorRemoteHandle(new ViewportHandle(FakeHandleTarget.Point(1), Vector3.Zero, ViewportHandleStyle.Primary, false), "Point 1", null));
            actions.Add(new EditorRemoteHandleAction("delete", "Delete", false, "two points are needed"));
            return Error == null;
        }

        public bool TrySelectHandle(EntityComponent component, ViewportHandleId? handle, out string error)
        {
            Calls.Add($"select {handle?.Kind ?? "-"} {handle?.Index}");
            error = Error ?? string.Empty;
            return Error == null;
        }

        public bool TryBeginHandleDrag(EntityComponent component, ViewportHandleId handle, out Vector3 start, out string error)
        {
            start = HandleDragStart;
            error = Error ?? string.Empty;
            IsRemoteHandleDragOpen = Error == null;
            return Error == null;
        }

        public bool TryMoveHandleDrag(Vector3 totalDelta, out Vector3 reached, out string error)
        {
            Calls.Add($"move {totalDelta.X} {totalDelta.Y} {totalDelta.Z}");
            reached = HandleDragStart + totalDelta;
            error = Error ?? string.Empty;
            return Error == null;
        }

        public bool EndHandleDrag(bool commit, out string description)
        {
            Calls.Add($"end {commit}");
            description = "Move Point 1";
            IsRemoteHandleDragOpen = false;
            return commit && Changes;
        }

        public bool TryExecuteHandleAction(EntityComponent component, string actionId, ViewportHandleId? handle, out ViewportHandleId? newSelection, out string error)
        {
            Calls.Add($"action {actionId} {handle?.Index}");
            newSelection = FakeHandleTarget.Point(2);
            error = Error ?? string.Empty;
            return Error == null && Changes;
        }
    }

    private RemoteResponse Call(string method, string parameters = "{}")
    {
        parameters = parameters.Replace("$ids", $"\"entity_id\":\"{_entity.Id}\",\"component_id\":\"{_component.Id}\"");
        using JsonDocument document = JsonDocument.Parse(parameters);
        var call = new RemoteCall(new RemoteRequest { Id = 1, Method = method, Params = document.RootElement.Clone() });
        _dispatcher.ExecuteNow(call);
        Assert.True(call.IsCompleted, $"'{method}' did not answer at once.");
#pragma warning disable xUnit1031 // The call is completed: the read does not block.
        return call.Completion.Result;
#pragma warning restore xUnit1031
    }

    private static JsonElement Ok(RemoteResponse response)
    {
        Assert.True(response.Error == null, response.Error?.ToString());
        return response.Result!.Value;
    }

    private static string AssertRefused(RemoteResponse response, string reason)
    {
        Assert.NotNull(response.Error);
        Assert.Equal(reason, response.Error!.Data?.Reason);
        return response.Error.Message;
    }

    private static float[] Vector(JsonElement value) => value.EnumerateArray().Select(item => item.GetSingle()).ToArray();

    [Fact]
    public void SixCommands_AreRegistered_AndOnlyTheListIsReadOnly()
    {
        Assert.Equal(
            ["viewport.handles", "viewport.handle_select", "viewport.handle_drag_begin", "viewport.handle_drag_move", "viewport.handle_drag_end", "viewport.handle_action"],
            _registry.Commands.Select(command => command.Name));
        Assert.Equal(["viewport.handles"], _registry.Commands.Where(command => command.ReadOnly).Select(command => command.Name));
    }

    [Fact]
    public void Handles_DescribesHandlesActionsAndSelection()
    {
        JsonElement result = Ok(Call("viewport.handles", "{$ids}"));

        JsonElement first = result.GetProperty("handles")[0];
        Assert.Equal("point", first.GetProperty("kind").GetString());
        Assert.Equal(0, first.GetProperty("index").GetInt32());
        Assert.Equal("Point 0", first.GetProperty("label").GetString());
        Assert.Equal([1f, 2f, 3f], Vector(first.GetProperty("world_position")));
        Assert.Equal([10f, 20f], Vector(first.GetProperty("screen_position")));
        Assert.True(first.GetProperty("can_move").GetBoolean());
        JsonElement second = result.GetProperty("handles")[1];
        Assert.True(!second.TryGetProperty("screen_position", out JsonElement screen) || screen.ValueKind == JsonValueKind.Null);
        JsonElement action = result.GetProperty("actions")[0];
        Assert.False(action.GetProperty("enabled").GetBoolean());
        Assert.Equal("two points are needed", action.GetProperty("reason").GetString());
        Assert.Equal(1, result.GetProperty("selected").GetProperty("index").GetInt32());
    }

    [Fact]
    public void AWholeDrag_GivesTheTotalDeltaToTheHost()
    {
        Assert.Equal([1f, 2f, 3f], Vector(Ok(Call("viewport.handle_drag_begin", "{$ids,\"kind\":\"point\",\"index\":1}")).GetProperty("start_position")));
        Ok(Call("viewport.handle_drag_move", "{\"delta\":[4,0,0]}"));
        Assert.Equal([5f, 2f, 3f], Vector(Ok(Call("viewport.handle_drag_move", "{\"position\":[5,2,3]}")).GetProperty("world_position")));
        JsonElement end = Ok(Call("viewport.handle_drag_end", "{\"commit\":true}"));

        Assert.Equal(["move 4 0 0", "move 4 0 0", "end True"], _handles.Calls);
        Assert.True(end.GetProperty("changed").GetBoolean());
        Assert.Equal("Move Point 1", end.GetProperty("description").GetString());
        Assert.Equal(1, _host.RefreshCount);
    }

    [Fact]
    public void ACancelledDrag_ChangesNothing()
    {
        _handles.IsRemoteHandleDragOpen = true;
        Assert.False(Ok(Call("viewport.handle_drag_end", "{\"commit\":false}")).GetProperty("changed").GetBoolean());
        Assert.Equal(["end False"], _handles.Calls);
        Assert.Equal(0, _host.RefreshCount);
    }

    [Theory]
    [InlineData("viewport.handle_drag_move", "{\"delta\":[1,0,0]}")]
    [InlineData("viewport.handle_drag_end", "{\"commit\":true}")]
    public void WithoutAnOpenDrag_TheRefusalNamesTheCommandToCall(string method, string parameters)
    {
        string message = AssertRefused(Call(method, parameters), RemoteErrorReasons.NotFound);
        Assert.Contains("viewport.handle_drag_begin", message);
        Assert.Empty(_handles.Calls);
    }

    [Theory]
    [InlineData("viewport.handles", "{}")]
    [InlineData("viewport.handles", "{$ids,\"kind\":\"point\"}")]
    [InlineData("viewport.handle_select", "{$ids,\"kind\":\"point\"}")]
    [InlineData("viewport.handle_select", "{$ids,\"index\":1}")]
    [InlineData("viewport.handle_select", "{$ids,\"kind\":\"point\",\"index\":-1}")]
    [InlineData("viewport.handle_drag_begin", "{$ids}")]
    [InlineData("viewport.handle_drag_move", "{}")]
    [InlineData("viewport.handle_drag_move", "{\"position\":[1,2,3],\"delta\":[1,2,3]}")]
    [InlineData("viewport.handle_drag_move", "{\"delta\":[1,2]}")]
    [InlineData("viewport.handle_drag_move", "{\"delta\":[1,2,\"3\"]}")]
    [InlineData("viewport.handle_drag_move", "{\"delta\":[1e60,0,0]}")]
    [InlineData("viewport.handle_drag_move", "{\"delta\":[1,0,0],\"snap\":true}")]
    [InlineData("viewport.handle_drag_end", "{}")]
    [InlineData("viewport.handle_drag_end", "{\"commit\":\"yes\"}")]
    [InlineData("viewport.handle_action", "{$ids}")]
    [InlineData("viewport.handle_action", "{$ids,\"action\":\"delete\",\"other\":1}")]
    public void WrongArguments_AreRefused_AndNothingIsDone(string method, string parameters)
    {
        _handles.IsRemoteHandleDragOpen = true;

        AssertRefused(Call(method, parameters), RemoteErrorReasons.InvalidArgument);

        Assert.Empty(_handles.Calls);
    }

    [Theory]
    [InlineData("viewport.handle_select", "{$ids}")]
    [InlineData("viewport.handle_drag_begin", "{$ids,\"kind\":\"point\",\"index\":1}")]
    [InlineData("viewport.handle_drag_move", "{\"delta\":[1,0,0]}")]
    [InlineData("viewport.handle_drag_end", "{\"commit\":true}")]
    [InlineData("viewport.handle_action", "{$ids,\"action\":\"delete\"}")]
    public void DuringPlay_TheEditsAreRefused(string method, string parameters)
    {
        _host.IsPlaySessionActive = true;
        _handles.IsRemoteHandleDragOpen = true;

        AssertRefused(Call(method, parameters), RemoteErrorReasons.PlayModeActive);
        Assert.Empty(_handles.Calls);
        Ok(Call("viewport.handles", "{$ids}"));
    }

    [Fact]
    public void AnUnknownComponent_IsNotFound()
        => AssertRefused(Call("viewport.handles", $"{{\"entity_id\":\"{_entity.Id}\",\"component_id\":\"{Guid.NewGuid()}\"}}"), RemoteErrorReasons.NotFound);

    [Fact]
    public void Select_WithAndWithoutHandle()
    {
        Assert.Equal(2, Ok(Call("viewport.handle_select", "{$ids,\"kind\":\"point\",\"index\":2}")).GetProperty("selected").GetProperty("index").GetInt32());
        JsonElement none = Ok(Call("viewport.handle_select", "{$ids}"));

        Assert.True(!none.TryGetProperty("selected", out JsonElement selected) || selected.ValueKind == JsonValueKind.Null);
        Assert.Equal(["select point 2", "select - "], _handles.Calls);
    }

    [Fact]
    public void AnAction_ReturnsTheNewSelection_AndARefusalItsReason()
    {
        JsonElement result = Ok(Call("viewport.handle_action", "{$ids,\"action\":\"insert_after\",\"kind\":\"point\",\"index\":1}"));
        Assert.True(result.GetProperty("changed").GetBoolean());
        Assert.Equal(2, result.GetProperty("selected").GetProperty("index").GetInt32());
        Assert.Equal(1, _host.RefreshCount);

        _handles.Error = "two points are needed";
        Assert.Equal("two points are needed", AssertRefused(Call("viewport.handle_action", "{$ids,\"action\":\"delete\"}"), RemoteErrorReasons.InvalidArgument));
        Assert.Equal(1, _host.RefreshCount);
    }
    [Fact]
    public void TheEditor_ServesTheSixCommandsWithItsOthers()
    {
        using var with = new EditorRemoteControl(_host, Path.GetTempPath(), handles: _handles);
        using var without = new EditorRemoteControl(_host, Path.GetTempPath());

        // The count is written in docs/editor/editor-remote-control.md.
        Assert.Equal(69, JsonSerializer.SerializeToElement(with.Registry.Describe()).EnumerateObject().First().Value.GetArrayLength());
        Assert.Equal(63, JsonSerializer.SerializeToElement(without.Registry.Describe()).EnumerateObject().First().Value.GetArrayLength());
    }
}
