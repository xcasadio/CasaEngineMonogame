using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Input;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Input;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The document of a <c>.buttonsMapping</c> asset (ADR-0400): its sequences and directions are edited through the editor history,
/// its actions are only shown, and a mapping the game would refuse is not saved.
/// The project path and the editor history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ButtonsMappingDocumentPanelTests : IDisposable
{
    private const string HistoryId = "buttons-mapping-panel-tests";
    private const string FileName = "input-sequences.buttonsMapping";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.ButtonsMapping, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-mapping-panel-" + Guid.NewGuid().ToString("N"));

    public ButtonsMappingDocumentPanelTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private string FilePath => Path.Combine(_projectDirectory, FileName);

    private ButtonsMappingDocumentPanel Open()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 640);
        desktop.Windows.Add(window);

        File.Copy(DemoMappingPath(), FilePath);
        Assert.True(ButtonsMappingDocumentPanel.TryLoadAsset(FilePath, out ButtonsMappingDocument document, out string error), error);

        var panel = new ButtonsMappingDocumentPanel(window);
        panel.SetHistoryContextId(HistoryId);
        panel.CreateContent();
        panel.LoadAsset(document, FilePath);
        return panel;
    }

    private static string DemoMappingPath()
    {
        DirectoryInfo directory = new(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "CasaEngine.Demos", "Content", FileName);
    }

    private static void Undo()
    {
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void The_Document_Shows_Its_Sequences_Its_Directions_And_Its_Actions_Read_Only()
    {
        ButtonsMappingDocumentPanel panel = Open();

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(panel.CreateContent());
        Assert.Same(panel.Inspector, inspector);
        Assert.Equal(new[] { "sequences", "directions", "actions" }, InspectorAdoptionAssert.CategoryIds(inspector));
        Assert.Equal(panel.Document.Sequences[0].Name, InspectorAdoptionAssert.Property<string>(inspector, "sequences/sequence0/name").GetValue());
        Assert.Equal(panel.Document.Directions.Up, InspectorAdoptionAssert.Property<string>(inspector, "directions/up").GetValue());
        Assert.True(InspectorAdoptionAssert.Property<string>(inspector, "actions/action0").IsReadOnly);
        Assert.Empty(panel.ProblemsMessage);
        Assert.False(panel.IsModified);
    }

    [Fact]
    public void An_Edit_Is_One_History_Entry_That_Undo_And_Redo_Put_Back()
    {
        ButtonsMappingDocumentPanel panel = Open();
        string before = panel.Document.Sequences[0].Name;

        Assert.True(InspectorAdoptionAssert.Property<string>(panel.Inspector, "sequences/sequence0/name").TrySetValue("Renamed"));
        Assert.Equal("Renamed", panel.Document.Sequences[0].Name);
        Assert.True(panel.IsModified);
        Assert.False(panel.IsDirty);

        Undo();
        Assert.Equal(before, panel.Document.Sequences[0].Name);
        Assert.Equal(before, InspectorAdoptionAssert.Property<string>(panel.Inspector, "sequences/sequence0/name").GetValue());
        Assert.False(panel.IsModified);

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal("Renamed", panel.Document.Sequences[0].Name);
        Assert.True(panel.IsModified);
    }

    [Fact]
    public void The_Same_Value_Adds_No_Entry()
    {
        ButtonsMappingDocumentPanel panel = Open();

        IInspectorProperty<string> name = InspectorAdoptionAssert.Property<string>(panel.Inspector, "sequences/sequence0/name");
        name.TrySetValue(name.GetValue());

        Assert.False(panel.IsModified);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void Changing_The_Kind_Of_A_Step_Changes_Its_Rows()
    {
        ButtonsMappingDocumentPanel panel = Open();
        panel.AddSequence();
        string step = $"sequences/sequence{panel.Document.Sequences.Count - 1}/step0";
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector, step + "/press"));

        InspectorAdoptionAssert.Property<InputSequenceStepKind>(panel.Inspector, step + "/kind").TrySetValue(InputSequenceStepKind.Rotation);

        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector, step + "/press"));
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector, step + "/sense"));
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector, step + "/degrees"));
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector, step + "/duration"));
    }

    [Fact]
    public void A_Saved_Edit_Is_Read_Back_And_The_Document_Is_No_Longer_Modified()
    {
        ButtonsMappingDocumentPanel panel = Open();
        InspectorAdoptionAssert.Property<string>(panel.Inspector, "sequences/sequence0/name").TrySetValue("Renamed");

        Assert.True(panel.TrySaveLoadedAsset(out string error), error);

        Assert.False(panel.IsModified);
        Assert.True(ButtonsMappingDocument.TryLoad(FilePath, out ButtonsMappingDocument reread, out error), error);
        Assert.Equal("Renamed", reread.Sequences[0].Name);
        Assert.Contains(FileName, panel.StatusMessage);

        panel.AddSequence();
        Assert.Empty(panel.StatusMessage);
        Assert.True(panel.IsModified);
    }

    [Fact]
    public void A_Mapping_The_Game_Would_Refuse_Shows_Why_And_Is_Not_Saved()
    {
        ButtonsMappingDocumentPanel panel = Open();
        string before = File.ReadAllText(FilePath);
        string otherName = panel.Document.Sequences[1].Name;

        InspectorAdoptionAssert.Property<string>(panel.Inspector, "sequences/sequence0/name").TrySetValue(otherName);

        Assert.Contains(otherName, panel.ProblemsMessage);
        Assert.False(panel.TrySaveLoadedAsset(out string error));
        Assert.Contains(otherName, error);
        Assert.True(panel.IsModified);
        Assert.Equal(before, File.ReadAllText(FilePath));

        Undo();
        Assert.Empty(panel.ProblemsMessage);
    }

    [Fact]
    public void Reload_Drops_The_Edits_And_The_History()
    {
        ButtonsMappingDocumentPanel panel = Open();
        int count = panel.Document.Sequences.Count;
        panel.AddSequence();
        Assert.Equal(count + 1, panel.Document.Sequences.Count);

        Assert.True(panel.ReloadFromDisk());

        Assert.Equal(count, panel.Document.Sequences.Count);
        Assert.False(panel.IsModified);
    }

    [Fact]
    public void The_Drop_Downs_Of_The_Actions_Write_Through_The_History()
    {
        ButtonsMappingDocumentPanel panel = Open();
        string up = panel.Document.Directions.Up;
        string down = panel.Document.Directions.Down;

        InspectorAdoptionAssert.Property<string>(panel.Inspector, "directions/up").TrySetValue(down);
        Assert.Equal(down, panel.Document.Directions.Up);
        Assert.Contains("'down'", panel.ProblemsMessage);

        Undo();
        Assert.Equal(up, panel.Document.Directions.Up);
    }
}
