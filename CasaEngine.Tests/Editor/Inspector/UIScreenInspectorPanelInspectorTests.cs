using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Selection;
using CasaEngine.EditorServices.ScreenEditor.Xaml;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a UI screen shows the name and the properties of the selected node in one <see cref="MGInspector"/> (ADR-0315, plan T1.10):
/// every value goes through the <see cref="UICommandStack"/>, a refused text is explained as the error message of its row, the
/// preview is patched through <c>PropertyModified</c>, and a field that keeps the focus is one undo step. The asset catalogue is
/// global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class UIScreenInspectorPanelInspectorTests : IDisposable
{
    private static readonly Guid SpriteId = Guid.Parse("a1000000-0000-0000-0000-000000000001");

    private const string ScreenXaml =
        "<Window xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\">" +
        "<StackPanel>" +
        "<TextBlock Name=\"title\" Text=\"Hello\" FontSize=\"12\" />" +
        "<Image Name=\"icon\" SourceName=\"cursor\" />" +
        "<Button Name=\"yes\" Background=\"Maroon\" />" +
        "</StackPanel></Window>";

    public UIScreenInspectorPanelInspectorTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(SpriteId) { Name = "cursor", FileName = "cursor.sprite" });
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
    }

    private sealed class Rig
    {
        public required UIScreenInspectorPanel Panel { get; init; }

        public required UICommandStack Stack { get; init; }

        public required UIScreenSelectionService Selection { get; init; }

        public required UIScreenDocument Document { get; init; }

        public required UIScreenNode TextBlock { get; init; }

        public required UIScreenNode Image { get; init; }

        public required MGElement Content { get; init; }

        public required MGDesktop Desktop { get; init; }

        public required HeadlessUiTestHarness.HeadlessRuntime Runtime { get; init; }

        public List<(string Property, string Value)> Modifications { get; } = [];

        public int DocumentModifications { get; set; }

        public MGInspector Inspector => Panel.Inspector!;

        public IInspectorProperty<T> Property<T>(string id) => InspectorAdoptionAssert.Property<T>(Inspector, id);

        public IInspectorValueEditor EditorOf(string id)
        {
            Assert.True(Inspector.Tree.TryFind(id, out InspectorNode node), $"No node '{id}'.");
            Assert.True(Inspector.TryGetRow(node, out InspectorRow row), $"The row of '{id}' is not built.");
            return row.Editor!;
        }

        public void Frame(int ms) => HeadlessUiTestHarness.AdvanceFrame(Runtime, Desktop, ms);

        /// <summary>Ends the text transaction the way the focus leaving the field does.</summary>
        public void Blur()
        {
            Desktop.ClearFocusedKeyboardHandler();
            Frame(100);
            Frame(200);
        }
    }

    private static Rig Open()
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 400, 600);
        desktop.Windows.Add(window);

        var document = new UIScreenXamlParser().Parse(ScreenXaml);
        var stack = document.Root!.Children[0].Children;
        var textBlock = document.Root.Children.Concat(document.Root.Children.SelectMany(child => child.Children))
            .First(node => node.ControlType == "TextBlock");
        var image = document.Root.Children.Concat(document.Root.Children.SelectMany(child => child.Children))
            .First(node => node.ControlType == "Image");
        Assert.NotEmpty(stack);

        var selection = new UIScreenSelectionService();
        var commandStack = new UICommandStack();
        var panel = new UIScreenInspectorPanel(window, selection);
        panel.SetCommandStack(commandStack);
        panel.SetDocument(document);
        selection.Select(textBlock.Id);
        var content = panel.CreateContent();
        window.SetContent(content);

        var rig = new Rig
        {
            Panel = panel,
            Stack = commandStack,
            Selection = selection,
            Document = document,
            TextBlock = textBlock,
            Image = image,
            Content = content,
            Desktop = desktop,
            Runtime = runtime,
        };
        panel.PropertyModified += (_, _, property, value) => rig.Modifications.Add((property, value));
        panel.DocumentModified += _ => rig.DocumentModifications++;
        rig.Frame(0);
        rig.Frame(16);
        return rig;
    }

    [Fact]
    public void TheView_IsOneInspector_WithTheNameThenTheCategoriesOfTheControl_AndNoHandMadeRowOutsideIt()
    {
        var rig = Open();

        Assert.Same(rig.Inspector, InspectorAdoptionAssert.SingleInspector(rig.Content));
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(rig.Content);
        var categories = InspectorAdoptionAssert.CategoryIds(rig.Inspector);
        Assert.Equal("general", categories[0]);
        Assert.Contains("layout", categories);
        Assert.Contains("appearance", categories);
        Assert.Contains("textblock", categories);

        Assert.Equal("title", rig.Property<string>("general/name").GetValue());
        Assert.Equal("Hello", rig.Property<string>("textblock/Text").GetValue());
        Assert.Equal("12", rig.Property<string>("textblock/FontSize").GetValue());
    }

    [Fact]
    public void ANumberThatIsNotOne_IsRefusedWithItsReasonUnderTheRow_AndAValidOneClearsIt()
    {
        var rig = Open();
        var fontSize = rig.Property<string>("textblock/FontSize");

        Assert.False(fontSize.TrySetValue("big"));
        Assert.Equal("Must be an integer.", fontSize.ErrorMessage);
        Assert.Equal("12", rig.TextBlock.Properties["FontSize"].SerializedValue);
        Assert.False(rig.Stack.CanUndo);
        Assert.Empty(rig.Modifications);

        Assert.True(fontSize.TrySetValue("18"));
        Assert.Null(fontSize.ErrorMessage);
        Assert.Equal("18", rig.TextBlock.Properties["FontSize"].SerializedValue);
        Assert.Equal([("FontSize", "18")], rig.Modifications);
    }

    [Fact]
    public void ADecimalCommaIsWrittenWithAPoint_AndAnIntegerRefusesIt()
    {
        var rig = Open();

        Assert.True(rig.Property<string>("appearance/Opacity").TrySetValue("0,5"));
        Assert.Equal("0.5", rig.TextBlock.Properties["Opacity"].SerializedValue);

        Assert.False(rig.Property<string>("textblock/FontSize").TrySetValue("1,5"));
        Assert.Equal("12", rig.TextBlock.Properties["FontSize"].SerializedValue);
    }

    [Fact]
    public void ATextTypedInAField_IsWrittenWhenValidated_PatchesThePreview_AndIsOneUndoStepUntilTheFocusLeaves()
    {
        var rig = Open();
        var editor = rig.EditorOf("textblock/Text");

        InspectorAdoptionAssert.TypeWithoutEnter(editor, "Hi");
        editor.CommitPendingEdit();
        InspectorAdoptionAssert.TypeWithoutEnter(editor, "Hi there");
        editor.CommitPendingEdit();

        Assert.Equal("Hi there", rig.TextBlock.Properties["Text"].SerializedValue);
        Assert.Equal([("Text", "Hi"), ("Text", "Hi there")], rig.Modifications);

        rig.Blur();

        // The two validations of the same field made one undo entry.
        rig.Stack.Undo();
        Assert.Equal("Hello", rig.TextBlock.Properties["Text"].SerializedValue);
        Assert.False(rig.Stack.CanUndo);
        rig.Stack.Redo();
        Assert.Equal("Hi there", rig.TextBlock.Properties["Text"].SerializedValue);
    }

    [Fact]
    public void ANodeRenamedInTheInspector_IsOneUndoableStep_AndTellsTheDocumentWhenTheTransactionEnds()
    {
        var rig = Open();

        Assert.True(rig.Property<string>("general/name").TrySetValue("heading"));
        Assert.Equal("heading", rig.TextBlock.Name);

        // Selecting another node ends the text transaction, which announces the structural change.
        rig.Selection.Select(rig.Image.Id);

        Assert.Equal(1, rig.DocumentModifications);
        rig.Stack.Undo();
        Assert.Equal("title", rig.TextBlock.Name);
        Assert.False(rig.Stack.CanUndo);
    }

    [Fact]
    public void AFlag_IsAProperty_WrittenAsTrueOrFalse_InOneUndoableStep()
    {
        var rig = Open();
        var bold = rig.Property<bool>("textblock/IsBold");
        Assert.False(bold.GetValue());

        Assert.True(bold.TrySetValue(true));

        Assert.Equal("True", rig.TextBlock.Properties["IsBold"].SerializedValue);
        Assert.Equal([("IsBold", "True")], rig.Modifications);
        Assert.True(bold.GetValue());
        rig.Stack.Undo();
        Assert.False(bold.GetValue());
        Assert.False(rig.Stack.CanUndo);
    }

    [Fact]
    public void TheFocusedBackgroundOfAButton_IsARow_WrittenInOneUndoableStep()
    {
        var rig = Open();
        var button = rig.Document.Root!.Children[0].Children.Single(node => node.ControlType == "Button");
        rig.Selection.Select(button.Id);
        rig.Frame(300);
        rig.Frame(316);
        var background = rig.Property<string>("appearance/FocusedBackground");
        Assert.Equal(string.Empty, background.GetValue());

        Assert.True(background.TrySetValue("Orange"));

        Assert.Equal("Orange", button.Properties["FocusedBackground"].SerializedValue);
        Assert.Equal([("FocusedBackground", "Orange")], rig.Modifications);
        // Selecting another node ends the text transaction.
        rig.Selection.Select(rig.Image.Id);
        rig.Stack.Undo();
        Assert.Equal(string.Empty, background.GetValue());
        Assert.False(rig.Stack.CanUndo);
    }

    [Fact]
    public void AnAssetReference_IsATextAndAnAssetProperty_AndThePickerWritesTheIdInOneStep()
    {
        var rig = Open();
        rig.Selection.Select(rig.Image.Id);
        rig.Frame(300);
        rig.Frame(316);

        Assert.Equal("cursor", rig.Property<string>("image/SourceName").GetValue());
        var asset = rig.Property<Guid>("image/SourceName.asset");
        Assert.Equal(SpriteId, asset.GetValue());
        var selector = Assert.IsType<CasaEngine.Editor.Inspector.EditorAssetValueEditor>(rig.EditorOf("image/SourceName.asset")).Selector;
        Assert.True(selector.GetPickableAssets().Any(a => a.Id == SpriteId));

        // An unknown name designates no asset: the text keeps it, the picker shows none.
        var sourceText = rig.Property<string>("image/SourceName");
        Assert.True(sourceText.TrySetValue("ghost"));
        rig.Blur();
        Assert.Equal("ghost", rig.Image.Properties["SourceName"].SerializedValue);
        Assert.Equal(Guid.Empty, asset.GetValue());

        Assert.True(asset.TrySetValue(SpriteId));
        Assert.Equal(SpriteId.ToString("D"), rig.Image.Properties["SourceName"].SerializedValue);
        rig.Stack.Undo();
        Assert.Equal("ghost", rig.Image.Properties["SourceName"].SerializedValue);
    }

    [Fact]
    public void ABoundProperty_ShowsItsBinding_AndReplacingItByAnotherBinding_IsKept()
    {
        var rig = Open();
        var text = rig.Property<string>("textblock/Text");
        Assert.True(text.TrySetValue("{Binding A}"));
        rig.Blur();
        Assert.Equal("{Binding A}", text.GetValue());

        Assert.True(text.TrySetValue("{Binding B}"));
        rig.Blur();

        Assert.Equal("{Binding B}", rig.TextBlock.Properties["Text"].EffectiveSerializedValue);
    }

    [Fact]
    public void SelectingAnotherNode_ShowsItsProperties_AndTheTextNotYetValidatedIsWrittenFirst()
    {
        var rig = Open();
        InspectorAdoptionAssert.TypeWithoutEnter(rig.EditorOf("textblock/Text"), "Typed");

        rig.Selection.Select(rig.Image.Id);

        Assert.Equal("Typed", rig.TextBlock.Properties["Text"].SerializedValue);
        rig.Frame(300);
        rig.Frame(316);
        Assert.Equal("icon", rig.Property<string>("general/name").GetValue());
        Assert.Contains("image", InspectorAdoptionAssert.CategoryIds(rig.Inspector));
    }

    [Fact]
    public void ReselectingTheSameNode_ReadsTheValuesAgain_WithoutReplacingTheProperties()
    {
        var rig = Open();
        var text = rig.Property<string>("textblock/Text");
        rig.Stack.Execute(new SetPropertyCommand(rig.TextBlock, "Text", "Changed elsewhere"));

        rig.Selection.Select(rig.TextBlock.Id);
        rig.Frame(300);
        rig.Frame(316);

        Assert.Same(text, rig.Property<string>("textblock/Text"));
        Assert.Equal("Changed elsewhere", text.GetValue());
    }

    [Fact]
    public void WithoutASelectionOrADocument_TheInspectorIsEmpty_AndTheStatusSaysWhy()
    {
        var rig = Open();

        rig.Selection.Select(null);
        rig.Frame(300);
        rig.Frame(316);

        Assert.Empty(rig.Inspector.Tree.Roots);
        Assert.Contains(rig.Content.TraverseVisualTree().OfType<MGTextBlock>(), text => text.Text == "No node selected.");
    }
}
