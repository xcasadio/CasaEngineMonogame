#nullable enable

using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.ScreenEditor.Selection;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Copy, cut, paste and duplicate act on a screen only while a screen is the document the author looks at.</summary>
public sealed class ScreenClipboardDocumentTests : IDisposable
{
    private const string Held = "held";

    private readonly UninitializedGameEditor _editor = new();
    private readonly UIScreenDocument _document = new();
    private readonly EditorDocumentContext _previousDocument = EditorContextService.Current.ActiveDocument;

    public ScreenClipboardDocumentTests()
    {
        var root = new UIScreenNode("StackPanel") { Name = "Root" };
        var title = new UIScreenNode("TextBlock") { Name = "Title" };
        root.AddChild(title);
        _document.SetRoot(root);

        // The last screen opened, with a node still selected.
        var screen = (UIScreenPreviewPanel)RuntimeHelpers.GetUninitializedObject(typeof(UIScreenPreviewPanel));
        typeof(UIScreenPreviewPanel).GetField("_currentDocument", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(screen, _document);
        var selection = new UIScreenSelectionService();
        selection.Select(title.Id);
        _editor.Set("_activeScreenPreviewPanel", screen);
        _editor.Set("_screenSelection", selection);
        _editor.Set("_nodeClipboard", Held);
    }

    [Theory]
    [InlineData("ExecuteCopy")]
    [InlineData("ExecuteCut")]
    [InlineData("ExecutePaste")]
    [InlineData("ExecuteDuplicate")]
    public void InTheWorld_NothingOfTheLastScreenIsTouched(string command)
    {
        EditorContextService.Current.SetActiveDocument(new EditorDocumentContext(EditorDocumentKind.World, "world", "World"));

        _editor.Call(command);

        Assert.Equal(Held, _editor.Get("_nodeClipboard"));
        Assert.Single(_document.Root.Children);
    }

    [Fact]
    public void InAScreen_TheSelectedNodeIsCopied()
    {
        EditorContextService.Current.SetActiveDocument(new EditorDocumentContext(EditorDocumentKind.UIScreen, "screen", "Screen"));

        _editor.Call("ExecuteCopy");

        Assert.NotEqual(Held, _editor.Get("_nodeClipboard"));
    }

    public void Dispose()
    {
        EditorContextService.Current.SetActiveDocument(_previousDocument);
        _editor.Dispose();
    }
}
