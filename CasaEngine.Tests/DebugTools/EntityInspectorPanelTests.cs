using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The entities of a running world in the debug tools: the tree, the search, the values, and what it lets go.</summary>
public sealed class EntityInspectorPanelTests
{
    private readonly MGWindow _window;
    private readonly EntityInspectorPanel _panel;
    private World? _world;
    private double _seconds;
    private int _walks;

    public EntityInspectorPanelTests()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(800, 600);
        _window = new MGWindow(desktop, 0, 0, 500, 560);
        _panel = new EntityInspectorPanel(_window, () =>
        {
            _walks++;
            return _world!;
        }, () => _seconds);
        _window.SetContent(_panel.Root);
        desktop.Windows.Add(_window);
    }

    [Fact]
    public void TheTree_ShowsTheEntitiesAndTheirChildren()
    {
        _world = WorldWith(out var parent, out _);
        _panel.Update();

        var item = Assert.Single(_panel.Tree.Items, i => (string)i.Header == "Parent");
        Assert.Equal("Child", Assert.Single(item.Items).Header);
        Assert.NotNull(parent);
    }

    [Fact]
    public void TheSearch_KeepsTheMatchingEntitiesAndTheirParents()
    {
        _world = WorldWith(out _, out _);
        _panel.SearchText = "chi";
        _panel.Update();

        var item = Assert.Single(_panel.Tree.Items);
        Assert.Equal("Parent", item.Header);
        Assert.Single(item.Items);
    }

    [Fact]
    public void TheChosenEntity_ShowsTheValuesOfItsComponents()
    {
        _world = WorldWith(out var parent, out _);
        _panel.Update();

        _panel.Select(parent.Id);

        Assert.NotEmpty(_panel.Inspector.VisibleNodes);
    }

    [Fact]
    public void ADestroyedEntity_LeavesTheInspector()
    {
        _world = WorldWith(out var parent, out _);
        _panel.Update();
        _panel.Select(parent.Id);

        parent.Destroy();
        _seconds += 1;
        _panel.Update();

        Assert.Equal(Guid.Empty, _panel.SelectedId);
        Assert.Empty(_panel.Inspector.VisibleNodes);
    }

    [Fact]
    public void AnotherWorld_IsShown_AndTheOldOneIsLetGo()
    {
        var old = ShowAWorldAndChooseAnEntity();

        _world = new World { Name = "Next" };
        _panel.Update();

        for (int i = 0; i < 3 && IsAlive(old); i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(IsAlive(old));
        Assert.Empty(_panel.Tree.Items);
    }

    [Fact]
    public void APanelNotUpdated_LetsGoOfTheWorldItLeft()
    {
        var left = ShowAWorldAndChooseAnEntity();
        _world = new World { Name = "Second" };

        _panel.Follow();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.Equal(Guid.Empty, _panel.SelectedId);
        Assert.False(IsAlive(left));
    }

    [Fact]
    public void APanelNotUpdated_KeepsTheEntityOfTheCurrentWorld_UntilItIsDestroyed()
    {
        _world = WorldWith(out var parent, out _);
        _panel.Update();
        _panel.Select(parent.Id);

        _panel.Follow();
        Assert.Equal(parent.Id, _panel.SelectedId);

        parent.Destroy();
        _panel.Follow();
        Assert.Equal(Guid.Empty, _panel.SelectedId);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private WeakReference<World> ShowAWorldAndChooseAnEntity()
    {
        _world = WorldWith(out var parent, out _);
        _panel.Update();
        _panel.Select(parent.Id);
        var reference = new WeakReference<World>(_world);
        _world = null;
        return reference;
    }

    // Its own frame: in a Debug build a discarded out value stays in a slot of the caller, and keeps the world alive.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static bool IsAlive(WeakReference<World> reference) => reference.TryGetTarget(out _);

    private static World WorldWith(out Entity parent, out Entity child)
    {
        var world = new World { Name = "First" };
        parent = new Entity { Name = "Parent", RootComponent = new StaticModelComponent() };
        child = new Entity { Name = "Child", RootComponent = new StaticModelComponent() };
        parent.AddChild(child);
        world.AddEntity(parent);
        world.EnterPendingEntities();
        return world;
    }
}
