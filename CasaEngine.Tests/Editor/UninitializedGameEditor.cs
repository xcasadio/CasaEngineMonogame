#nullable enable

using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// An editor built without its constructor, which needs a window, with what opening a world and starting Play use: a real
/// <see cref="GameManager"/> without a device, the history, the selection and the message boxes. The project has neither gameplay
/// code nor plugin, so nothing is built.
/// </summary>
internal sealed class UninitializedGameEditor : IDisposable
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly string _previousGameplayProject = GameSettings.ProjectSettings.GameplayCsprojName;
    private readonly GameEditor _editor;

    public UninitializedGameEditor()
    {
        GameSettings.ProjectSettings.GameplayCsprojName = string.Empty;
        Assert.False(PluginManager.HasEnabledPlugin(GameSettings.ProjectSettings));

        _editor = (GameEditor)RuntimeHelpers.GetUninitializedObject(typeof(GameEditor));
        GC.SuppressFinalize(_editor);
        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        GC.SuppressFinalize(runtime);
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", Members)!.SetValue(runtime, Manager);

        Set("_editorRuntime", runtime);
        Set("_reloadedWorld", Keeper);
        Set("_messageBoxes", MessageBoxes);
        Set("_editorSelection", EditorSelection.Current);
        Set("_editorContext", EditorContextService.Current);
        Set("_editorHistory", EditorHistoryService.Current);
        Set("_handleEditing", new HandleEditingLifecycle(EditorHistoryService.Current, PendingSharedAssetEdits.Current));
    }

    public GameManager Manager { get; } = new HeadlessGameRig(GameplayExecutionPolicies.EditorPreview).Manager;

    public ReloadedWorldKeeper Keeper { get; } = new();

    public EditorMessageBoxes MessageBoxes { get; } = new(HeadlessUiTestHarness.NewDesktop().Desktop);

    public object? Get(string field) => Field(field).GetValue(_editor);

    public void Set(string field, object value) => Field(field).SetValue(_editor, value);

    public object? Call(string method, params object[] arguments)
        => (typeof(GameEditor).GetMethod(method, Members, Array.ConvertAll(arguments, argument => argument.GetType()))
            ?? throw new InvalidOperationException($"GameEditor has no method '{method}'."))
            .Invoke(_editor, BindingFlags.DoNotWrapExceptions, null, arguments, null);

    public void Dispose() => GameSettings.ProjectSettings.GameplayCsprojName = _previousGameplayProject;

    private static FieldInfo Field(string name)
        => typeof(GameEditor).GetField(name, Members) ?? throw new InvalidOperationException($"GameEditor has no field '{name}'.");
}
