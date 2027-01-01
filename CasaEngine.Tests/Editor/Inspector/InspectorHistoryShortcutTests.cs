#nullable enable

using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

[Collection(ProjectEnvironmentCollection.Name)]
public sealed class InspectorHistoryShortcutTests : IDisposable
{
    private readonly string _originalProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectPath = Path.Combine(Path.GetTempPath(), "casa-inspector-history-" + Guid.NewGuid().ToString("N"));
    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly MGWindow _window;
    private readonly EditorHistoryService _history = EditorHistoryService.Current;
    private readonly EditorHistoryContext[] _contexts =
    [
        new(EditorHistoryContextKind.VisualEffect, "inspector-history-effect"),
        new(EditorHistoryContextKind.Particle, "inspector-history-particle"),
    ];
    private KeyboardState _previous;
    private TimeSpan _elapsed;
    private VisualEffectAssetInspectorPanel? _activeEffect;

    public InspectorHistoryShortcutTests()
    {
        Directory.CreateDirectory(_projectPath);
        EngineEnvironment.ProjectPath = _projectPath;
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(height: 1600);
        _window = new MGWindow(_desktop, 0, 0, 640, 1600) { WindowStyle = WindowStyle.None };
        _desktop.Windows.Add(_window);
    }

    public void Dispose()
    {
        foreach (var context in _contexts)
        {
            _history.Remove(context);
            EditorDirtyStateService.Current.Remove(context);
        }

        _history.Deactivate();
        EngineEnvironment.ProjectPath = _originalProjectPath;
        Directory.Delete(_projectPath, recursive: true);
    }

    [Fact]
    public void Effect_Keyboard_History_Switches_From_Draft_To_Document_At_Validation()
    {
        using var panel = OpenEffect();
        var inspector = panel.Inspector!;
        var field = NumberField<double>(inspector, "effect/duration");
        Focus(field);
        var ctrlZ = new[] { Keys.LeftControl, Keys.Z };

        ReplaceWith(Keys.D2);
        Press(ctrlZ);
        Assert.Equal("1", field.Text);
        Assert.Equal(1, panel.Asset!.DurationSeconds);
        Press(Keys.LeftControl, Keys.LeftShift, Keys.Z);
        Assert.Equal("2", field.Text);
        Assert.Equal(1, panel.Asset!.DurationSeconds);
        Press(Keys.Enter);
        Assert.Equal(2, panel.Asset!.DurationSeconds);
        Assert.Same(field, _desktop.FocusedKeyboardHandler);

        // With two entries, a second execution on key repeat would undo the first edit too.
        ReplaceWith(Keys.D3);
        Press(Keys.Enter);
        Assert.Equal(3, panel.Asset!.DurationSeconds);
        Frame(new KeyboardState(ctrlZ));
        Frame(new KeyboardState(ctrlZ), 1500);
        Frame();
        Assert.Equal("2", field.Text);
        Assert.Equal(2, panel.Asset!.DurationSeconds);
        Assert.Same(field, _desktop.FocusedKeyboardHandler);

        ReplaceWith(Keys.D4);
        Press(ctrlZ);
        Press(ctrlZ);
        Assert.Equal("2", field.Text);
        Assert.Equal(2, panel.Asset!.DurationSeconds);
        Press(Keys.Enter);
        Press(Keys.LeftControl, Keys.Y);
        Assert.Equal("3", field.Text);
        Assert.Equal(3, panel.Asset!.DurationSeconds);
        Assert.Same(field, _desktop.FocusedKeyboardHandler);

        ReplaceWith(Keys.X);
        Press(Keys.Enter);
        Assert.Equal("3", field.Text);
        Assert.Equal(3, panel.Asset!.DurationSeconds);
        Press(ctrlZ);
        Assert.Equal("2", field.Text);
        Assert.Equal(2, panel.Asset!.DurationSeconds);
        Press(Keys.LeftControl, Keys.LeftShift, Keys.Z);
        Assert.Equal("3", field.Text);
        Assert.Equal(3, panel.Asset!.DurationSeconds);
        Assert.Same(field, _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void Particle_Keyboard_History_Restores_The_Inspector_Without_Focusing_The_Preview()
    {
        using var panel = new ParticleAssetInspectorPanel(_window);
        panel.SetHistoryContextId(_contexts[1].Id);
        _window.SetContent(panel.CreateContent());
        var asset = new ParticleEffectAsset { Name = "Emitter test" };
        asset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Emitter", Duration = 1 });
        panel.LoadAsset(asset, Path.Combine(_projectPath, "emitter.particle"));
        _history.SetActiveContext(_contexts[1]);
        var inspector = panel.Inspector;
        const string path = "emitters/emitter0/emission/duration";
        Assert.True(inspector.Tree.TryFind("emitters/emitter0", out var emitter));
        Assert.True(inspector.Tree.TryFind("emitters/emitter0/emission", out var emission));
        inspector.SetExpanded(emitter, true);
        inspector.SetExpanded(emission, true);
        Focus(NumberField<float>(inspector, path));

        ReplaceWith(Keys.D2);
        Press(Keys.Enter);
        Assert.Equal(2, panel.LoadedAsset!.Emitters[0].Duration);
        Assert.Same(NumberField<float>(inspector, path), _desktop.FocusedKeyboardHandler);
        Press(Keys.LeftControl, Keys.Z);
        Assert.Equal(1, panel.LoadedAsset!.Emitters[0].Duration);
        Assert.Equal("1", NumberField<float>(inspector, path).Text);
        Assert.Same(NumberField<float>(inspector, path), _desktop.FocusedKeyboardHandler);
        Press(Keys.LeftControl, Keys.Y);
        Assert.Equal(2, panel.LoadedAsset!.Emitters[0].Duration);
        Assert.Equal("2", NumberField<float>(inspector, path).Text);
        Assert.Same(NumberField<float>(inspector, path), _desktop.FocusedKeyboardHandler);
    }

    [Theory]
    [InlineData("menu")]
    [InlineData("modal")]
    [InlineData("search")]
    [InlineData("non-text")]
    public void Editor_History_Respects_Other_Keyboard_Owners(string owner)
    {
        using var panel = OpenEffect();
        var inspector = panel.Inspector!;
        var duration = NumberField<double>(inspector, "effect/duration");
        Focus(duration);
        ReplaceWith(Keys.D2);
        Press(Keys.Enter);
        Assert.Equal(2, panel.Asset!.DurationSeconds);
        Assert.True(_desktop.IsFocusedInspectorPropertyFieldIdle);

        switch (owner)
        {
            case "menu":
                var menu = MGContextMenu.CreateSimpleMenu(_window, "Actions", null, new MGSimpleContextMenuItem("open", "Open"));
                Assert.True(_desktop.TryOpenContextMenu(menu, Point.Zero));
                Assert.True(_desktop.IsFocusedInspectorPropertyFieldIdle);
                break;
            case "modal":
                var overlayHost = _desktop.OverlayHost;
                overlayHost.IsModal = true;
                var overlay = overlayHost.AddOverlay(new MGBorder(overlayHost.SelfOrParentWindow));
                Assert.True(overlayHost.TryOpen(overlay));
                Assert.Same(overlay, overlayHost.ActiveOverlay);
                Assert.True(_desktop.IsFocusedInspectorPropertyFieldIdle);
                break;
            case "search":
                inspector.IsSearchBoxVisible = true;
                Focus(inspector.SearchBox);
                break;
            case "non-text":
                Assert.True(inspector.Tree.TryFind("preview", out var preview));
                inspector.SetExpanded(preview, true);
                Assert.True(inspector.Tree.TryFind("preview/group_floor", out var loop));
                Assert.True(inspector.TryGetRow(loop, out var row));
                Focus(Assert.IsType<MGCheckBox>(row.Editor.Element));
                break;
        }

        Press(Keys.LeftControl, Keys.Z);
        Assert.Equal(owner == "non-text" ? 1 : 2, panel.Asset!.DurationSeconds);
    }

    [Theory]
    [InlineData("state")]
    [InlineData("state+native")]
    [InlineData("native-only")]
    public void Enter_Commits_The_Effect_Seed(string mode)
    {
        using var panel = OpenEffect();
        var inspector = panel.Inspector!;
        var field = NumberField<uint>(inspector, "effect/seed");
        uint before = panel.Asset!.Seed;
        Focus(field);

        ReplaceWith(Keys.D7);
        Assert.Equal("7", field.Text);
        Assert.Equal(before, panel.Asset!.Seed);

        PressEnter(mode);
        Assert.Equal(7u, panel.Asset!.Seed);
        Assert.Same(field, _desktop.FocusedKeyboardHandler);
    }

    [Theory]
    [InlineData("state")]
    [InlineData("state+native")]
    [InlineData("native-only")]
    public void Enter_Commits_The_Preview_Clip_Speed(string mode)
    {
        using var panel = OpenEffect();
        var inspector = panel.Inspector!;
        Assert.True(inspector.Tree.TryFind("preview", out var preview));
        inspector.SetExpanded(preview, true);
        var field = NumberField<float>(inspector, "preview/clip_speed");
        Assert.True(inspector.Tree.TryFind("preview/clip_speed", out var node));
        var property = Assert.IsAssignableFrom<IInspectorProperty<float>>(node.Property);
        float before = property.GetValue();
        Focus(field);

        ReplaceWith(Keys.D3);
        Assert.Equal("3", field.Text);
        Assert.Equal(before, property.GetValue());

        PressEnter(mode);
        Assert.Equal(3f, property.GetValue());
        Assert.Same(field, _desktop.FocusedKeyboardHandler);
    }

    [Theory]
    [InlineData("arguments", true)]
    [InlineData("other", false)]
    [InlineData("menu", false)]
    [InlineData("none", true)]
    public void F5_IsReadFromTheArgumentsBoxOfPlay_AndFromNoOtherTextBox(string focus, bool isRead)
    {
        var arguments = new MGTextBox(_window) { MinWidth = 100 };
        var other = new MGTextBox(_window) { MinWidth = 100 };
        var panel = new MGStackPanel(_window, Orientation.Vertical);
        panel.TryAddChild(arguments);
        panel.TryAddChild(other);
        _window.SetContent(panel);
        Frame();
        if (focus != "none")
        {
            Focus(focus == "other" ? other : arguments);
        }

        Press(Keys.D2);
        Assert.Equal(focus is "arguments" or "menu" ? "2" : string.Empty, arguments.Text);
        if (focus == "menu")
        {
            var menu = new MGContextMenu(_window);
            menu.AddButton("One", _ => { });
            Assert.True(_desktop.TryOpenContextMenu(menu, new Point(20, 20)));
        }

        Assert.Equal(isRead, GameEditor.TryGetPlayShortcut(_desktop, arguments, new KeyboardState(Keys.F5), default, out bool stop));
        Assert.False(stop);
        Assert.Equal(isRead, GameEditor.TryGetPlayShortcut(_desktop, arguments, new KeyboardState(Keys.F5, Keys.LeftShift), default, out stop));
        Assert.True(stop);
        Assert.False(GameEditor.TryGetPlayShortcut(_desktop, arguments, new KeyboardState(Keys.F5), new KeyboardState(Keys.F5), out _));

        // The start of the game disables the box: the keyboard goes to the game.
        arguments.IsEnabled = false;
        if (focus == "arguments")
        {
            Frame();
            Assert.Null(_desktop.FocusedKeyboardHandler);
        }
    }

    // F5 is read from the arguments box of Play: the load Play waits for cannot wait for that box to lose the keyboard.
    [Theory]
    [InlineData("arguments", false)]
    [InlineData("other", true)]
    [InlineData("none", false)]
    public void AFieldBeingTypedIn_HoldsTheLoadOfScripts_ButNotTheArgumentsBoxOfPlay(string focus, bool isTyping)
    {
        var arguments = new MGTextBox(_window) { MinWidth = 100 };
        var other = new MGTextBox(_window) { MinWidth = 100 };
        var panel = new MGStackPanel(_window, Orientation.Vertical);
        panel.TryAddChild(arguments);
        panel.TryAddChild(other);
        _window.SetContent(panel);
        Frame();
        if (focus != "none")
        {
            Focus(focus == "other" ? other : arguments);
        }

        Assert.Equal(isTyping, GameEditor.IsTextBeingTyped(_desktop, arguments));
    }

    [Fact]
    public void WhileTheGameHasTheKeyboard_ItsKeysDoNotNavigateInTheEditor()
    {
        int presses = 0;
        var button = new MGButton(_window, _ => presses++) { MinWidth = 100, MinHeight = 20 };
        var search = new MGTextBox(_window) { MinWidth = 100 };
        var panel = new MGStackPanel(_window, Orientation.Vertical);
        panel.TryAddChild(button);
        panel.TryAddChild(search);
        _window.SetContent(panel);
        Focus(button);
        presses = 0;

        GameEditor.LeaveNavigationToGame(_desktop, isPlaying: true, isGameViewFocused: true);
        Press(Keys.Tab);
        Assert.Same(button, _desktop.FocusedKeyboardHandler);
        Press(Keys.Enter);
        Assert.Equal(0, presses);

        // The author clicked in a panel, or the session is over.
        GameEditor.LeaveNavigationToGame(_desktop, isPlaying: true, isGameViewFocused: false);
        Press(Keys.Enter);
        Assert.Equal(1, presses);
        GameEditor.LeaveNavigationToGame(_desktop, isPlaying: true, isGameViewFocused: true);
        GameEditor.LeaveNavigationToGame(_desktop, isPlaying: false, isGameViewFocused: true);
        Press(Keys.Tab);
        Assert.Same(search, _desktop.FocusedKeyboardHandler);

        // A menu of the editor open over the game keeps its keys.
        var menu = MGContextMenu.CreateSimpleMenu(_window, "Actions", null, new MGSimpleContextMenuItem("open", "Open"));
        Assert.True(_desktop.TryOpenContextMenu(menu, Point.Zero));
        GameEditor.LeaveNavigationToGame(_desktop, isPlaying: true, isGameViewFocused: true);
        Assert.False(_desktop.IsNavigationInputSuspended);
    }

    private void PressEnter(string mode)
    {
        switch (mode)
        {
            case "state":
                Press(Keys.Enter);
                break;
            case "state+native":
                _runtime.Input.Keyboard.QueueTextInput('\r', Keys.Enter);
                Press(Keys.Enter);
                break;
            case "native-only":
                // The key went down and up between two captures: only the native character reaches the tracker.
                _runtime.Input.Keyboard.QueueTextInput('\r', Keys.Enter);
                Frame();
                Frame();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
        }
    }

    private VisualEffectAssetInspectorPanel OpenEffect()
    {
        var panel = new VisualEffectAssetInspectorPanel(_window, null, null);
        panel.SetHistoryContextId(_contexts[0].Id);
        _window.SetContent(panel.CreateInspectorContent());
        panel.LoadAsset(new VisualEffectAsset { Name = "Impact", DurationSeconds = 1 }, Path.Combine(_projectPath, "impact.vfx"));
        _history.SetActiveContext(_contexts[0]);
        _activeEffect = panel;
        return panel;
    }

    private static MGTextBox NumberField<T>(MGInspector inspector, string path)
        where T : struct, System.Numerics.INumber<T>
    {
        Assert.True(inspector.Tree.TryFind(path, out var node), path);
        Assert.True(inspector.TryGetRow(node, out var row), path);
        return Assert.IsType<InspectorNumberEditor<T>>(row.Editor).Field.TextBox;
    }

    private void Focus(MGElement control)
    {
        Frame();
        var center = control.Parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, control.LayoutBounds).Center;
        Frame(mouse: center);
        Frame(mouse: center, click: true);
        Frame(mouse: center);
        Assert.Same(control, _desktop.FocusedKeyboardHandler);
    }

    private void ReplaceWith(Keys key)
    {
        Press(Keys.LeftControl, Keys.A);
        Press(key);
    }

    private void Press(params Keys[] keys)
    {
        Frame(new KeyboardState(keys));
        Frame();
    }

    private void Frame(KeyboardState keyboard = default, int elapsedMs = 16, Point mouse = default, bool click = false)
    {
        if (GameEditor.TryGetHistoryShortcut(_desktop, keyboard, _previous, out bool redo))
        {
            Assert.True(redo ? _history.Redo() : _history.Undo());
        }

        _previous = keyboard;
        var delta = TimeSpan.FromMilliseconds(elapsedMs);
        _elapsed += delta;
        _activeEffect?.Update(new GameTime(_elapsed, delta));
        _runtime.ApplyFrame(new UpdateBaseArgs(_elapsed, delta, new MouseState(mouse.X, mouse.Y, 0,
            click ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released), keyboard));
        _desktop.Update();
    }
}
