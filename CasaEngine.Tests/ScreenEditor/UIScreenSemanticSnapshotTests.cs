using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using Xunit;

namespace CasaEngine.Tests.ScreenEditor;

public sealed class UIScreenSemanticSnapshotTests
{
    // An unchanged snapshot is what makes a save replay the original bytes (UIScreenDocumentFileWriter).
    [Fact]
    public void UndoingTheFirstAssignmentOfAProperty_LeavesTheSnapshotUnchanged()
    {
        var document = new UIScreenDocument();
        var root = new UIScreenNode("Window");
        document.SetRoot(root);
        string before = UIScreenSemanticSnapshot.Compute(document);
        var command = new SetPropertyCommand(root, "Width", "120");

        command.Execute();
        Assert.NotEqual(before, UIScreenSemanticSnapshot.Compute(document));
        command.Undo();

        Assert.Equal(before, UIScreenSemanticSnapshot.Compute(document));
    }
}
