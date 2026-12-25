#nullable enable
using System.Text.Json;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Editor.Remote;
using Xunit;
using CasaEngine.Remote;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0398: what the editor history does with an edit in progress that has no entry yet.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class InteractiveEditTests
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "interactive-edit-tests");
    private static readonly EditorHistoryContext OtherContext = new(EditorHistoryContextKind.Material, "interactive-edit-tests-other");

    private readonly EditorHistoryService _history = new();
    private readonly List<string> _log = new();

    public InteractiveEditTests()
    {
        _history.SetActiveContext(Context);
    }

    private sealed class Edit(List<string> log, string name = "cancel") : IEditorInteractiveEdit
    {
        public Action? WhenCancelled { get; set; }

        public string Description => "Move Point";

        public void Cancel()
        {
            log.Add(name);
            WhenCancelled?.Invoke();
        }
    }

    private void ExecuteEntry(string name = "do")
        => _history.Execute(Context, new EditorDelegateCommand(name, () => _log.Add(name), () => _log.Add("undo " + name)));

    [Fact]
    public void Execute_CancelsTheEditThenExecutes()
    {
        Assert.True(_history.BeginInteractiveEdit(new Edit(_log)));

        ExecuteEntry();

        Assert.Equal(["cancel", "do"], _log);
        Assert.False(_history.HasInteractiveEdit);
        Assert.True(_history.CanUndo);
    }

    [Fact]
    public void Execute_OnAnotherContext_CancelsTheEditToo()
    {
        _history.BeginInteractiveEdit(new Edit(_log));

        _history.Execute(OtherContext, new EditorDelegateCommand("other", () => _log.Add("other"), () => { }));

        Assert.Equal(["cancel", "other"], _log);
    }

    [Fact]
    public void Undo_CancelsTheEditOnly_ThenUndoesTheEntryTheNextTime()
    {
        ExecuteEntry();
        _history.BeginInteractiveEdit(new Edit(_log));

        Assert.True(_history.Undo());
        Assert.Equal(["do", "cancel"], _log);
        Assert.True(_history.CanUndo);

        Assert.True(_history.Undo());
        Assert.Equal(["do", "cancel", "undo do"], _log);
    }

    [Fact]
    public void Redo_CancelsTheEditOnly()
    {
        ExecuteEntry();
        _history.Undo();
        _history.BeginInteractiveEdit(new Edit(_log));
        _log.Clear();

        Assert.True(_history.Redo());

        Assert.Equal(["cancel"], _log);
        Assert.True(_history.CanRedo);
    }

    [Fact]
    public void Clear_CancelsTheEditThenClears()
    {
        ExecuteEntry();
        bool couldUndoWhenCancelled = false;
        _history.BeginInteractiveEdit(new Edit(_log) { WhenCancelled = () => couldUndoWhenCancelled = _history.CanUndo });

        _history.Clear(Context);

        Assert.True(couldUndoWhenCancelled);
        Assert.False(_history.CanUndo);
        Assert.False(_history.HasInteractiveEdit);
    }

    [Fact]
    public void Suspending_CancelsTheEditFirst_AndRefusesANewOne()
    {
        bool suspendedWhenCancelled = true;
        _history.BeginInteractiveEdit(new Edit(_log) { WhenCancelled = () => suspendedWhenCancelled = _history.IsSuspended });

        _history.IsSuspended = true;

        Assert.Equal(["cancel"], _log);
        Assert.False(suspendedWhenCancelled);
        Assert.False(_history.BeginInteractiveEdit(new Edit(_log)));
        Assert.False(_history.HasInteractiveEdit);
    }

    [Fact]
    public void ARefusedExecuteWhileSuspended_HasNoEditToCancel()
    {
        _history.IsSuspended = true;

        ExecuteEntry();

        Assert.Empty(_log);
        Assert.False(_history.CanUndo);
    }

    [Fact]
    public void BeginASecondEdit_CancelsTheFirst()
    {
        _history.BeginInteractiveEdit(new Edit(_log, "first"));
        _history.BeginInteractiveEdit(new Edit(_log, "second"));

        Assert.Equal(["first"], _log);
        Assert.True(_history.HasInteractiveEdit);
    }

    [Fact]
    public void End_ForgetsTheEditWithoutCancelling_AndIgnoresAnotherOne()
    {
        var edit = new Edit(_log);
        _history.BeginInteractiveEdit(edit);

        _history.EndInteractiveEdit(new Edit(_log));
        Assert.True(_history.HasInteractiveEdit);

        _history.EndInteractiveEdit(edit);
        Assert.False(_history.HasInteractiveEdit);
        Assert.False(_history.CancelInteractiveEdit());
        Assert.Empty(_log);
    }

    [Fact]
    public void Cancel_CalledAgainFromTheCancellation_DoesNothing()
    {
        bool cancelledAgain = true;
        _history.BeginInteractiveEdit(new Edit(_log) { WhenCancelled = () => cancelledAgain = _history.CancelInteractiveEdit() });

        Assert.True(_history.CancelInteractiveEdit());

        Assert.False(cancelledAgain);
        Assert.Equal(["cancel"], _log);
    }

    [Fact]
    public void WithoutAnEdit_UndoAndRedoAreUnchanged()
    {
        Assert.False(_history.Undo());
        Assert.False(_history.Redo());

        ExecuteEntry();
        Assert.True(_history.Undo());
        Assert.True(_history.Redo());
        Assert.Equal(["do", "undo do", "do"], _log);
    }

    [Theory]
    [InlineData("history.undo")]
    [InlineData("history.redo")]
    public void TheRemoteHistoryCommands_CancelTheEditOnly(string method)
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-interactive-edit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        EditorHistoryService history = EditorHistoryService.Current;
        history.IsSuspended = false;
        history.Remove(EditorRemoteEditCommands.WorldContext);
        var host = new RemoteTestHost { ProjectDirectory = directory, CurrentWorld = new World { Name = "Level" } };
        var control = new EditorRemoteControl(host, Path.Combine(directory, "discovery"));
        try
        {
            EditorHistoryStack stack = history.GetOrCreate(EditorRemoteEditCommands.WorldContext);
            history.Execute(EditorRemoteEditCommands.WorldContext, new EditorDelegateCommand("a", () => { }, () => _log.Add("undo a")));
            history.Execute(EditorRemoteEditCommands.WorldContext, new EditorDelegateCommand("b", () => { }, () => { }));
            stack.Undo();
            history.BeginInteractiveEdit(new Edit(_log));

            var call = new RemoteCall(new RemoteRequest { Id = 1, Method = method });
            control.Dispatcher.Enqueue(call);
            control.Pump();

            RemoteResponse response = call.Completion.Result;
            Assert.True(response.Error == null, response.Error?.ToString());
            JsonElement result = response.Result!.Value;
            Assert.False(result.GetProperty("done").GetBoolean());
            Assert.True(result.GetProperty("cancelled_edit").GetBoolean());
            Assert.Equal(["cancel"], _log);
            Assert.Equal("a", stack.UndoDescription);
            Assert.Equal("b", stack.RedoDescription);
        }
        finally
        {
            control.Dispose();
            history.Remove(EditorRemoteEditCommands.WorldContext);
            Directory.Delete(directory, recursive: true);
        }
    }
}
