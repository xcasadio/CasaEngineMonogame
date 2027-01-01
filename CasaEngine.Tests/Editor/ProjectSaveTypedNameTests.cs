using System.Collections;
using System.Reflection;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A save asked while a name is still being typed writes that name. The project is global state.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ProjectSaveTypedNameTests : IDisposable
{
    private static readonly EditorHistoryContext World = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _previousProjectFile = EditorProjectSession.CurrentProjectFilePath;
    private readonly string _project = Directory.CreateTempSubdirectory("casa-save-name-").FullName;
    private readonly UninitializedGameEditor _editor = new();

    public ProjectSaveTypedNameTests()
    {
        EngineEnvironment.ProjectPath = _project;
        EditorProjectSession.CurrentProjectFilePath = Path.Combine(_project, "project.json");
        EditorHistoryService.Current.Remove(World);
        EditorDirtyStateService.Current.Remove(World);

        // The lists of open documents, all empty.
        foreach (var field in typeof(GameEditor).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
        {
            if (typeof(IDictionary).IsAssignableFrom(field.FieldType) && _editor.Get(field.Name) == null)
            {
                _editor.Set(field.Name, Activator.CreateInstance(field.FieldType)!);
            }
        }

        _editor.Set("_editorDirtyState", EditorDirtyStateService.Current);
        var gameModes = typeof(GameEditor).GetField("_pendingGameModeEdits", BindingFlags.Instance | BindingFlags.NonPublic)!;
        _editor.Set(gameModes.Name, Activator.CreateInstance(gameModes.FieldType, nonPublic: true)!);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(World);
        EditorDirtyStateService.Current.Remove(World);
        _editor.Dispose();
        EditorProjectSession.CurrentProjectFilePath = _previousProjectFile;
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_project, recursive: true);
    }

    [Fact]
    public void ASave_AppliesTheNameBeingTyped_BeforeItWrites()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        var panel = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = World };
        panel.CreateContent();
        var entity = new Entity { Name = "Box" };
        panel.SyncSelection(entity, null);
        var field = typeof(EntityDetailsPanel).GetField("_entityNameTextBox", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((MGTextBox)field.GetValue(panel)!).SetText("Crate");
        _editor.Set("_entityDetailsPanel", panel);

        Assert.True((bool)_editor.Call("SaveCurrentProjectCore")!);

        Assert.Equal("Crate", entity.Name);
        // Applied after the write, the name would leave the world modified again.
        Assert.False(EditorDirtyStateService.Current.IsDirty(World));
    }
}
