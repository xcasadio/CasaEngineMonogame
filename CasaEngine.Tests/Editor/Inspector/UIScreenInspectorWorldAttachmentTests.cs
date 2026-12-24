using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Naming;
using CasaEngine.EditorServices.ScreenEditor.Selection;
using CasaEngine.EditorServices.ScreenEditor.Xaml;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The « World attachment » category of the inspector of a screen (ADR-0399): each change is one undoable command on the
/// attachments of the document, and the attachment follows its node when it is renamed or removed.
/// </summary>
public sealed class UIScreenInspectorWorldAttachmentTests
{
    private const string Attached = "world_attachment/world_attachment.attached";
    private const string Offset = "world_attachment/world_attachment.offset";

    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly MGDesktop _desktop;
    private readonly UIScreenDocument _document;
    private readonly UIScreenSelectionService _selection = new();
    private readonly UICommandStack _stack = new();
    private readonly UIScreenInspectorPanel _panel;
    private int _changes;
    private int _time;

    public UIScreenInspectorWorldAttachmentTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(_desktop, 0, 0, 400, 600);
        _desktop.Windows.Add(window);
        _document = new UIScreenXamlParser().Parse(
            "<Window xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\" Name=\"root\"><StackPanel Name=\"group\">" +
            "<TextBlock Name=\"badge\" Visibility=\"Hidden\" /><TextBlock Name=\"other\" /><TextBlock Name=\"other\" /><TextBlock />" +
            "</StackPanel></Window>");
        _panel = new UIScreenInspectorPanel(window, _selection);
        _panel.SetCommandStack(_stack);
        _panel.SetDocument(_document);
        _panel.WorldAttachmentModified += () => _changes++;
        window.SetContent(_panel.CreateContent());
        Select(Child(0));
    }

    private UIScreenNode Group => _document.Root!.Children[0];

    private UIScreenNode Child(int index) => Group.Children[index];

    private UIScreenWorldAttachmentData Only => Assert.Single(_document.WorldAttachments);

    private IInspectorProperty<T> Property<T>(string id) => InspectorAdoptionAssert.Property<T>(_panel.Inspector!, id);

    private bool HasRow(string id) => _panel.Inspector!.Tree.TryFind(id, out _);

    private void Select(UIScreenNode node)
    {
        _selection.Select(node.Id);
        Settle();
    }

    private void Settle()
    {
        for (int i = 0; i < 3; i++)
        {
            HeadlessUiTestHarness.AdvanceFrame(_runtime, _desktop, _time += 100);
        }
    }

    /// <summary>What the editor does after an undo or a redo.</summary>
    private void Refresh()
    {
        _panel.SetDocument(_document);
        Settle();
    }

    [Fact]
    public void AnElementIsAttached_ThenSet_ThenDetached_OneUndoStepEach()
    {
        Assert.False(Property<bool>(Attached).GetValue());
        Assert.False(HasRow(Offset));

        Assert.True(Property<bool>(Attached).TrySetValue(true));
        Settle();
        Assert.Equal("badge", Only.Element);
        Assert.Equal(1, _changes);

        Assert.True(Property<Vector2>(Offset).TrySetValue(new Vector2(0, -6)));
        Assert.Equal(new Vector2(0, -6), Only.Settings.Offset);
        Assert.Equal(2, _changes);
        // The same value again is no step.
        Assert.True(Property<Vector2>(Offset).TrySetValue(new Vector2(0, -6)));
        Assert.Equal(2, _changes);

        Assert.True(Property<bool>(Attached).TrySetValue(false));
        Settle();
        Assert.Empty(_document.WorldAttachments);
        Assert.False(HasRow(Offset));

        _stack.Undo();
        Refresh();
        Assert.Equal(new Vector2(0, -6), Property<Vector2>(Offset).GetValue());
        _stack.Undo();
        Refresh();
        Assert.Equal(Vector2.Zero, Property<Vector2>(Offset).GetValue());
        _stack.Undo();
        Refresh();
        Assert.Empty(_document.WorldAttachments);
        Assert.False(HasRow(Offset));
        Assert.False(_stack.CanUndo);

        _stack.Redo();
        _stack.Redo();
        Refresh();
        Assert.Equal(new Vector2(0, -6), Property<Vector2>(Offset).GetValue());
    }

    [Fact]
    public void EveryValue_IsWritten()
    {
        Property<bool>(Attached).TrySetValue(true);
        Settle();

        Assert.True(Property<Vector2>(Id("pivot")).TrySetValue(new Vector2(0.5f, 1f)));
        Assert.True(Property<UIWorldAttachmentBoundsMode>(Id("bounds")).TrySetValue(UIWorldAttachmentBoundsMode.Clamp));
        Assert.True(Property<float>(Id("margin_left")).TrySetValue(1));
        Assert.True(Property<float>(Id("margin_top")).TrySetValue(2));
        Assert.True(Property<float>(Id("margin_right")).TrySetValue(3));
        Assert.True(Property<float>(Id("margin_bottom")).TrySetValue(4));
        Assert.True(Property<UIWorldTargetLostMode>(Id("when_target_lost")).TrySetValue(UIWorldTargetLostMode.Keep));
        Assert.True(Property<Vector2>(Id("preview_point")).TrySetValue(new Vector2(0.25f, 0.75f)));

        Assert.True(Only.HasSameValues(new UIScreenWorldAttachmentData
        {
            Element = "badge",
            Settings = new UIWorldAttachmentSettings(new Vector2(0.5f, 1f), Vector2.Zero, UIWorldAttachmentBoundsMode.Clamp,
                new UIWorldAttachmentMargins(1, 2, 3, 4), UIWorldTargetLostMode.Keep),
            PreviewPoint = new Vector2(0.25f, 0.75f),
        }));
    }

    [Fact]
    public void AValueTheGameWouldRefuse_IsRefusedWithItsReason()
    {
        Property<bool>(Attached).TrySetValue(true);
        Settle();
        var before = Only;

        Assert.False(Property<Vector2>(Id("pivot")).TrySetValue(new Vector2(0, 1.5f)));
        Assert.Equal("Must be from 0 to 1.", Property<Vector2>(Id("pivot")).ErrorMessage);
        Assert.False(Property<Vector2>(Id("preview_point")).TrySetValue(new Vector2(-1, 0)));
        Assert.False(Property<Vector2>(Offset).TrySetValue(new Vector2(float.NaN, 0)));
        Assert.False(Property<float>(Id("margin_left")).TrySetValue(-1));
        Assert.False(Property<float>(Id("margin_left")).IsEnabled);

        Assert.True(before.HasSameValues(Only));
    }

    [Theory]
    [InlineData("root", "root")]
    [InlineData("second", "names another element")]
    [InlineData("unnamed", "name first")]
    public void AnElementThatCannotBeAttached_IsRefusedWithItsReason(string which, string expected)
    {
        Select(which switch
        {
            "root" => _document.Root!,
            "second" => Child(2),
            _ => Child(3),
        });

        Assert.False(Property<bool>(Attached).TrySetValue(true));

        Assert.Contains(expected, Property<bool>(Attached).ErrorMessage);
        Assert.Empty(_document.WorldAttachments);
        Assert.False(_stack.CanUndo);
    }

    [Fact]
    public void RenamingTheNode_RenamesItsAttachment_AndUndoGivesBothBack()
    {
        Property<bool>(Attached).TrySetValue(true);
        Settle();
        var name = Property<string>("general/name");

        Assert.False(name.TrySetValue(""));
        Assert.Contains("needs a name", name.ErrorMessage);
        Assert.False(name.TrySetValue("other"));
        Assert.Equal("badge", Child(0).Name);

        Assert.True(name.TrySetValue("label"));
        Assert.Equal("label", Only.Element);
        Select(Child(1));

        _stack.Undo();
        Assert.Equal("badge", Child(0).Name);
        Assert.Equal("badge", Only.Element);
        _stack.Redo();
        Assert.Equal("label", Only.Element);
    }

    [Fact]
    public void RemovingTheNode_OrWhatHoldsIt_RemovesItsAttachment_AndUndoGivesItBack()
    {
        Property<bool>(Attached).TrySetValue(true);
        var badge = Child(0);

        foreach (var removed in new[] { badge, Group })
        {
            _stack.Execute(new RemoveNodeCommand(_document, removed));
            Assert.Empty(_document.WorldAttachments);
            _stack.Undo();
            Assert.Equal("badge", Only.Element);
            Assert.Same(badge, Child(0));
        }

        _stack.Execute(new RemoveNodeCommand(_document, Child(1)));
        Assert.Equal("badge", Only.Element);
    }

    [Fact]
    public void ARenameWithoutADocument_OrOfAnotherNode_LeavesTheAttachments()
    {
        Property<bool>(Attached).TrySetValue(true);

        new RenameNodeCommand(Child(1), "third", _document).Execute();
        Assert.Equal("badge", Only.Element);
    }

    [Fact]
    public void AnotherNode_CannotTakeTheNameOfAnAttachedElement()
    {
        _document.SetWorldAttachments([new() { Element = "badge" }]);
        Select(Child(1));
        var name = Property<string>("general/name");

        Assert.False(name.TrySetValue("badge"));

        Assert.Contains("'badge' is already an element of world_attachments", name.ErrorMessage);
        Assert.Equal("other", Child(1).Name);
        Assert.False(_stack.CanUndo);
        Assert.True(name.TrySetValue("free"));
    }

    [Fact]
    public void AnEntryNoNodeHas_IsGivenToTheNodeThatTakesItsName()
    {
        _document.SetWorldAttachments([new() { Element = "late" }]);
        Select(Child(1));

        Assert.True(Property<string>("general/name").TrySetValue("late"));
        Settle();

        Assert.True(Property<bool>(Attached).GetValue());
        // Leaving the node closes the text transaction of the name field.
        Select(Child(2));
        _stack.Undo();
        Assert.Equal("other", Child(1).Name);
        Assert.Equal("late", Only.Element);
    }

    [Fact]
    public void ANodePastedDuplicatedOrAdded_TakesNoNameOfWorldAttachments()
    {
        _document.SetWorldAttachments([new() { Element = "late" }, new() { Element = "lbl1" }, new() { Element = "other2" }]);

        var pasted = new UIScreenNode("TextBlock") { Name = "late" };
        _stack.Execute(new PasteNodeCommand(_document, pasted, Child(0).Id));
        var duplicate = new DuplicateNodeCommand(_document, Child(2).Id);
        _stack.Execute(duplicate);

        Assert.Equal("late2", pasted.Name);
        Assert.Equal("other3", duplicate.CreatedNode!.Name);
        Assert.Equal("lbl2", UIScreenNodeNames.CreateDefaultName(_document, "TextBlock"));
    }

    /// <summary>What the editor does for Ctrl+X then Ctrl+V: the clipboard is XAML text, the attachments go beside it.</summary>
    [Fact]
    public void ACutNode_PastedBack_KeepsItsAttachment_UnderTheNameItGets()
    {
        _document.SetWorldAttachments([new() { Element = "badge", PreviewPoint = new Vector2(0.25f) }]);
        var copy = new UIScreenDocument();
        copy.SetRoot(Child(0).DeepClone());
        string clipboard = new UIScreenXamlSerializer().Serialize(copy);
        var cut = new RemoveNodeCommand(_document, Child(0));
        _stack.Execute(cut);

        foreach (string expected in new[] { "badge", "badge2" })
        {
            var node = new UIScreenXamlParser().Parse(clipboard).Root!.DeepClone();
            _stack.Execute(new PasteNodeCommand(_document, node, Child(0).Id, cut.RemovedAttachments));
            Assert.Equal(expected, node.Name);
            Assert.Equal(new Vector2(0.25f), _document.FindWorldAttachment(node)!.PreviewPoint);
        }

        _stack.Undo();
        Assert.Equal("badge", Only.Element);
        _stack.Undo();
        Assert.Empty(_document.WorldAttachments);
        _stack.Redo();
        Assert.Equal("badge", Only.Element);
        _stack.Undo();
        _stack.Undo();
        Assert.Equal("badge", Only.Element);
        Assert.Equal("badge", Child(0).Name);
    }

    private static string Id(string row) => $"world_attachment/world_attachment.{row}";
}
