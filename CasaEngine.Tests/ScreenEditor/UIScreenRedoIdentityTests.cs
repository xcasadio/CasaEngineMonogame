using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Toolbox;
using Xunit;

namespace CasaEngine.Tests.ScreenEditor;

/// <summary>
/// A redo puts back the same node objects, so the later commands of the history, which hold them, still apply.
/// </summary>
public class UIScreenRedoIdentityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Add_ThenAPropertyEdit_SurvivesUndoAllAndRedoAll(bool wrapsTheRoot)
    {
        var (document, root) = NewDocument(wrapsTheRoot ? "TextBlock" : "StackPanel");
        var command = new AddNodeCommand(document, Entry("Button"), wrapsTheRoot ? root : null);

        AssertIdentitySurvives(document, command, () => command.CreatedNode!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Duplicate_ThenAPropertyEdit_SurvivesUndoAllAndRedoAll(bool wrapsTheRoot)
    {
        var (document, root) = NewDocument("StackPanel");
        var child = new UIScreenNode("Button") { Name = "btn1" };
        root.AddChild(child);
        var command = new DuplicateNodeCommand(document, wrapsTheRoot ? root.Id : child.Id);

        AssertIdentitySurvives(document, command, () => command.CreatedNode!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Paste_ThenAPropertyEdit_SurvivesUndoAllAndRedoAll(bool wrapsTheRoot)
    {
        var (document, root) = NewDocument("StackPanel");
        var child = new UIScreenNode("Button") { Name = "btn1" };
        root.AddChild(child);
        var command = new PasteNodeCommand(document, child.DeepClone(), wrapsTheRoot ? null : child.Id);

        AssertIdentitySurvives(document, command, () => command.InsertedNode);
    }

    private static void AssertIdentitySurvives(UIScreenDocument document, IUIScreenCommand command, Func<UIScreenNode> created)
    {
        var history = new UICommandStack();
        history.Execute(command);
        var node = created();
        var id = node.Id;
        var rootAfterInsert = document.Root!;
        history.Execute(new SetPropertyCommand(node, "Margin", "4"));

        history.Undo();
        history.Undo();
        Assert.Null(document.FindNode(id));
        history.Redo();
        history.Redo();

        Assert.Same(rootAfterInsert, document.Root);
        var redone = document.FindNode(id);
        Assert.NotNull(redone);
        Assert.True(redone.TryGetProperty("Margin", out var margin));
        Assert.Equal("4", margin!.SerializedValue);
    }

    private static (UIScreenDocument Document, UIScreenNode Root) NewDocument(string rootType)
    {
        var root = new UIScreenNode(rootType) { Name = "root" };
        var document = new UIScreenDocument();
        document.SetRoot(root);
        return (document, root);
    }

    private static UIControlRegistryEntry Entry(string controlType) =>
        UIControlRegistry.Default.TryGet(controlType)
        ?? throw new InvalidOperationException("Unknown toolbox entry " + controlType);
}
