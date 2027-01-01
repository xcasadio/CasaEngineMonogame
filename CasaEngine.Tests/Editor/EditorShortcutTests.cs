#nullable enable

using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Cutscenes;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>No shortcut of the editor acts behind a modal window, whatever has the focus in that window.</summary>
public sealed class EditorShortcutTests
{
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private int _clock;

    public static TheoryData<string, Keys[], string> Shortcuts => new()
    {
        { "Play", [Keys.F5], "button" },
        { "StopPlay", [Keys.LeftShift, Keys.F5], "button" },
        { "Undo", [Keys.LeftControl, Keys.Z], "list" },
        { "Redo", [Keys.LeftControl, Keys.Y], "list" },
        { "Duplicate", [Keys.LeftControl, Keys.D], "list" },
        { "Copy", [Keys.LeftControl, Keys.C], "list" },
        { "Cut", [Keys.LeftControl, Keys.X], "list" },
        { "Paste", [Keys.LeftControl, Keys.V], "button" },
        { "Save", [Keys.LeftControl, Keys.S], "button" },
        { "Play", [Keys.F5], "list" },
        { "Save", [Keys.LeftControl, Keys.S], "field" },
    };

    [Theory]
    [MemberData(nameof(Shortcuts))]
    public void NoShortcut_ActsBehindAModalWindow(string name, Keys[] keys, string focus)
    {
        var expected = Enum.Parse<EditorShortcut>(name);
        var pressed = new KeyboardState(keys);
        Assert.Equal(expected, Read(pressed));

        var dialog = OpenDialog(focus);

        Assert.Equal(EditorShortcut.None, Read(pressed));

        dialog.TryCloseWindow();
        Frames(2);

        Assert.Equal(expected, Read(pressed));
    }

    [Fact]
    public void ControlS_Saves_WhileATextBoxHasTheFocus()
    {
        FocusAField();

        Assert.Equal(EditorShortcut.Save, Read(new KeyboardState(Keys.LeftControl, Keys.S)));
    }

    [Theory]
    [InlineData(Keys.C)]
    [InlineData(Keys.V)]
    [InlineData(Keys.X)]
    [InlineData(Keys.D)]
    [InlineData(Keys.Z)]
    [InlineData(Keys.Y)]
    public void ATextBox_KeepsTheOtherChords(Keys key)
    {
        FocusAField();

        Assert.Equal(EditorShortcut.None, Read(new KeyboardState(Keys.LeftControl, key)));
    }

    [Theory]
    [InlineData(Keys.LeftAlt)]
    [InlineData(Keys.RightAlt)]
    public void AltGrS_InATextBox_DoesNotSave(Keys alt)
    {
        FocusAField();

        Assert.Equal(EditorShortcut.None, Read(new KeyboardState(Keys.LeftControl, alt, Keys.S)));
    }

    [Fact]
    public void CommittingTheFocusedTextBox_AppliesWhatIsTyped_BeforeItReturns()
    {
        var (window, field) = FocusAField();
        string? applied = null;
        var binding = new CutsceneTextCommitBinding(window, field, _ => applied = field.Text);
        field.SetText("typed");

        Assert.True(GameEditor.CommitFocusedTextBox(_harness.Desktop));

        Assert.Equal("typed", applied);
        Assert.Null(_harness.Desktop.FocusedKeyboardHandler);
        Assert.False(GameEditor.CommitFocusedTextBox(_harness.Desktop));
        binding.Detach();
    }

    private (MGWindow Window, MGTextBox Field) FocusAField()
    {
        var window = new MGWindow(_harness.Desktop, 0, 0, 300, 200);
        var field = new MGTextBox(window);
        window.SetContent(field);
        _harness.Desktop.Windows.Add(window);
        Frames(2);
        field.Focus();
        Frames(2);
        Assert.Same(field, _harness.Desktop.FocusedKeyboardHandler);
        return (window, field);
    }

    private EditorShortcut Read(KeyboardState pressed)
        => GameEditor.ReadEditorShortcut(_harness.Desktop, null, pressed, default);

    private MGWindow OpenDialog(string focus)
    {
        var dialog = new EditorDialog(_harness.Window, 300, 300, "Modal");
        var content = new MGStackPanel(dialog.Window, Orientation.Vertical);
        var list = new MGListBox<string>(dialog.Window);
        list.SetItemsSource(new List<string> { "a", "b" });
        var button = new MGButton(dialog.Window, _ => { });
        button.SetContent(new MGTextBlock(dialog.Window, "b"));
        var field = new MGTextBox(dialog.Window);
        content.TryAddChild(list);
        content.TryAddChild(button);
        content.TryAddChild(field);
        MGElement initial = focus == "list" ? list : focus == "button" ? button : field;
        dialog.Open(content, initial, () => false);
        Frames(3);
        Assert.Same(initial, _harness.Desktop.FocusedKeyboardHandler);
        return dialog.Window;
    }

    private void Frames(int count)
    {
        for (int frame = 0; frame < count; frame++)
        {
            _harness.AdvanceFrame(_clock += 16);
        }
    }
}
