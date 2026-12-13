using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.History;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// <see cref="DocumentInspectorHistory"/> (ADR-0315, D2): a change made from the Inspector of a document is one entry of the editor history,
/// in the context of the document; an unchanged value adds nothing; undo and redo put the document back and the modified state follows.
/// </summary>
public sealed class DocumentInspectorHistoryTests : IDisposable
{
    private sealed class Document
    {
        public int Value;
        public string Name = "initial";
    }

    private readonly string _contextId = "panel_document_" + Guid.NewGuid().ToString("N");
    private readonly Document _document = new();
    private readonly List<bool> _changedCalls = new();
    private readonly DocumentInspectorHistory _history;

    public DocumentInspectorHistoryTests()
    {
        _history = new DocumentInspectorHistory(
            EditorHistoryContextKind.Sound,
            _changedCalls.Add,
            capture: () => $"{_document.Value}|{_document.Name}",
            restore: snapshot =>
            {
                string[] parts = snapshot.Split('|');
                _document.Value = int.Parse(parts[0]);
                _document.Name = parts[1];
            });
        _history.ContextId = _contextId;
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(_history.Context);
        EditorDirtyStateService.Current.Remove(_history.Context);
    }

    private EditorHistoryStack Stack
    {
        get
        {
            Assert.True(EditorHistoryService.Current.TryGet(_history.Context, out var stack));
            return stack;
        }
    }

    [Fact]
    public void A_Change_Is_One_Entry_Of_The_History_Of_The_Document_And_Marks_It_Modified()
    {
        Assert.False(_history.IsModified);

        var outcome = _history.Apply("Value", () => _document.Value = 5);

        Assert.Equal(DocumentChangeOutcome.Recorded, outcome);
        Assert.Equal(5, _document.Value);
        Assert.True(_history.IsModified);
        Assert.True(_history.CanUndo);
        Assert.Equal("Set Value", Stack.UndoDescription);
        Stack.Undo();
        Assert.False(_history.CanUndo);
    }

    [Fact]
    public void The_Change_Runs_Once_When_It_Is_Recorded()
    {
        int runs = 0;

        _history.Apply("Value", () =>
        {
            runs++;
            _document.Value = 5;
        });

        Assert.Equal(1, runs);
        Assert.Equal(new[] { false }, _changedCalls);
    }

    [Fact]
    public void A_Change_That_Leaves_The_Document_The_Same_Adds_Nothing()
    {
        _document.Value = 7;

        var outcome = _history.Apply("Value", () => _document.Value = 7);

        Assert.Equal(DocumentChangeOutcome.Unchanged, outcome);
        Assert.False(_history.CanUndo);
        Assert.False(_history.IsModified);
        Assert.Empty(_changedCalls);
    }

    [Fact]
    public void Undo_Puts_The_Document_Back_And_Leaves_It_Unmodified_Then_Redo_Applies_The_Change_Again()
    {
        _history.Apply("Value", () => _document.Value = 5);
        _history.Apply("Name", () => _document.Name = "edited");
        _changedCalls.Clear();

        Stack.Undo();
        Assert.Equal("initial", _document.Name);
        Assert.Equal(5, _document.Value);
        Assert.True(_history.IsModified);

        Stack.Undo();
        Assert.Equal(0, _document.Value);
        Assert.False(_history.IsModified);
        Assert.True(_history.CanRedo);

        Stack.Redo();
        Stack.Redo();
        Assert.Equal(5, _document.Value);
        Assert.Equal("edited", _document.Name);
        Assert.True(_history.IsModified);

        // An undo or a redo asks the owner to rebuild its rows.
        Assert.Equal(new[] { true, true, true, true }, _changedCalls);
    }

    [Fact]
    public void Undoing_Back_To_The_Saved_State_Leaves_The_Document_Unmodified_And_Going_Past_It_Modifies_It()
    {
        _history.Apply("Value", () => _document.Value = 5);
        _history.MarkSaved();
        Assert.False(_history.IsModified);

        _history.Apply("Value", () => _document.Value = 6);
        Assert.True(_history.IsModified);

        Stack.Undo();
        Assert.False(_history.IsModified);

        Stack.Undo();
        Assert.True(_history.IsModified);
    }

    [Fact]
    public void The_Value_Form_Records_The_Value_Before_And_After()
    {
        var outcome = _history.Apply("Value", before: 0, after: 9, set: value => _document.Value = value);

        Assert.Equal(DocumentChangeOutcome.Recorded, outcome);
        Assert.Equal(9, _document.Value);
        Assert.True(_history.IsModified);

        Stack.Undo();
        Assert.Equal(0, _document.Value);
        Assert.False(_history.IsModified);

        Stack.Redo();
        Assert.Equal(9, _document.Value);
        Assert.True(_history.IsModified);
        Assert.Equal(new[] { false, true, true }, _changedCalls);
    }

    [Fact]
    public void The_Value_Form_Adds_Nothing_When_The_Value_Is_The_Same()
    {
        var outcome = _history.Apply("Value", before: 3, after: 3, set: value => _document.Value = value);

        Assert.Equal(DocumentChangeOutcome.Unchanged, outcome);
        Assert.Equal(0, _document.Value);
        Assert.False(_history.CanUndo);
        Assert.Empty(_changedCalls);
    }

    [Fact]
    public void Without_A_Context_The_Change_Is_Made_But_Not_Recorded_And_The_Owner_Marks_Itself()
    {
        _history.ContextId = null;

        var snapshotOutcome = _history.Apply("Value", () => _document.Value = 4);
        var valueOutcome = _history.Apply("Value", before: 4, after: 8, set: value => _document.Value = value);

        Assert.Equal(DocumentChangeOutcome.Untracked, snapshotOutcome);
        Assert.Equal(DocumentChangeOutcome.Untracked, valueOutcome);
        Assert.Equal(8, _document.Value);
        Assert.False(_history.HasContext);
        Assert.False(_history.CanUndo);
        Assert.False(_history.IsModified);
        Assert.Equal(new[] { false, false }, _changedCalls);
    }

    [Fact]
    public void Clear_Forgets_The_Entries_And_ClearAndMarkSaved_Leaves_The_Document_Unmodified()
    {
        _history.Apply("Value", () => _document.Value = 5);

        _history.Clear();
        Assert.False(_history.CanUndo);
        Assert.False(_history.CanRedo);
        // A clear alone keeps the modified state: the document still differs from its last save.
        Assert.True(_history.IsModified);

        _history.Apply("Value", () => _document.Value = 6);
        _history.ClearAndMarkSaved();

        Assert.False(_history.CanUndo);
        Assert.False(_history.IsModified);
    }

    [Fact]
    public void The_Snapshot_Form_Needs_A_Snapshot()
    {
        var history = new DocumentInspectorHistory(EditorHistoryContextKind.Texture, _ => { });

        Assert.Throws<InvalidOperationException>(() => history.Apply("Value", () => { }));
    }

    [Fact]
    public void The_Slider_Editor_Is_Registered_Under_A_Key_Of_The_Editor_For_Floats_And_Integers()
    {
        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();

        var plainFloat = new InspectorProperty<float>(() => 0f, _ => true);
        var sliderFloat = plainFloat.WithEditorKey(EditorInspectorOptions.SliderEditorKey);
        var plainInteger = new InspectorProperty<int>(() => 0, _ => true);
        var sliderInteger = plainInteger.WithEditorKey(EditorInspectorOptions.SliderEditorKey);

        Assert.NotSame(registry.Resolve(plainFloat), registry.Resolve(sliderFloat));
        Assert.NotSame(registry.Resolve(plainInteger), registry.Resolve(sliderInteger));
    }
}
