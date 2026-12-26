#nullable enable

using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.ProjectLauncher;
using CasaEngine.Editor.Runtime;
using CasaEngine.Engine.Environment;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using MouseButton = MGUI.Shared.Input.Mouse.MouseButton;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The four dialogs of the editor behave the same: the cross, Escape and Cancel close them and change nothing, Enter does the
/// main button, a click outside does nothing (ADR-0537). The desktop has the dark theme of the editor, whose window
/// template declares a cross without a command.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorDialogTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "editor-dialog-tests");

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "casa-dialogs-" + Guid.NewGuid().ToString("N"));
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private int _clock;
    private string? _renamed;
    private Entity? _entity;

    public EditorDialogTests()
    {
        Directory.CreateDirectory(_root);
        EngineEnvironment.ProjectPath = _root;
        EditorHistoryService.Current.Remove(Context);
        var theme = new MGTheme(MGTheme.BuiltInTheme.Dark, _harness.Desktop.DefaultFontFamily);
        _harness.Desktop.Resources.DefaultTheme = theme;
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_root, true);
    }

    public static TheoryData<string> Dialogs => new() { "asset", "component", "name", "project" };

    private MGWindow Open(string dialog)
    {
        var window = _harness.Window;
        switch (dialog)
        {
            case "asset":
                var selector = new AssetSelector(window);
                window.SetContent(selector);
                selector.OpenPickerWindow();
                break;
            case "component":
                var panel = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = Context };
                window.SetContent(panel.CreateContent());
                _entity = new Entity { Name = "e", RootComponent = new LightComponent() };
                panel.SetSelectedEntity(_entity);
                panel.ShowAddComponentDialog();
                break;
            case "name":
                new EntitiesPanel(window, () => null!).ShowNameEditor("Rename Entity", "crate", value => _renamed = value);
                break;
            default:
                new ProjectLauncherWindow(window, _ => { }, (_, _) => { }, null, _root).Show();
                break;
        }

        Frames(3);
        return Assert.IsType<MGWindow>(window.ModalWindow);
    }

    [Theory]
    [MemberData(nameof(Dialogs))]
    public void OneClickOnTheCross_ClosesIt(string dialog)
    {
        var opened = Open(dialog);

        Click(Assert.IsType<MGButton>(opened.CloseButtonElement).ActualLayoutBounds.Center);

        Assert.Empty(_harness.Window.ModalWindows);
        AssertNothingChanged();
    }

    [Theory]
    [MemberData(nameof(Dialogs))]
    public void Escape_ClosesIt_AlsoWhileAFieldIsBeingTyped(string dialog)
    {
        Open(dialog);

        Press(Keys.Escape);

        Assert.Empty(_harness.Window.ModalWindows);
        AssertNothingChanged();
    }

    [Theory]
    [MemberData(nameof(Dialogs))]
    public void AClickOutside_LeavesItOpen(string dialog)
    {
        var opened = Open(dialog);

        Click(new Point(5, 5));

        Assert.Same(opened, _harness.Window.ModalWindow);
    }

    [Theory]
    [MemberData(nameof(Dialogs))]
    public void TheFirstUsefulElement_HasTheFocusWithoutAClick(string dialog)
    {
        var opened = Open(dialog);

        MGElement? focused = _harness.Desktop.FocusedKeyboardHandler as MGElement;

        Assert.NotNull(focused);
        Assert.Same(opened, focused!.SelfOrParentWindow);
        Assert.False(focused is MGButton);
    }

    [Fact]
    public void Enter_DoesTheMainButtonOfTheNameDialog_AndRefusesAnEmptyName()
    {
        var opened = Open("name");
        var textBox = opened.TraverseVisualTree<MGTextBox>().Single();
        textBox.SetText("  ");
        Frames(1);

        Press(Keys.Enter);

        Assert.Same(opened, _harness.Window.ModalWindow);
        Assert.Null(_renamed);

        textBox.SetText("box");
        Frames(1);
        Press(Keys.Enter);

        Assert.Empty(_harness.Window.ModalWindows);
        Assert.Equal("box", _renamed);
    }

    [Fact]
    public void Enter_DoesTheMainButtonOfTheAddComponentDialog()
    {
        var opened = Open("component");
        int before = _entity!.Components.Count();
        var list = opened.TraverseVisualTree<MGListBox<string>>().Single();
        list.SelectedValue = list.ItemsSource.First();
        Frames(1);

        Press(Keys.Enter);

        Assert.Empty(_harness.Window.ModalWindows);
        Assert.Equal(before + 1, _entity.Components.Count());
    }

    [Fact]
    public void Enter_WithNothingToChoose_KeepsTheAssetAndTheProjectDialogsOpen()
    {
        var picker = Open("asset");
        Press(Keys.Enter);
        Assert.Same(picker, _harness.Window.ModalWindow);
        Press(Keys.Escape);

        // Nothing selected in the recent projects: the main button refuses, and the window stays.
        var launcher = Open("project");
        Press(Keys.Enter);
        Assert.Same(launcher, _harness.Window.ModalWindow);
    }

    [Fact]
    public void Enter_OnAButtonWithTheFocus_DoesThatButton()
    {
        var opened = Open("name");
        opened.TraverseVisualTree<MGTextBox>().Single().SetText("box");
        var cancel = opened.TraverseVisualTree<MGButton>()
            .Single(button => button.TraverseVisualTree<MGTextBlock>().Any(text => text.Text == "Cancel"));
        cancel.Focus();
        Frames(2);

        Press(Keys.Enter);

        Assert.Empty(_harness.Window.ModalWindows);
        Assert.Null(_renamed);
    }

    [Fact]
    public void Escape_WithAMessageAbove_ClosesTheMessageOnly()
    {
        var opened = Open("name");
        var messages = new EditorMessageBoxes(_harness.Desktop);
        messages.ShowMessage("Note", "Something happened.");
        Frames(3);
        Assert.NotNull(_harness.Desktop.OverlayHost.ActiveOverlay);

        Press(Keys.Escape);

        Assert.False(messages.HasPendingOrOpen);
        Assert.Same(opened, _harness.Window.ModalWindow);

        Press(Keys.Escape);
        Assert.Empty(_harness.Window.ModalWindows);
    }

    // The view reads Escape on its edge: the key that closed a dialog and is still down does not clear the selection.
    [Fact]
    public void Escape_HeldSinceTheDialog_DoesNothingInTheView()
    {
        var down = new KeyboardState(Keys.Escape);

        var step = EditorViewportGizmoInput.ReadEscape(
            down, down, isKeyboardFocused: true, isGestureOpen: false, isHandleSelected: false, allowSelectionPicking: true);

        Assert.Equal(ViewportEscapeStep.None, step);
    }

    private void AssertNothingChanged()
    {
        Assert.Null(_renamed);
        if (_entity != null)
        {
            Assert.Empty(_entity.Components);
        }

        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
    }

    private void Frames(int count)
    {
        for (int frame = 0; frame < count; frame++)
        {
            _harness.AdvanceFrame(_clock += 16);
        }
    }

    private void Press(Keys key)
    {
        _harness.AdvanceFrame(_clock += 16, pressedKeys: [key]);
        Frames(2);
    }

    private void Click(Point position)
    {
        _harness.AdvanceFrame(_clock += 16, position);
        _clock = _harness.Click(_clock + 16, position);
        _harness.AdvanceFrame(_clock += 16, position);
    }
}
