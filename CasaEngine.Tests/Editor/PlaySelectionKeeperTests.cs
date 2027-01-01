#nullable enable

using CasaEngine.Editor;
using CasaEngine.Editor.PlayMode;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The selection comes back after a play session, for what is still in the edited world.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PlaySelectionKeeperTests
{
    private readonly World _world = new() { Name = "TestWorld" };
    private readonly EditorSelection _selection = new();
    private readonly PlaySelectionKeeper _keeper = new();
    private IReadOnlyList<ITransformableObject> _view = [];

    [Fact]
    public void TheSelectedEntities_AreSelectedAgain()
    {
        var first = Add("first");
        var second = Add("second");
        _selection.SetSelectedEntity(first);
        _keeper.Capture(_selection, [first.RootComponent!, second.RootComponent!]);
        _selection.Clear();

        Restore();

        Assert.Same(first, _selection.SelectedEntity);
        Assert.Equal([first.RootComponent!, second.RootComponent!], _view);
    }

    [Fact]
    public void WhatLeftTheWorld_IsNotSelected()
    {
        var first = Add("first");
        var second = Add("second");
        _selection.SetSelectedEntity(first);
        _keeper.Capture(_selection, [first.RootComponent!, second.RootComponent!]);
        _selection.Clear();
        EditorWorldEditingService.RemoveEntity(_world, first);

        Restore();

        Assert.Null(_selection.SelectedEntity);
        Assert.Equal([second.RootComponent!], _view);
    }

    [Fact]
    public void TheSelectedComponent_AndAChildEntity_AreSelectedAgain()
    {
        var parent = Add("parent");
        var child = new Entity { Name = "child", RootComponent = new LightComponent() };
        parent.AddChild(child);
        _selection.SetSelectedComponent(child.RootComponent!);
        _keeper.Capture(_selection, [child.RootComponent!]);
        _selection.Clear();

        Restore();

        Assert.Same(child.RootComponent, _selection.SelectedComponent);
        Assert.Same(child, _selection.SelectedEntity);
    }

    [Fact]
    public void TheSelectedWorld_IsSelectedAgain()
    {
        _selection.SetSelectedWorld(_world);
        _keeper.Capture(_selection, []);
        _selection.Clear();

        Restore();

        Assert.Same(_world, _selection.SelectedWorld);
    }

    private void Restore() => _keeper.Restore(_selection, _world, items => _view = items);

    private Entity Add(string name)
    {
        var entity = new Entity { Name = name, RootComponent = new LightComponent() };
        EditorWorldEditingService.AddEntity(_world, entity);
        return entity;
    }
}
