#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The part of an entity chosen in the Inspector, and a click in the view: the real GameEditor handlers carry the selection
/// between the view and <see cref="EditorSelection"/>. Only the constructor of the editor, which needs a device, is skipped.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportInspectorPartTests : IDisposable
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private readonly World _world = new() { Name = "Level" };
    private readonly ViewportSelectionRig _rig;
    private readonly EditorSelection _selection = new();
    private readonly Entity _a;
    private readonly Entity _b;
    private readonly SceneComponent _part = new TransformComponent();

    public ViewportInspectorPartTests()
    {
        _rig = new ViewportSelectionRig(_world);
        _a = ViewportSelectionRig.NewEntity("A");
        _a.RootComponent!.AddChildComponent(_part);
        _b = ViewportSelectionRig.NewEntity("B", new Microsoft.Xna.Framework.Vector3(0, 0, -10));
        _rig.Add(_a);
        _rig.Add(_b);

        var editor = (GameEditor)RuntimeHelpers.GetUninitializedObject(typeof(GameEditor));
        GC.SuppressFinalize(editor);
        TestReflection.SetField(typeof(GameEditor), editor, "_editorSelection", _selection);
        TestReflection.SetField(typeof(GameEditor), editor, "_editorContext", EditorContextService.Current);
        TestReflection.SetField(typeof(GameEditor), editor, "_worldViewportPanel", _rig.Panel);
        TestReflection.SetField(typeof(GameEditor), editor, "_automationOptions", EditorAutomationOptions.Parse([]));
        _rig.Panel.SelectedEntityChanged += Handler<Entity>(editor, "OnViewportSelectedEntityChanged");
        _selection.SelectionChanged += Handler<Entity>(editor, "OnEditorSelectionChanged");
        _selection.ComponentSelectionChanged += Handler<EntityComponent>(editor, "OnEditorComponentSelectionChanged");
        _refresh = Handler<object?>(editor, "RefreshWorldSelectionViews", noArgument: true);
    }

    private readonly Action<object?> _refresh;

    public void Dispose() => _rig.Dispose();

    private static Action<T> Handler<T>(GameEditor editor, string name, bool noArgument = false)
    {
        var method = typeof(GameEditor).GetMethod(name, All)!;
        return noArgument
            ? _ => method.Invoke(editor, null)
            : method.CreateDelegate<Action<T>>(editor);
    }

    // What every command of the history ends with.
    private void AfterACommand() => _refresh(null);

    [Fact]
    public void AClickInTheView_DropsThePartKeptByTheInspector_AndACommandKeepsTheSelection()
    {
        _selection.SetSelectedComponent(_part);
        _rig.Click();
        _rig.Click(add: true);

        AfterACommand();

        Assert.Null(_selection.SelectedComponent);
        Assert.Same(_a, _selection.SelectedEntity);
        _rig.AssertSelection(_a, _b);
    }

    [Fact]
    public void AClickThatKeepsThePartFirst_KeepsItInTheInspector_AndTheOthersInTheView()
    {
        _selection.SetSelectedComponent(_part);

        _rig.Click(add: true);

        Assert.Same(_part, _selection.SelectedComponent);
        Assert.Equal([_part, _a.RootComponent!], _rig.Selection.Cast<object>());
    }
}
