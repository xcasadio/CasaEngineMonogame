#nullable enable

using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Which world the world viewport shows around a play session: during Play the game chooses it, and Stop gives the view back the
/// current world at once. The panel is built without its constructor, which needs a window and a device.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class WorldViewportPlayModeTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.EditorPreview);
    private readonly RenderView _view = HeadlessGameRig.NewView("World Viewport");
    private readonly WorldViewportPanel _panel = Uninitialized<WorldViewportPanel>();

    public WorldViewportPlayModeTests()
    {
        var runtime = Uninitialized<HostedEditorGameAdapter>();
        SetField(typeof(CasaEngineGame), runtime, "<GameManager>k__BackingField", _rig.Manager);
        SetField(typeof(CasaEngineGame), runtime, "<InputComponent>k__BackingField", Uninitialized<InputComponent>());
        Set("_editorRuntime", runtime);
        Set("_renderView", _view);
        var gizmoController = Uninitialized<EditorViewportGizmoController>();
        SetField(typeof(EditorViewportGizmoController), gizmoController, "_gizmo", new CasaEngine.Editor.Runtime.TransformGizmos.TransformGizmo());
        Set("_gizmoController", gizmoController);
        Set("_cameraController", new EditorViewportCameraController());
    }

    [Fact]
    public void DuringPlay_TheViewKeepsTheWorldTheGameShows_NotTheCurrentOne()
    {
        var shown = Load("Shown");
        _view.World = shown;
        Load("Current");
        Set("_isPlayModeActive", true);

        Call("SynchronizeRenderViewWorld");

        Assert.Same(shown, _view.World);
    }

    [Fact]
    public void LeavingPlay_BindsTheViewToTheCurrentWorld_WithoutWaitingForADraw()
    {
        var played = Load("Played");
        _view.World = played;
        var edited = Load("Edited");
        Set("_isPlayModeActive", true);

        _panel.ExitPlayMode();

        Assert.Same(edited, _view.World);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheStepButton_IsEnabledDuringASessionOnly_AndAsksForAStep(bool isPaused)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(800, 600);
        var window = new MGWindow(desktop, 0, 0, 400, 100);
        _panel.ShowGizmoToolbar = true;
        Set("_window", window);
        Set("_playToggleButton", new MGToggleButton(window));
        Set("_pauseToggleButton", new MGToggleButton(window));
        Set("_playModeComboBox", new MGComboBox<string>(window));
        Set("_playArgumentsBox", new MGTextBox(window, 64));
        var button = (MGButton)typeof(WorldViewportPanel).GetMethod("CreateStepButton", Members)!.Invoke(_panel, null)!;
        Set("_stepButton", button);
        int steps = 0;
        _panel.StepRequested += () => steps++;

        _panel.SynchronizePlayToolbarState(false, false);
        Assert.False(button.IsEnabled);

        _panel.SynchronizePlayToolbarState(true, isPaused);
        Assert.True(button.IsEnabled);
        button.Command.Invoke(button);
        Assert.Equal(1, steps);
    }

    private World Load(string name)
    {
        var world = HeadlessGameRig.NewWorld(name, "Camera");
        _rig.Manager.SetWorldToLoad(world);
        _rig.UpdateWorld();
        return world;
    }

    private void Set(string field, object value) => SetField(typeof(WorldViewportPanel), _panel, field, value);

    private void Call(string method) => typeof(WorldViewportPanel).GetMethod(method, Members)!.Invoke(_panel, null);

    private static void SetField(Type type, object target, string field, object value)
    {
        var info = type.GetField(field, Members);
        Assert.NotNull(info);
        info.SetValue(target, value);
    }

    private static T Uninitialized<T>() where T : class
    {
        var instance = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        GC.SuppressFinalize(instance);
        return instance;
    }
}
