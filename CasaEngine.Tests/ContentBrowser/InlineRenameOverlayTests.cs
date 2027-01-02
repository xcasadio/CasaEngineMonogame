using System.Reflection;
using CasaEngine.Editor.ContentBrowser.Controls;
using CasaEngine.Editor.ContentBrowser.Models;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

public class InlineRenameOverlayTests
{
    [Fact]
    public void Show_SelectsFileNameWithoutExtension()
    {
        ContentBrowserViewTestHarness harness = ContentBrowserViewTestHarness.Create();
        InlineRenameOverlay overlay = new(harness.Window);

        overlay.Show(new ContentItem(@"D:\TestAssets\hero.png", false), new Rectangle(10, 10, 120, 20), static (_, _) => true);

        MGTextBox textBox = GetRequiredPrivateField<MGTextBox>(overlay, "_textBox");
        Assert.Equal("hero.png", textBox.Text);
        Assert.NotNull(textBox.CurrentSelection);
        Assert.Equal(0, textBox.CurrentSelection!.Value.StartIndex);
        Assert.Equal("hero".Length, textBox.CurrentSelection.Value.EndIndex);
    }

    [Fact]
    public void Show_SelectsWholeNameForDirectories()
    {
        ContentBrowserViewTestHarness harness = ContentBrowserViewTestHarness.Create();
        InlineRenameOverlay overlay = new(harness.Window);

        overlay.Show(new ContentItem(@"D:\TestAssets\sprites.v2", true), new Rectangle(10, 10, 120, 20), static (_, _) => true);

        MGTextBox textBox = GetRequiredPrivateField<MGTextBox>(overlay, "_textBox");
        Assert.NotNull(textBox.CurrentSelection);
        Assert.Equal(0, textBox.CurrentSelection!.Value.StartIndex);
        Assert.Equal("sprites.v2".Length, textBox.CurrentSelection.Value.EndIndex);
    }

    [Fact]
    public void Show_SelectsWholeNameForLeadingDotFiles()
    {
        ContentBrowserViewTestHarness harness = ContentBrowserViewTestHarness.Create();
        InlineRenameOverlay overlay = new(harness.Window);

        overlay.Show(new ContentItem(@"D:\TestAssets\.gitignore", false), new Rectangle(10, 10, 120, 20), static (_, _) => true);

        MGTextBox textBox = GetRequiredPrivateField<MGTextBox>(overlay, "_textBox");
        Assert.NotNull(textBox.CurrentSelection);
        Assert.Equal(0, textBox.CurrentSelection!.Value.StartIndex);
        Assert.Equal(".gitignore".Length, textBox.CurrentSelection.Value.EndIndex);
    }

    [Fact]
    public void Cancel_RestoresFocusToRequestedElement()
    {
        ContentBrowserViewTestHarness harness = ContentBrowserViewTestHarness.Create();
        MGButton focusTarget = new(harness.Window, static _ => { });
        harness.Window.SetContent(focusTarget);

        //  The focus target must have been laid out and updated, otherwise it is not yet eligible for keyboard input.
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);

        InlineRenameOverlay overlay = new(harness.Window);
        overlay.Show(new ContentItem(@"D:\TestAssets\hero.png", false), new Rectangle(10, 10, 120, 20), static (_, _) => true, focusAfterClose: focusTarget);

        overlay.Cancel();
        harness.AdvanceFrame(32);

        Assert.False(overlay.IsOpen);
        Assert.Same(focusTarget, harness.Desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void Show_GivesKeyboardFocusToTheTextBox_OnceItIsLaidOut()
    {
        (ContentBrowserViewTestHarness harness, MGTextBox textBox, int frameMs) = ShowRenameOverFocusedElement();

        Assert.Same(textBox, harness.Desktop.FocusedKeyboardHandler);
        Assert.NotNull(textBox.CurrentSelection);
        Assert.Equal("hero".Length, textBox.CurrentSelection!.Value.EndIndex);

        //  Typing replaces the selected name and keeps the extension.
        harness.AdvanceFrame(frameMs += 16, pressedKeys: new[] { Keys.X });
        harness.AdvanceFrame(frameMs + 16);
        Assert.Equal("x.png", textBox.Text);
    }

    [Fact]
    public void CtrlA_SelectsTheWholeName()
    {
        (ContentBrowserViewTestHarness harness, MGTextBox textBox, int frameMs) = ShowRenameOverFocusedElement();

        harness.AdvanceFrame(frameMs += 16, pressedKeys: new[] { Keys.LeftControl });
        harness.AdvanceFrame(frameMs += 16, pressedKeys: new[] { Keys.LeftControl, Keys.A });
        harness.AdvanceFrame(frameMs + 16);

        Assert.Equal("hero.png", textBox.Text);
        Assert.NotNull(textBox.CurrentSelection);
        Assert.Equal(0, textBox.CurrentSelection!.Value.StartIndex);
        Assert.Equal("hero.png".Length, textBox.CurrentSelection.Value.EndIndex);
    }

    [Fact]
    public void Enter_CommitsTheTypedName_WithoutAddingALineBreak()
    {
        string? committed = null;
        string? refused = null;
        (ContentBrowserViewTestHarness harness, _, int frameMs) = ShowRenameOverFocusedElement((_, name) =>
        {
            committed = name;
            return true;
        }, reason => refused = reason);

        harness.AdvanceFrame(frameMs += 16, pressedKeys: new[] { Keys.X });
        harness.AdvanceFrame(frameMs += 16);
        harness.AdvanceFrame(frameMs += 16, pressedKeys: new[] { Keys.Enter });
        harness.AdvanceFrame(frameMs + 16);

        Assert.Null(refused);
        Assert.Equal("x.png", committed);
    }

    [Fact]
    public void Enter_WithoutTyping_ClosesAndKeepsTheName()
    {
        bool committed = false;
        string? refused = null;
        (ContentBrowserViewTestHarness harness, MGTextBox textBox, int frameMs) = ShowRenameOverFocusedElement((_, _) => committed = true, reason => refused = reason);

        harness.AdvanceFrame(frameMs += 16, pressedKeys: new[] { Keys.Enter });
        harness.AdvanceFrame(frameMs + 16);

        Assert.False(committed);
        Assert.Null(refused);
        Assert.NotSame(textBox, harness.Desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void Enter_InOverwriteMode_RemovesNoCharacter()
    {
        string? committed = null;
        (ContentBrowserViewTestHarness harness, MGTextBox textBox, int frameMs) = ShowRenameOverFocusedElement((_, name) =>
        {
            committed = name;
            return true;
        });

        harness.AdvanceFrame(frameMs += 16, pressedKeys: new[] { Keys.X });
        harness.AdvanceFrame(frameMs += 16);
        textBox.TextEntryMode = TextEntryMode.Overwrite;
        harness.AdvanceFrame(frameMs += 16, pressedKeys: new[] { Keys.Enter });
        harness.AdvanceFrame(frameMs + 16);

        Assert.Equal("x.png", committed);
    }

    [Fact]
    public void ANamePastedWithItsLineBreak_IsTheNameCommitted()
    {
        string? committed = null;
        (_, MGTextBox textBox, _) = ShowRenameOverFocusedElement((_, name) =>
        {
            committed = name;
            return true;
        });

        textBox.Text = "pasted.png\r\n";

        Assert.Equal("pasted.png", committed);
    }

    /// <summary>Opens the rename popup while another element holds keyboard focus, as the asset list does when F2 is pressed,
    /// then advances the frames that lay the popup out.</summary>
    private static (ContentBrowserViewTestHarness Harness, MGTextBox TextBox, int FrameMs) ShowRenameOverFocusedElement(
        Func<ContentItem, string, bool>? commit = null, Action<string>? refused = null)
    {
        ContentBrowserViewTestHarness harness = ContentBrowserViewTestHarness.Create();
        MGButton previousFocus = new(harness.Window, static _ => { });
        harness.Window.SetContent(previousFocus);
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);
        previousFocus.Focus();
        harness.AdvanceFrame(32);
        Assert.Same(previousFocus, harness.Desktop.FocusedKeyboardHandler);

        InlineRenameOverlay overlay = new(harness.Window) { Refused = refused };
        overlay.Show(new ContentItem(@"D:\TestAssets\hero.png", false), new Rectangle(10, 10, 120, 20), commit ?? (static (_, _) => true), focusAfterClose: previousFocus);
        MGTextBox textBox = GetRequiredPrivateField<MGTextBox>(overlay, "_textBox");

        harness.AdvanceFrame(48);
        harness.AdvanceFrame(64);
        return (harness, textBox, 64);
    }

    private static T GetRequiredPrivateField<T>(object target, string fieldName)
        where T : class
    {
        FieldInfo? field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        object? value = field.GetValue(target);
        Assert.NotNull(value);
        return Assert.IsType<T>(value);
    }
}
