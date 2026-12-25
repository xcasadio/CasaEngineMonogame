#nullable enable

using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The keys of a closed combo box of the Inspector: Tab never changes the property (MGUI ADR-0054).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class InspectorComboKeyTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "inspector-combo-key-tests");

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly MGWindow _window;
    private TimeSpan _elapsed;

    public InspectorComboKeyTests()
    {
        EditorHistoryService.Current.Remove(Context);
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(height: 1600);
        _window = new MGWindow(_desktop, 0, 0, 640, 1600) { WindowStyle = WindowStyle.None };
        _desktop.Windows.Add(_window);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    [Theory]
    [InlineData(NavigationLayerMask.Ground)]
    [InlineData(NavigationLayerMask.Ground | NavigationLayerMask.Door)]
    public void Tab_And_ShiftTab_LeaveAComboBox_AndKeepTheMask(NavigationLayerMask mask)
    {
        var agent = new NavigationAgentComponent();
        agent.Query.LayerMask = mask;
        MGElement combo = ShowLayerMaskCombo(agent);

        Focus(combo);
        Press(Keys.Tab);
        Assert.NotSame(combo, _desktop.FocusedKeyboardHandler);
        Assert.Equal(mask, agent.Query.LayerMask);

        Focus(combo);
        Press(Keys.LeftShift, Keys.Tab);
        Assert.NotSame(combo, _desktop.FocusedKeyboardHandler);
        Assert.Equal(mask, agent.Query.LayerMask);
    }

    [Theory]
    [InlineData(Keys.Down)]
    [InlineData(Keys.Up)]
    [InlineData(Keys.Home)]
    [InlineData(Keys.End)]
    public void AKey_OnACombinedMask_ChangesNothing(Keys key)
    {
        var agent = new NavigationAgentComponent();
        agent.Query.LayerMask = NavigationLayerMask.Ground | NavigationLayerMask.Door;
        MGElement combo = ShowLayerMaskCombo(agent);

        Focus(combo);
        Press(key);

        Assert.Equal(NavigationLayerMask.Ground | NavigationLayerMask.Door, agent.Query.LayerMask);
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
        // Up and Down leave the combo box, so that it never holds a gamepad; Home and End have nowhere to go.
        Assert.Equal(key is Keys.Home or Keys.End, ReferenceEquals(combo, _desktop.FocusedKeyboardHandler));
    }

    private MGElement ShowLayerMaskCombo(NavigationAgentComponent agent)
    {
        var inspector = new MGInspector(_window)
        {
            Tree = ComponentEditorRegistry.Create(null, agent, historyContext: Context).BuildTree(),
        };
        _window.SetContent(inspector);
        Assert.True(inspector.Tree.TryFind("Path query", out InspectorNode category));
        inspector.SetExpanded(category, true);
        Frame();
        Frame();

        Assert.True(inspector.Tree.TryFind("Path query/LayerMask", out InspectorNode node));
        Assert.True(inspector.TryGetRow(node, out var row));
        return Assert.IsType<MGComboBox<NavigationLayerMask>>(row.Editor.Element);
    }

    private void Focus(MGElement control)
    {
        Frame();
        Point center = control.Parent.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, control.LayoutBounds).Center;
        Frame(mouse: center);
        Frame(mouse: center, click: true);
        Frame(mouse: center);
        // The click opens the list: close it, the keyboard stays on the combo box.
        Press(Keys.Escape);
        Assert.Same(control, _desktop.FocusedKeyboardHandler);
    }

    private void Press(params Keys[] keys)
    {
        Frame(new KeyboardState(keys));
        Frame();
    }

    private void Frame(KeyboardState keyboard = default, Point mouse = default, bool click = false)
    {
        var delta = TimeSpan.FromMilliseconds(16);
        _elapsed += delta;
        _runtime.ApplyFrame(new UpdateBaseArgs(_elapsed, delta, new MouseState(mouse.X, mouse.Y, 0,
            click ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released), keyboard));
        _desktop.Update();
    }
}
