using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.History;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// A colour pick of the editor (MGUI ADR-0080): the value follows the picker, and the whole pick is one entry of the history,
/// none when it ends where it started.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorColorPickTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Material, "color-pick");

    private Color _value = Color.Red;

    public EditorColorPickTests() => EditorHistoryService.Current.Remove(Context);

    public void Dispose()
    {
        EditorColorPicks.CommitOpen();
        EditorHistoryService.Current.Remove(Context);
    }

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    private (InspectorColorEditor<Color> Editor, MGColorField Field) Create()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 480);
        desktop.Windows.Add(window);
        var property = new InspectorProperty<Color>(() => _value, value =>
        {
            var before = _value;
            EditorHistoryService.Current.Execute(Context, new EditorDelegateCommand("Set Color", () => _value = value, () => _value = before));
            return true;
        });
        var editor = Assert.IsType<InspectorColorEditor<Color>>(EditorInspectorOptions.CreateEditorRegistry().Resolve(property)(window));
        editor.Bind(property);
        editor.Refresh(force: true);
        var field = Assert.IsType<MGColorField>(editor.Element);
        window.SetContent(field);
        return (editor, field);
    }

    private static void Choose(MGColorField field, Color color)
        => field.Popup.Picker.Model.PreviewValue(ColorValue.FromXnaColor(color));

    private static int UndoCount()
    {
        int count = 0;
        while (Stack.CanUndo)
        {
            Stack.Undo();
            count++;
        }

        while (Stack.CanRedo)
        {
            Stack.Redo();
        }

        return count;
    }

    [Fact]
    public void A_Colour_Is_Written_While_It_Is_Chosen_And_The_Pick_Is_One_Entry()
    {
        var (_, field) = Create();

        Assert.True(field.OpenPopup());
        Choose(field, Color.Lime);
        Assert.Equal(Color.Lime, _value);
        Choose(field, Color.Blue);
        Assert.Equal(Color.Blue, _value);
        Assert.True(field.Popup.CommitAndClose());

        Assert.Equal(1, UndoCount());
        Stack.Undo();
        Assert.Equal(Color.Red, _value);
    }

    [Fact]
    public void A_Cancelled_Pick_Puts_The_Colour_Back_Without_An_Entry()
    {
        var (_, field) = Create();

        field.OpenPopup();
        Choose(field, Color.Lime);
        field.Popup.CancelAndClose();

        Assert.Equal(Color.Red, _value);
        Assert.Equal(0, UndoCount());
        Assert.False(EditorHistoryService.Current.IsGestureOpen);
    }

    [Fact]
    public void A_Pick_That_Ends_On_Its_First_Colour_Makes_No_Entry()
    {
        var (_, field) = Create();

        field.OpenPopup();
        Choose(field, Color.Lime);
        Choose(field, Color.Red);
        field.Popup.CommitAndClose();

        Assert.Equal(Color.Red, _value);
        Assert.Equal(0, UndoCount());
    }

    [Fact]
    public void An_Editor_That_Leaves_Its_Property_Keeps_The_Open_Pick()
    {
        var (editor, field) = Create();

        field.OpenPopup();
        Choose(field, Color.Lime);
        editor.Unbind();

        Assert.False(field.Popup.IsOpen);
        Assert.Equal(Color.Lime, _value);
        Assert.Equal(1, UndoCount());
    }

    [Fact]
    public void A_Field_Taken_Off_The_Screen_Keeps_The_Open_Pick()
    {
        var (_, field) = Create();
        var window = field.SelfOrParentWindow;

        field.OpenPopup();
        Choose(field, Color.Lime);
        EditorColorPicks.Update();
        Assert.True(field.Popup.IsOpen);
        window.SetContent((MGElement)null);
        EditorColorPicks.Update();

        Assert.False(field.Popup.IsOpen);
        Assert.Equal(1, UndoCount());
    }
}
