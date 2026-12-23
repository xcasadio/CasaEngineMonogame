using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Preview;
using CasaEngine.EditorServices.ScreenEditor.Xaml;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI.XAML;
using Xunit;

namespace CasaEngine.Tests.ScreenEditor;

/// <summary>Wrapping the root of a screen read from a file keeps what the file holds, comments included.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class UIScreenRootWrapperCommentsTests
{
    private const string Xaml =
        "<!-- screen header -->\r\n" +
        "<StackPanel Name=\"pnl1\" xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\">\r\n" +
        "  <!-- the play button -->\r\n" +
        "  <Button Name=\"btn1\" Content=\"Play\" />\r\n" +
        "  <!-- end of the list -->\r\n" +
        "</StackPanel>\r\n" +
        "<!-- screen footer -->\r\n";

    private static readonly string[] Comments = ["screen header", "the play button", "end of the list", "screen footer"];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WrappingTheRoot_KeepsTheComments_AndTheScreenStillLoads(bool paste)
    {
        var document = new UIScreenXamlParser().Parse(Xaml);
        Wrapping(document, paste).Execute();

        string saved = Save(document);

        AssertComments(saved);
        var reread = new UIScreenXamlParser().Parse(saved);
        Assert.Equal("StackPanel", reread.Root!.ControlType);
        Assert.Equal("pnl1", reread.Root.Children[0].Name);
        Assert.Equal(2, reread.Root.Children.Count);
        AssertLoads(reread);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UndoingAndRedoingASavedWrap_GivesTheSameFilesBack(bool paste)
    {
        var document = new UIScreenXamlParser().Parse(Xaml);
        var command = Wrapping(document, paste);
        command.Execute();
        string wrapped = Save(document);

        command.Undo();
        Assert.Equal(Xaml, Save(document));

        command.Execute();
        Assert.Equal(wrapped, Save(document));
    }

    [Fact]
    public void AddingToALeafRoot_WrapsItsElement_AndKeepsItsComments()
    {
        const string xaml =
            "<!-- screen header -->\r\n" +
            "<TextBlock Name=\"lbl1\" Text=\"Hello\" xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\" />\r\n";
        var document = new UIScreenXamlParser().Parse(xaml);
        new AddNodeCommand(
            document,
            CasaEngine.EditorServices.ScreenEditor.Toolbox.UIControlRegistry.Default.TryGet("Button")!,
            document.Root).Execute();

        string saved = Save(document);

        Assert.Contains("screen header", saved);
        var reread = new UIScreenXamlParser().Parse(saved);
        Assert.Equal("StackPanel", reread.Root!.ControlType);
        Assert.Equal(["TextBlock", "Button"], reread.Root.Children.Select(node => node.ControlType));
        AssertLoads(reread);
    }

    private static IUIScreenCommand Wrapping(UIScreenDocument document, bool paste)
        => paste
            ? new PasteNodeCommand(document, document.Root!.Children[0].DeepClone(), null)
            : new DuplicateNodeCommand(document, document.Root!.Id);

    private static void AssertComments(string saved)
    {
        foreach (string comment in Comments)
        {
            Assert.Contains($"<!-- {comment} -->", saved);
        }
    }

    private static string Save(UIScreenDocument document) => new UIScreenXamlSerializer().Serialize(document);

    private static void AssertLoads(UIScreenDocument document)
    {
        // The loader only takes a Window root: the serialized document is placed in one, as the editor preview does.
        var xaml = new UIScreenPreviewBuilder(new UIScreenXamlSerializer()).CreatePreviewMarkup(document);
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();

        Assert.NotNull(UIScreenLoader.Load(desktop, XamlDocumentSource.FromString(xaml, "inline")));
    }
}
