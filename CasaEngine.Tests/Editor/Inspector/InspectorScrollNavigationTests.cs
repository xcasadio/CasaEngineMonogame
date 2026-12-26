#nullable enable

using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The arrows walk an Inspector that scrolls row by row, those out of view included (MGUI ADR-0056).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class InspectorScrollNavigationTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "inspector-scroll-navigation-tests");

    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly MGWindow _window;
    private TimeSpan _elapsed;

    public InspectorScrollNavigationTests()
    {
        EditorHistoryService.Current.Remove(Context);
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop();
        _window = new MGWindow(_desktop, 0, 0, 400, 260);
        _desktop.Windows.Add(_window);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    [Theory]
    [InlineData(typeof(CollisionComponent), 260)]
    [InlineData(typeof(CollisionComponent), 190)]
    [InlineData(typeof(NavigationAgentComponent), 260)]
    [InlineData(typeof(LightComponent), 248)]
    [InlineData(typeof(DepthSortable2DComponent), 260)]
    [InlineData(typeof(CollisionComponent), 196)]
    [InlineData(typeof(DepthSortable2DComponent), 186)]
    [InlineData(typeof(LightComponent), 205)]
    public void TheArrows_WalkAScrollingInspector_DownThenUp_WithoutSkippingARow(Type componentType, int height)
    {
        _window.WindowHeight = height;
        var component = (EntityComponent)Activator.CreateInstance(componentType)!;
        var inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Tree = ComponentEditorRegistry.Create(null, component, historyContext: Context).BuildTree(),
        };
        _window.SetContent(inspector);
        Frame();
        Frame();

        // The rows that hold something to focus, top to bottom.
        List<MGElement> targets = _desktop.NavigationService.GetDirectionalNavigationTargets().ToList();
        List<InspectorNode> nodes = new();
        Collect(inspector.Tree.Roots, nodes);
        List<(string Id, InspectorRow Row)> rows = new();
        foreach (InspectorNode node in nodes)
        {
            if (inspector.TryGetRow(node, out var row) && targets.Any(row.Root.IsSelfOrAncestorOf))
                rows.Add((node.Id, row));
        }

        List<string> expected = rows.Select(x => x.Id).ToList();
        Assert.True(expected.Count > 3, string.Join(", ", expected));
        Assert.True(inspector.ScrollViewer.MaxVerticalOffset > 0);

        _desktop.QueueFocusedKeyboardHandler(targets.First(rows[0].Row.Root.IsSelfOrAncestorOf), KeyboardFocusSource.Keyboard);
        Frame();
        Frame();

        Assert.Equal(expected, Walk(NavigationDirection.Down, rows));
        expected.Reverse();
        Assert.Equal(expected, Walk(NavigationDirection.Up, rows));
    }

    private static void Collect(IReadOnlyList<InspectorNode> nodes, List<InspectorNode> result)
    {
        foreach (InspectorNode node in nodes)
        {
            result.Add(node);
            Collect(node.Children, result);
        }
    }

    private string CurrentRow(List<(string Id, InspectorRow Row)> rows)
        => rows.LastOrDefault(x => x.Row.Root.IsSelfOrAncestorOf((MGElement)_desktop.FocusedKeyboardHandler)).Id;

    /// <summary>The rows gone through by pressing one arrow until the focus stays.</summary>
    private List<string> Walk(NavigationDirection direction, List<(string Id, InspectorRow Row)> rows)
    {
        List<string> visited = new() { CurrentRow(rows) };
        for (int i = 0; i < 100; i++)
        {
            object previous = _desktop.FocusedKeyboardHandler;
            _desktop.NavigationService.NavigateTo(direction, KeyboardFocusSource.Keyboard);
            Frame();
            Frame();
            if (ReferenceEquals(previous, _desktop.FocusedKeyboardHandler))
                break;

            string row = CurrentRow(rows);
            if (row != visited[^1])
                visited.Add(row);
        }

        return visited;
    }

    private void Frame()
    {
        var delta = TimeSpan.FromMilliseconds(16);
        _elapsed += delta;
        _runtime.ApplyFrame(new UpdateBaseArgs(_elapsed, delta, new MouseState(1279, 719, 0, ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released), default(KeyboardState)));
        _desktop.Update();
    }
}
