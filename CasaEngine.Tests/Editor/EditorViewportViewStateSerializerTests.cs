using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Docking.Controls;
using MGUI.Core.UI.Docking.DockLayout;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The viewport view state: its Json form and the file the editor keeps it in.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorViewportViewStateSerializerTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsModeAndCameraState()
    {
        var state = new EditorViewportViewState(
            is2dViewMode: true,
            new EditorViewport2dCameraState(new Vector3(128f, -64f, 2f), 3, pixelSnap: false));

        var json = EditorViewportViewStateSerializer.Save(state);

        Assert.True(EditorViewportViewStateSerializer.TryLoad(json, out var restored));
        Assert.True(restored.Is2dViewMode);
        Assert.Equal(state.Camera2dState.Target, restored.Camera2dState.Target);
        Assert.Equal(3, restored.Camera2dState.ZoomStep);
        Assert.False(restored.Camera2dState.PixelSnap);
    }

    [Fact]
    public void SaveAndLoad_SurvivesTextSerialization()
    {
        var state = new EditorViewportViewState(
            is2dViewMode: false,
            new EditorViewport2dCameraState(new Vector3(-10.5f, 7.25f, 0f), -2, pixelSnap: true));

        var json = JObject.Parse(EditorViewportViewStateSerializer.Save(state).ToString());

        Assert.True(EditorViewportViewStateSerializer.TryLoad(json, out var restored));
        Assert.False(restored.Is2dViewMode);
        Assert.Equal(-10.5f, restored.Camera2dState.Target.X, 5);
        Assert.Equal(7.25f, restored.Camera2dState.Target.Y, 5);
        Assert.Equal(-2, restored.Camera2dState.ZoomStep);
        Assert.True(restored.Camera2dState.PixelSnap);
    }

    [Fact]
    public void TryLoad_ReturnsFalseForUnrelatedJson()
    {
        Assert.False(EditorViewportViewStateSerializer.TryLoad(new JObject(), out _));
        Assert.False(EditorViewportViewStateSerializer.TryLoad(null, out _));
    }

    [Fact]
    public void TryLoad_UsesDefaultsForMissingFields()
    {
        var json = new JObject
        {
            ["world_viewport"] = new JObject(),
        };

        Assert.True(EditorViewportViewStateSerializer.TryLoad(json, out var restored));
        Assert.False(restored.Is2dViewMode);
        Assert.Equal(Vector3.Zero, restored.Camera2dState.Target);
        Assert.Equal(0, restored.Camera2dState.ZoomStep);
        Assert.False(restored.Camera2dState.PixelSnap);
    }

    [Fact]
    public void AnUnreadableStateFile_IsCopiedAside_BeforeTheEditorReplacesIt()
    {
        InAProjectFolder((editor, statePath) =>
        {
            File.WriteAllText(statePath, "{ not json");

            editor.Call("LoadPersistedViewportViewState");

            Assert.Equal("{ not json", File.ReadAllText(statePath + ".invalid"));
        });
    }

    [Fact]
    public void Saving_TheState_ThatCannotComplete_LeavesTheOldContentWhole()
    {
        InAProjectFolder((editor, statePath) =>
        {
            File.WriteAllText(statePath, "old");
            editor.Set("_pendingWorldViewportViewState", new EditorViewportViewState(
                is2dViewMode: true,
                new EditorViewport2dCameraState(new Vector3(1f, 2f, 0f), 1, pixelSnap: true)));
            using (new FileStream(statePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                editor.Call("SavePersistedViewportViewState");
            }

            Assert.Equal("old", File.ReadAllText(statePath));

            editor.Call("SavePersistedViewportViewState");
            Assert.True(EditorViewportViewStateSerializer.TryLoad(JObject.Parse(File.ReadAllText(statePath)), out _));
        });
    }

    [Fact]
    public void AnUnreadableLayoutFile_IsCopiedAside_AndASaveThatCannotCompleteLeavesItWhole()
    {
        InAProjectFolder((editor, statePath) =>
        {
            string layoutPath = Path.Combine(Path.GetDirectoryName(statePath)!, "layout.editor.json");
            File.WriteAllText(layoutPath, "{ not json");
            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 640, 480);
            editor.Set("_dockHost", new MGDockHost(window) { LayoutModel = new DockLayoutModel(new DockTabGroupNode()) });

            Assert.False((bool)editor.Call("TryLoadPersistedDockLayout", false)!);
            Assert.Equal("{ not json", File.ReadAllText(layoutPath + ".invalid"));

            using (new FileStream(layoutPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                Assert.ThrowsAny<IOException>(() => editor.Call("SavePersistedDockLayout"));
            }

            Assert.Equal("{ not json", File.ReadAllText(layoutPath));
        });
    }

    [Fact]
    public void AReadableLayoutFile_ThatCannotBeApplied_IsNotCopiedAside()
    {
        InAProjectFolder((editor, statePath) =>
        {
            string layoutPath = Path.Combine(Path.GetDirectoryName(statePath)!, "layout.editor.json");
            var documents = new DockTabGroupNode { IsDocumentArea = true };
            documents.AddPanel(new DockPanelNode("world") { Title = "World" }, -1);
            File.WriteAllText(layoutPath, DockLayoutSerializer.ToJson(new DockLayoutModel(documents)));
            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 640, 480);
            // This editor holds none of its panels: applying the layout fails although the file is sound.
            editor.Set("_dockHost", new MGDockHost(window) { LayoutModel = new DockLayoutModel(new DockTabGroupNode()) });

            Assert.False((bool)editor.Call("TryLoadPersistedDockLayout", false)!);
            Assert.False(File.Exists(layoutPath + ".invalid"));
        });
    }

    [Fact]
    public void AReadableViewportState_ThatCannotBeApplied_IsNotCopiedAside()
    {
        InAProjectFolder((editor, statePath) =>
        {
            var state = new EditorViewportViewState(
                is2dViewMode: true,
                new EditorViewport2dCameraState(new Vector3(1f, 2f, 0f), 1, pixelSnap: true));
            File.WriteAllText(statePath, EditorViewportViewStateSerializer.Save(state).ToString());
            // A panel without its constructor cannot restore anything.
            var panel = RuntimeHelpers.GetUninitializedObject(typeof(WorldViewportPanel));
            GC.SuppressFinalize(panel);
            editor.Set("_worldViewportPanel", panel);

            editor.Call("LoadPersistedViewportViewState");

            Assert.False(File.Exists(statePath + ".invalid"));
        });
    }

    private static void InAProjectFolder(Action<UninitializedGameEditor, string> test)
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-viewport-state-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(directory, ".casaeditor"));
        string? previousProject = EditorProjectSession.CurrentProjectFilePath;
        EditorProjectSession.CurrentProjectFilePath = Path.Combine(directory, "Game.json");
        using var editor = new UninitializedGameEditor();
        try
        {
            test(editor, Path.Combine(directory, ".casaeditor", "viewport.editor.json"));
        }
        finally
        {
            EditorProjectSession.CurrentProjectFilePath = previousProject;
            Directory.Delete(directory, recursive: true);
        }
    }
}
