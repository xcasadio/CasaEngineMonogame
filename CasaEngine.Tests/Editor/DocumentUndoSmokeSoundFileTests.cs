#nullable enable

using System.Collections;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Log;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Audio;
using CasaEngine.Tests.UI;
using CasaEngine.Tests.ContentBrowser;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The document undo smoke saves the sound it opens: the end of the run gives its file back byte for byte.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DocumentUndoSmokeSoundFileTests : IDisposable
{
    private const string PanelId = EditorPanelIds.SoundAssetDocumentPrefix + "smoke-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Sound, PanelId);
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("casa-undo-smoke-");
    private readonly UninitializedGameEditor _editor = new();

    public DocumentUndoSmokeSoundFileTests()
    {
        EngineEnvironment.ProjectPath = _folder.FullName;
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EditorDirtyStateService.Current.ClearAll();
        EditorDiagnosticsBuffer.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _editor.Dispose();
        _folder.Delete(true);
    }

    [Fact]
    public void The_Sound_File_Is_The_Same_After_The_Run()
    {
        string fullPath = Path.Combine(_folder.FullName, "step.sound");
        var harness = ContentBrowserViewTestHarness.Create(900, 900, surfaceHeight: 900);
        var panel = new SoundAssetInspectorPanel(harness.Window);
        panel.LoadAsset(new SoundAsset { Name = "step", Volume = 0.5f }, fullPath);
        Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        // A layout the editor does not write: any save of the document changes these bytes.
        File.AppendAllText(fullPath, "\n\n");
        byte[] original = File.ReadAllBytes(fullPath);
        Assert.True(panel.ReloadFromDisk());

        _editor.PrepareUpdate();
        _editor.Set("_editorDirtyState", EditorDirtyStateService.Current);
        ((IDictionary)_editor.Get("_soundInspectorPanels")!).Add(PanelId, panel);
        _editor.Set("_automationOptions", EditorAutomationOptions.Parse(["--open-asset", "step.sound", "--document-undo-smoke"]));
        _editor.Set("_automationAssetOpenAttempted", true);
        _editor.Set("_automationAssetOpened", true);

        _editor.Call("TryApplyAutomationDocumentUndoSmoke", TimeSpan.Zero);
        Assert.NotEqual(original, File.ReadAllBytes(fullPath));
        _editor.Call("RestoreAutomationEditedFilesIfNeeded");

        Assert.Equal(original, File.ReadAllBytes(fullPath));
    }
}
