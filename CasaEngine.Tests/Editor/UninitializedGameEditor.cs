#nullable enable

using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.PlayMode;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework;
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

        Runtime = runtime;
        Set("_editorRuntime", runtime);
        Set("_reloadedWorld", Keeper);
        Set("_clipsToReloadAfterPlay", new HashSet<Guid>());
        Set("_playSelection", new PlaySelectionKeeper());
        Set("_messageBoxes", MessageBoxes);
        Set("_editorSelection", EditorSelection.Current);
        Set("_editorContext", EditorContextService.Current);
        Set("_editorHistory", EditorHistoryService.Current);
        Set("_handleEditing", new HandleEditingLifecycle(EditorHistoryService.Current, PendingSharedAssetEdits.Current));
    }

    internal GameEditor Instance => _editor;

    /// <summary>The hosted runtime, for a test that puts it back after <see cref="PrepareUpdate"/>.</summary>
    internal HostedEditorGameAdapter Runtime { get; }

    public GameManager Manager { get; } = new HeadlessGameRig(GameplayExecutionPolicies.EditorPreview).Manager;

    public ReloadedWorldKeeper Keeper { get; } = new();

    public EditorMessageBoxes MessageBoxes { get; } = new(HeadlessUiTestHarness.NewDesktop().Desktop);

    /// <summary>
    /// What <c>GameEditor.Update</c> needs to run without window: a desktop, a silent keyboard and the empty lists of panels. It has
    /// no hosted runtime then, so no game is updated.
    /// </summary>
    public void PrepareUpdate()
    {
        foreach (var field in typeof(GameEditor).GetFields(Members))
        {
            if (typeof(IDictionary).IsAssignableFrom(field.FieldType) && field.GetValue(_editor) == null)
            {
                field.SetValue(_editor, Activator.CreateInstance(field.FieldType));
            }
        }

        Set("_desktop", HeadlessUiTestHarness.NewDesktop().Desktop);
        Set("_automationOptions", EditorAutomationOptions.Parse([]));
        Set("_windowInputSource", new FrameCachedWindowInputSource(new SilentInput()));
        Field("_editorRuntime").SetValue(_editor, null);
    }

    /// <summary>
    /// Runs one update of the editor, after <see cref="PrepareUpdate"/>. Its last step, the update of the MonoGame base class,
    /// needs the window: it fails here, once everything of the editor has run.
    /// </summary>
    public void Update()
    {
        var failure = Record.Exception(() => Call("Update", new GameTime()));
        if (failure != null)
        {
            Assert.IsType<NullReferenceException>(failure);
            Assert.Contains("Microsoft.Xna.Framework.Game.", failure.StackTrace);
        }
    }

    private sealed class SilentInput : IWindowInputSource
    {
        public WindowInputSnapshot GetSnapshot() => WindowInputSnapshot.Empty;
    }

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
