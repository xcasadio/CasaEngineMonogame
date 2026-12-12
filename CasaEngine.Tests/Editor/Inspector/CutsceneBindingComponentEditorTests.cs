using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The play parameters of a Cutscene Binding in the Inspector (ADR-0310): a parameter the binding does not give yet can be set
/// to 0, and undoing its first value removes it. The editor history is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneBindingComponentEditorTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "cutscene-binding-editor-tests");

    public CutsceneBindingComponentEditorTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    private static CutsceneBindingComponentEditor Editor(CutsceneBindingComponent binding)
        => new(null, binding) { HistoryContext = Context };

    [Fact]
    public void AnUnsetParameter_CanBeSetToZero_AndUndoingItRemovesIt()
    {
        var binding = new CutsceneBindingComponent();
        var reach = Editor(binding).CreateParameterProperty("reach");

        Assert.True(reach.TrySetValue(0f));
        Assert.Equal(0f, binding.Parameters["reach"]);
        Assert.True(Stack.CanUndo);

        Stack.Undo();
        Assert.False(binding.Parameters.ContainsKey("reach"));

        Stack.Redo();
        Assert.Equal(0f, binding.Parameters["reach"]);
    }

    [Fact]
    public void ASetParameter_TakesANewValue_AndTheSameValueAddsNoEntry()
    {
        var binding = new CutsceneBindingComponent();
        binding.SetParameter("reach", 0.5f);
        var reach = Editor(binding).CreateParameterProperty("reach");

        Assert.True(reach.TrySetValue(0.5f));
        Assert.False(Stack.CanUndo);

        Assert.True(reach.TrySetValue(2f));
        Stack.Undo();
        Assert.Equal(0.5f, binding.Parameters["reach"]);
    }

    [Fact]
    public void ANonFiniteValue_OrASuspendedHistory_WritesNothing()
    {
        var binding = new CutsceneBindingComponent();
        var reach = Editor(binding).CreateParameterProperty("reach");

        Assert.False(reach.TrySetValue(float.NaN));
        EditorHistoryService.Current.IsSuspended = true;
        Assert.False(reach.TrySetValue(1f));
        Assert.Empty(binding.Parameters);
    }
}
