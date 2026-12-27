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

    [Fact]
    public void APropertyThatThrows_WhenRead_ShowsItsError_AndTheOthersTheirValues()
    {
        var (world, entity, _) = FaultyWorld();
        _world = world;
        _panel.Update();

        _panel.Select(entity.Id);

        Assert.Contains("Exception: ", Row<string>(nameof(FaultyComponent.FaultyRead)).GetValue());
        Assert.Equal(2f, Row<float>(nameof(FaultyComponent.Sound)).GetValue());
    }

    [Fact]
    public void APropertyThatThrows_WhenWritten_KeepsItsValue_AndThePanelGoesOn()
    {
        var (world, entity, _) = FaultyWorld();
        _world = world;
        _panel.Update();
        _panel.Select(entity.Id);
        var row = Row<float>(nameof(FaultyComponent.FaultyWrite));

        Assert.False(row.TrySetValue(3f));

        _panel.Update();
        Assert.Equal(1f, row.GetValue());
    }

    // A reloaded model replaces the parts of a component, its entity staying: the rows of the old parts hold what was freed.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APartReplaced_LeavesTheInspector_ShownOrNot(bool shown)
    {
        _world = WorldWith(out var parent, out _);
        var old = AddPartAndChoose(parent);
        var replacement = new FaultyComponent { Name = "New part" };
        RemovePart(parent);
        ((SceneComponent)parent.RootComponent!).AddChildComponent(replacement);

        if (shown)
        {
            _panel.Update();
        }
        else
        {
            _panel.Follow();
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(old.TryGetTarget(out _));
        Assert.Equal(parent.Id, _panel.SelectedId);
        Assert.Contains(_panel.Inspector.Tree.Roots, node => node.DisplayName == nameof(FaultyComponent));
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private WeakReference<SceneComponent> AddPartAndChoose(Entity entity)
    {
        var part = new StaticModelComponent { Name = "Old part" };
        ((SceneComponent)entity.RootComponent!).AddChildComponent(part);
        _panel.Update();
        _panel.Select(entity.Id);
        return new WeakReference<SceneComponent>(part);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void RemovePart(Entity entity)
    {
        var root = (SceneComponent)entity.RootComponent!;
        root.RemoveChildComponent(root.Children.Single());
    }

    private IInspectorProperty<T> Row<T>(string name)
        => Assert.IsAssignableFrom<IInspectorProperty<T>>(
            _panel.Inspector.Tree.Roots.SelectMany(node => node.Children).Single(node => node.Name == name).Property);

    private static (World World, Entity Entity, FaultyComponent Component) FaultyWorld()
    {
        var world = new World { Name = "Faulty" };
        var component = new FaultyComponent();
        var entity = new Entity { Name = "Faulty", RootComponent = component };
        world.AddEntity(entity);
        world.EnterPendingEntities();
        return (world, entity, component);
    }

    private sealed class FaultyComponent : SceneComponent
    {
        public float Sound { get; set; } = 2f;

        public float FaultyRead
        {
            get => throw new InvalidOperationException("read");
            set { }
        }

        public float FaultyWrite
        {
            get => 1f;
            set => throw new InvalidOperationException("write");
        }

        public override EntityComponent Clone() => new FaultyComponent();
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
