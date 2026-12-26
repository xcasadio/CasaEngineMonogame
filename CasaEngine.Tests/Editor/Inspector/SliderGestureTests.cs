using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.Engine.Environment;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Materials.Serialization;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// A slider drag is one gesture of the editor history, so the whole drag is one undo entry (ADR-0318, D1). The gesture and the slider
/// editor are tested on a history of their own; the material and the animation clip use the editor's, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SliderGestureTests : IDisposable
{
    private static readonly EditorHistoryContext MaterialContext = new(EditorHistoryContextKind.Material, "slider-gesture-material");
    private static readonly EditorHistoryContext ClipContext = new(EditorHistoryContextKind.AnimationClip, "slider-gesture-clip");

    private readonly EditorHistoryService _history = new();
    private readonly EditorHistoryContext _context = new(EditorHistoryContextKind.Material, "slider-gesture");
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-slider-gesture-" + Guid.NewGuid().ToString("N"));
    private float _value = 0.2f;

    public SliderGestureTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(MaterialContext);
        EditorHistoryService.Current.Remove(ClipContext);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.EndGesture();
        EditorHistoryService.Current.Remove(MaterialContext);
        EditorHistoryService.Current.Remove(ClipContext);
        EditorHistoryService.Current.Deactivate();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private void SetValue(float value)
    {
        float before = _value;
        _history.Execute(_context, new EditorDelegateCommand("Set Value", () => _value = value, () => _value = before));
    }

    private static MGWindow NewWindow()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        return window;
    }

    private EditorSliderValueEditor<float> BindSlider()
    {
        var property = new InspectorProperty<float>(() => _value, value => { SetValue(value); return true; })
            .WithMetadata(new InspectorPropertyMetadata { Minimum = 0d, Maximum = 1d });
        var editor = new EditorSliderValueEditor<float>(NewWindow(), _history);
        editor.Bind(property);
        editor.Refresh(true);
        return editor;
    }

    private EditorHistoryStack Stack => _history.GetOrCreate(_context);

    private static int UndoCount(EditorHistoryStack stack)
    {
        int count = 0;
        while (stack.CanUndo)
        {
            stack.Undo();
            count++;
        }

        while (stack.CanRedo)
        {
            stack.Redo();
        }

        return count;
    }

    [Fact]
    public void The_Changes_Of_A_Gesture_Are_One_Entry_That_Undo_Puts_Back()
    {
        _history.BeginGesture("Drag");
        SetValue(0.3f);
        SetValue(0.4f);
        SetValue(0.5f);
        Assert.Equal(0.5f, _value);
        Assert.True(Stack.IsTransactionOpen);
        _history.EndGesture();

        Assert.False(Stack.IsTransactionOpen);
        Assert.Equal(1, UndoCount(Stack));
        Stack.Undo();
        Assert.Equal(0.2f, _value);
        Stack.Redo();
        Assert.Equal(0.5f, _value);
    }

    [Fact]
    public void A_Thumb_Drag_Is_One_Entry_And_A_Click_Is_One_Entry()
    {
        var editor = BindSlider();

        editor.BeginDrag();
        editor.Slider.Value = 0.3f;
        editor.Slider.Value = 0.6f;
        editor.Slider.Value = 0.9f;
        editor.EndDrag();
        Assert.Equal(0.9f, _value, 3);
        Assert.Equal(1, UndoCount(Stack));

        // Without a drag (a click on the track), the write is an entry of its own.
        editor.Slider.Value = 0.1f;
        Assert.Equal(2, UndoCount(Stack));
        Assert.False(_history.IsGestureOpen);

        Stack.Undo();
        Stack.Undo();
        Assert.Equal(0.2f, _value, 3);
    }

    [Fact]
    public void Unbinding_During_A_Drag_Leaves_No_Transaction_Open()
    {
        var editor = BindSlider();

        editor.BeginDrag();
        editor.Slider.Value = 0.7f;
        editor.Unbind();

        Assert.False(_history.IsGestureOpen);
        Assert.False(Stack.IsTransactionOpen);
        Assert.Equal(1, UndoCount(Stack));

        // The drag end that follows the unbind does nothing.
        editor.EndDrag();
        Assert.Equal(1, UndoCount(Stack));
    }

    [Fact]
    public void A_Drag_Of_A_Material_Slider_Is_One_Entry_Of_The_Material_History()
    {
        var window = NewWindow();
        var panel = new MaterialAssetInspectorPanel(window);
        panel.SetHistoryContextId(MaterialContext.Id);
        panel.CreateContent();
        var material = new MaterialAsset("lit-diffuse") { Name = "Brick" };
        material.SetPropertyValue("alpha_cutoff", MaterialValue.FromFloat(0.25f));
        panel.LoadAsset(material, Path.Combine(_projectDirectory, "Brick.material"));

        var property = InspectorAdoptionAssert.Property<float>(panel.Inspector, FindId(panel.Inspector, "alpha_cutoff"));
        var editor = Assert.IsType<EditorSliderValueEditor<float>>(panel.Inspector.EditorRegistry.Resolve(property)(window));
        editor.Bind(property);
        editor.Refresh(true);

        editor.BeginDrag();
        editor.Slider.Value = 0.4f;
        editor.Slider.Value = 0.5f;
        editor.Slider.Value = 0.6f;
        editor.EndDrag();

        Assert.True(EditorHistoryService.Current.TryGet(MaterialContext, out var stack));
        Assert.Equal(1, UndoCount(stack));
        stack.Undo();
        Assert.Equal(0.25f, property.GetValue(), 3);
    }

    [Fact]
    public void A_Drag_Of_The_Clip_Blend_Weight_Is_One_Entry_Of_The_Clip_History()
    {
        var window = NewWindow();
        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var panel = new AnimationClipPreviewPanel(window, null, runtime);
        panel.SetHistoryContextId(ClipContext.Id);
        panel.CreateInspectorContent();

        var property = InspectorAdoptionAssert.Property<float>(panel.Inspector, "playback/blendweight");
        var editor = Assert.IsType<EditorSliderValueEditor<float>>(panel.Inspector.EditorRegistry.Resolve(property)(window));
        editor.Bind(property);
        editor.Refresh(true);

        editor.BeginDrag();
        editor.Slider.Value = 0.7f;
        editor.Slider.Value = 0.8f;
        editor.EndDrag();

        Assert.True(EditorHistoryService.Current.TryGet(ClipContext, out var stack));
        Assert.Equal(1, UndoCount(stack));
        stack.Undo();
        Assert.Equal(0.5f, property.GetValue(), 3);
    }

    private static string FindId(MGInspector inspector, string name)
    {
        foreach (var node in inspector.VisibleNodes)
        {
            if (node.Kind == InspectorNodeKind.Property && node.Name == name)
            {
                return node.Id;
            }
        }

        Assert.Fail($"No row for '{name}'.");
        return null;
    }
}
