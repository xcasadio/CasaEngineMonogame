using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.History;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>A script reload of a project without a plugin, which unloads no code but rebuilds the world.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorScriptReloadReleaseTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    // GameEditor needs a window and a device to be built: only what the method reads is given to it.
    [Fact]
    public void AScriptReload_LetsGoOfTheEntityChosenInTheDebugTools()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorPreview);
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.UpdateWorld();
        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        GC.SuppressFinalize(runtime);
        Field(typeof(CasaEngineGame), "<GameManager>k__BackingField").SetValue(runtime, rig.Manager);
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(800, 600);
        var panel = new DebugToolsDockPanel(
            new MGWindow(desktop, 0, 0, 500, 560), () => rig.Game.DebugTools, () => rig.Manager.CurrentWorld);
        panel.CreateContent();
        var entities = Entities(panel);
        entities.Select(rig.Manager.CurrentWorld.Entities.First().Id);
        Assert.NotEqual(Guid.Empty, entities.SelectedId);

        var editor = (GameEditor)RuntimeHelpers.GetUninitializedObject(typeof(GameEditor));
        GC.SuppressFinalize(editor);
        Field(typeof(GameEditor), "_editorRuntime").SetValue(editor, runtime);
        Field(typeof(GameEditor), "_editorHistory").SetValue(editor, new EditorHistoryService());
        var keeper = Field(typeof(GameEditor), "_reloadedWorld");
        keeper.SetValue(editor, Activator.CreateInstance(keeper.FieldType, nonPublic: true));
        Field(typeof(GameEditor), "_debugToolsPanel").SetValue(editor, panel);

        typeof(GameEditor).GetMethod("PrepareWorldsForScriptReload", Fields, Type.EmptyTypes)!.Invoke(editor, null);

        Assert.Equal(Guid.Empty, entities.SelectedId);
    }

    private static FieldInfo Field(Type type, string name) => type.GetField(name, Fields)!;

    private static EntityInspectorPanel Entities(DebugToolsDockPanel panel)
    {
        var content = Field(typeof(DebugToolsDockPanel), "_content").GetValue(panel)!;
        var tabs = (DebugToolsTabs)Field(content.GetType(), "_panel").GetValue(content)!;
        return tabs.Entities;
    }
}
