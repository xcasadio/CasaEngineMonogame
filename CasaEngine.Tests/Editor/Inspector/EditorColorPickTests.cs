using System.Reflection;
using CasaEngine.Editor;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Remote;
using CasaEngine.Remote;
using CasaEngine.EditorServices.History;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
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

    private static readonly EditorHistoryContext OtherContext = new(EditorHistoryContextKind.Material, "color-pick-other");

    private Color _value = Color.Red;

    public EditorColorPickTests() => EditorHistoryService.Current.Remove(Context);

    public void Dispose()
    {
        EditorColorPicks.CommitOpen();
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Remove(OtherContext);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Leaving_The_Editor_With_The_Picker_Open_Keeps_The_Colour_And_Asks_To_Save(bool chooses)
    {
        var (_, field) = Create();
        using var editor = new UninitializedGameEditor();
        var asked = false;
        editor.Set("_modifiedScreensExitCoordinator", new ModifiedScreensExitCoordinator(
            () =>
            {
                // What GameEditor.GetModifiedDocumentTitles does before it looks at the documents.
                editor.Call("CommitPendingNames");
                return Stack.CanUndo ? ["Material: color-pick"] : [];
            },
            () => false, _ => { }, (_, _) => asked = true, () => true, () => { }));

        field.OpenPopup();
        if (chooses)
        {
            Choose(field, Color.Lime);
        }

        var args = (ExitingEventArgs)Activator.CreateInstance(typeof(ExitingEventArgs),
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, null, null);
        editor.Call("OnExiting", this, args);

        Assert.Equal(chooses, asked);
        Assert.Equal(chooses, args.Cancel);
        Assert.Equal(chooses ? Color.Lime : Color.Red, _value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Remote_Change_Made_During_A_Pick_Stays_When_The_Pick_Is_Dropped(bool chooses)
    {
        var (_, field) = Create();
        int other = 1;

        field.OpenPopup();
        if (chooses)
        {
            Choose(field, Color.Lime);
        }

        new EditorPointerGestureGuard().Before(new RemoteCommand("material.set_property", "test", RemoteCommand.EmptyObjectSchema, readOnly: false, destructive: true, _ => { }));
        EditorHistoryService.Current.Execute(OtherContext, new EditorDelegateCommand("Remote", () => other = 2, () => other = 1));
        field.Popup.CancelAndClose();

        Assert.Equal(2, other);
        Assert.Equal(chooses ? Color.Lime : Color.Red, _value);
    }

    [Theory]
    [InlineData("editor.status", true)]
    [InlineData("input.replay", false)]
    public void A_Command_That_Changes_Nothing_Of_The_Project_Leaves_The_Picker_Open(string name, bool readOnly)
    {
        var (_, field) = Create();

        field.OpenPopup();
        new EditorPointerGestureGuard().Before(new RemoteCommand(name, "test", RemoteCommand.EmptyObjectSchema, readOnly, destructive: false, _ => { }));

        Assert.True(field.Popup.IsOpen);
    }

    [Theory]
    [InlineData(ButtonState.Pressed, ButtonState.Released)]
    [InlineData(ButtonState.Released, ButtonState.Pressed)]
    public void The_Click_Outside_That_Closes_The_Picker_Is_Not_For_The_Viewports(ButtonState left, ButtonState right)
    {
        var (_, field) = Create();
        var held = new MouseState(0, 0, 0, left, ButtonState.Released, right, ButtonState.Released, ButtonState.Released);
        var free = new MouseState();
        field.OpenPopup();

        // Hover and wheel stay with the viewports while the picker is open.
        Assert.False(EditorColorPicks.TakesViewportPointer(EditorColorPicks.IsOpen, free));
        Assert.True(EditorColorPicks.TakesViewportPointer(EditorColorPicks.IsOpen, held));

        // The release closes the picker: this frame is still spent on it, the next one is free.
        bool wasOpen = EditorColorPicks.IsOpen;
        field.Popup.CommitAndClose();
        Assert.True(EditorColorPicks.TakesViewportPointer(wasOpen, free));
        Assert.False(EditorColorPicks.TakesViewportPointer(EditorColorPicks.IsOpen, held));
    }

    [Fact]
    public void The_Picker_Of_The_Editor_Has_No_Empty_Text_Strip_And_The_Field_Keeps_Its_Text()
    {
        var (_, field) = Create();

        field.OpenPopup();

        Assert.False(field.Popup.Picker.ShowTextInput);
        Assert.True(field.ShowFieldTextInput);
    }
}

