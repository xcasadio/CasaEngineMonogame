#nullable enable
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>A command that holds a resource gives it back when the history forgets it, once, and never while it can still run.</summary>
public sealed class EditorHistoryDroppedCommandTests
{
    private sealed class HoldingCommand : IEditorCommand, IDisposable
    {
        public string Description => "Hold";

        public int DisposeCount { get; private set; }

        public void Execute() => Assert.Equal(0, DisposeCount);

        public void Undo() => Assert.Equal(0, DisposeCount);

        public void Dispose() => DisposeCount++;
    }

    private readonly HoldingCommand _first = new();
    private readonly HoldingCommand _second = new();

    [Fact]
    public void ANewCommand_DropsTheUndoneOnes()
    {
        var stack = new EditorHistoryStack();
        stack.Execute(_first);
        stack.Undo();
        stack.Redo();
        stack.Undo();
        Assert.Equal(0, _first.DisposeCount);

        stack.Execute(_second);

        Assert.Equal(1, _first.DisposeCount);
        Assert.Equal(0, _second.DisposeCount);
    }

    [Fact]
    public void AFullStack_DropsTheOldest()
    {
        var stack = new EditorHistoryStack(capacity: 1);
        stack.Execute(_first);
        stack.Execute(_second);

        Assert.Equal(1, _first.DisposeCount);
        Assert.Equal(0, _second.DisposeCount);
    }

    [Fact]
    public void Clear_DropsTheCommandsOfATransactionToo()
    {
        var stack = new EditorHistoryStack();
        stack.BeginTransaction("Both");
        stack.Execute(_first);
        stack.Execute(_second);
        stack.CommitTransaction();

        stack.Clear();

        Assert.Equal(1, _first.DisposeCount);
        Assert.Equal(1, _second.DisposeCount);
    }

    [Fact]
    public void ACancelledTransaction_DropsItsCommands_AfterTheirUndo()
    {
        var stack = new EditorHistoryStack();
        stack.BeginTransaction("Cancelled");
        stack.Execute(_first);
        stack.CancelTransaction();

        Assert.Equal(1, _first.DisposeCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AContextThatIsRemoved_DropsItsCommands(bool isRemovedAlone)
    {
        var history = new EditorHistoryService();
        var context = new EditorHistoryContext(EditorHistoryContextKind.World, "dropped-command-tests");
        history.Execute(context, _first);

        if (isRemovedAlone)
        {
            history.Remove(context);
        }
        else
        {
            history.ClearAll();
        }

        Assert.Equal(1, _first.DisposeCount);
    }
}
