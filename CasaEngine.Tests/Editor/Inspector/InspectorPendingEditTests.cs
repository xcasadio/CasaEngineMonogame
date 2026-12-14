using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Engine.Environment;
using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Selection;
using CasaEngine.EditorServices.ScreenEditor.Xaml;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Scripting;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// Review fixes of plan T2.3: the script row is usable without any script class (a project without gameplay assembly), and a value
/// typed but not validated is committed to the document, world or entity it was typed for before the target changes.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class InspectorPendingEditTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "inspector-pending-edit-tests");

    private const string ScreenXaml =
        "<Window xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\">" +
        "<StackPanel><TextBlock Name=\"title\" Text=\"Hello\" FontSize=\"12\" /></StackPanel></Window>";

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-pending-edit-" + Guid.NewGuid().ToString("N"));

    public InspectorPendingEditTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private static MGInspector RealizedInspector(EntityDetailsPanel panel, HeadlessUiTestHarness.HeadlessRuntime runtime, MGDesktop desktop)
    {
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 0);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 16);
        return panel.ComponentInspector;
    }

    private static (EntityDetailsPanel Panel, MGDesktop Desktop, HeadlessUiTestHarness.HeadlessRuntime Runtime) OpenPanel()
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop(800, 2000);
        var window = new MGWindow(desktop, 0, 0, 780, 1900);
        desktop.Windows.Add(window);
        var panel = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = Context };
        window.SetContent(panel.CreateContent());
        return (panel, desktop, runtime);
    }

    [Fact]
    public void TheScriptEditor_ShowsAnEmptyChoiceList_WithoutThrowing()
    {
        ScriptTestAssemblyRegistration.WithTestAssemblyUnregistered(() =>
        {
            Assert.Empty(EntityDetailsPanel.GetScriptChoices(string.Empty));
            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 400, 300);
            desktop.Windows.Add(window);

            var editor = new ScriptValueEditor(window);
            var property = new InspectorProperty<string>(() => string.Empty, _ => true);
            editor.Bind(property);
            editor.Refresh(true);

            Assert.Empty(editor.Combo.ItemsSource);
            Assert.Null(editor.Combo.SelectedItem);
            Assert.Null(Record.Exception(() => editor.Refresh(true)));
        });
    }

    [Fact]
    public void TheWorldAndEntityInspectors_WithNoScriptChoices_RealizeTheirRows()
    {
        ScriptTestAssemblyRegistration.WithTestAssemblyUnregistered(() =>
        {
            var (panel, desktop, runtime) = OpenPanel();
            var world = new World { Name = "One" };
            var entity = new Entity { Name = "e", RootComponent = new LightComponent() };

            panel.SetSelectedWorld(world);
            MGInspector inspector = RealizedInspector(panel, runtime, desktop);
            Assert.True(inspector.Tree.TryFind("script/script", out InspectorNode worldScript));
            Assert.True(inspector.TryGetRow(worldScript, out InspectorRow worldRow));
            Assert.IsType<ScriptValueEditor>(worldRow.Editor);

            panel.SyncSelection(entity, null);
            HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 300);
            HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 316);
            Assert.True(inspector.Tree.TryFind("script/script", out InspectorNode entityScript));
            Assert.True(inspector.TryGetRow(entityScript, out InspectorRow entityRow));
            Assert.IsType<ScriptValueEditor>(entityRow.Editor);
        });
    }

    [Fact]
    public void ATextTypedForAWorld_IsCommittedToThatWorld_WhenTheSelectionMovesToAnother()
    {
        var (panel, desktop, runtime) = OpenPanel();
        var one = new World { Name = "One" };
        var two = new World { Name = "Two" };
        panel.SetSelectedWorld(one);
        MGInspector inspector = RealizedInspector(panel, runtime, desktop);

        IInspectorValueEditor editor = null;
        foreach (string id in new[] { "environment/exposure", "environment/ssaoBias", "shadows/depthRange" })
        {
            if (inspector.Tree.TryFind(id, out InspectorNode node) && inspector.TryGetRow(node, out InspectorRow row) && row.Editor != null)
            {
                editor = row.Editor;
                break;
            }
        }

        Assert.NotNull(editor);
        float exposureOne = one.EnvironmentSettings.ColorPipeline.Exposure;
        float exposureTwo = two.EnvironmentSettings.ColorPipeline.Exposure;
        InspectorAdoptionAssert.TypeWithoutEnter(editor, "3.25");

        panel.SetSelectedWorld(two);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 300);

        Assert.Equal(exposureTwo, two.EnvironmentSettings.ColorPipeline.Exposure);
        Assert.False(two.EnvironmentSettings.IsDirty);
        Assert.True(one.EnvironmentSettings.IsDirty || one.EnvironmentSettings.ColorPipeline.Exposure == exposureOne);
    }

    [Fact]
    public void ATextTypedInAScreen_IsRecordedOnItsOwnStack_WhenTheDocumentChanges()
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 400, 600);
        desktop.Windows.Add(window);
        var docA = new UIScreenXamlParser().Parse(ScreenXaml);
        var docB = new UIScreenXamlParser().Parse(ScreenXaml);
        UIScreenNode nodeA = docA.Root!.Children.Concat(docA.Root.Children.SelectMany(child => child.Children)).First(node => node.ControlType == "TextBlock");
        UIScreenNode nodeB = docB.Root!.Children.Concat(docB.Root.Children.SelectMany(child => child.Children)).First(node => node.ControlType == "TextBlock");
        var selection = new UIScreenSelectionService();
        var stackA = new UICommandStack();
        var stackB = new UICommandStack();
        var panel = new UIScreenInspectorPanel(window, selection);
        panel.SetCommandStack(stackA);
        panel.SetDocument(docA);
        selection.Select(nodeA.Id);
        window.SetContent(panel.CreateContent());
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 0);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 16);

        MGInspector inspector = panel.Inspector!;
        Assert.True(inspector.Tree.TryFind("textblock/Text", out InspectorNode node));
        Assert.True(inspector.TryGetRow(node, out InspectorRow row));
        InspectorAdoptionAssert.TypeWithoutEnter(row.Editor!, "Typed");

        // The order of GameEditor.ActivateScreenDocument: the document first, then the command stack.
        panel.SetDocument(docB);
        panel.SetCommandStack(stackB);
        desktop.ClearFocusedKeyboardHandler();
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 300);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 316);

        Assert.True(stackA.CanUndo);
        Assert.Equal("Typed", nodeA.Properties["Text"].SerializedValue);
        Assert.False(stackB.CanUndo);
        Assert.False(stackB.IsTransactionOpen);
        Assert.Equal("Hello", nodeB.Properties["Text"].SerializedValue);
    }
}
