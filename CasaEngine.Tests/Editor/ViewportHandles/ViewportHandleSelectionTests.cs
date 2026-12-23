#nullable enable
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0395: when the selected handle is kept and when it is dropped.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportHandleSelectionTests
{
    private readonly World _world = new() { Name = "Level" };
    private readonly FakeHandleComponent _component = new() { Asset = new FakeHandleAsset() };
    private readonly FakeHandleComponent _otherComponent = new() { Asset = new FakeHandleAsset() };
    private readonly Entity _entity;
    private readonly ViewportHandleSelection _selection;
    private Entity? _selectedEntity;
    private EntityComponent? _selectedComponent;
    private int _changes;

    public ViewportHandleSelectionTests()
    {
        _component.Asset!.Points.AddRange([default, default, default]);
        _entity = new Entity { Name = "Curve", RootComponent = _component };
        _entity.AddComponent(_otherComponent);
        _world.AddEntity(_entity);
        _world.Update(0f);

        _selection = new ViewportHandleSelection(
            () => _selectedEntity,
            component =>
            {
                _selectedComponent = component;
                _selectedEntity = component.Owner;
            });
        _selection.Changed += () => _changes++;
    }

    private FakeHandleTarget Target() => new(_component, _component.Asset!, sharesAsset: true);

    private void SelectPoint(int index = 1) => _selection.Select(_component, FakeHandleTarget.Point(index));

    [Fact]
    public void Select_SelectsTheComponentAndKeepsItsEntity()
    {
        SelectPoint();

        Assert.Same(_component, _selectedComponent);
        Assert.Same(_entity, _selectedEntity);
        Assert.Equal(FakeHandleTarget.Point(1), _selection.GetHandle(_component));
        Assert.Null(_selection.GetHandle(_otherComponent));
        Assert.Equal(1, _changes);

        SelectPoint();
        Assert.Equal(1, _changes);
    }

    [Fact]
    public void ARefreshOfTheSameSelection_KeepsTheHandle()
    {
        SelectPoint();

        // RefreshWorldSelectionViews selects the entity, then the component.
        _selection.Synchronize(_entity, null);
        _selection.Synchronize(_entity, _component);

        Assert.True(_selection.HasHandle);
        Assert.Equal(1, _changes);
    }

    [Fact]
    public void AnotherEntity_DropsTheHandle()
    {
        SelectPoint();
        _selection.Synchronize(new Entity(), null);
        Assert.False(_selection.HasHandle);
        Assert.Null(_selection.Component);
        Assert.Equal(2, _changes);
    }

    [Fact]
    public void NoEntity_DropsTheHandle()
    {
        SelectPoint();
        _selection.Synchronize(null, null);
        Assert.False(_selection.HasHandle);
    }

    [Fact]
    public void AnotherComponentOfTheSameEntity_DropsTheHandle()
    {
        SelectPoint();
        _selection.Synchronize(_entity, _otherComponent);
        Assert.False(_selection.HasHandle);
    }

    [Fact]
    public void Validate_KeepsAnExistingHandle_AndDropsAMissingOne()
    {
        SelectPoint(2);
        _selection.Validate(Target());
        Assert.True(_selection.HasHandle);

        _component.Asset!.Points.RemoveAt(2);
        _selection.Validate(Target());
        Assert.False(_selection.HasHandle);
    }

    [Fact]
    public void Validate_WithoutTarget_AsAfterTheRemovalOfTheProvider_DropsTheHandle()
    {
        SelectPoint();
        _selection.Validate(null);
        Assert.False(_selection.HasHandle);
    }

    [Fact]
    public void Validate_WhenTheEntityIsRemoved_DropsTheHandle()
    {
        SelectPoint();
        _entity.Destroy();
        _selection.Validate(Target());
        Assert.False(_selection.HasHandle);
    }

    [Fact]
    public void RestoreFromHistory_ActsOnlyWhenTheEntityIsStillSelected()
    {
        _selectedEntity = new Entity();
        _selection.RestoreFromHistory(_component, FakeHandleTarget.Point(1));
        Assert.False(_selection.HasHandle);

        _selectedEntity = _entity;
        _selection.RestoreFromHistory(_component, FakeHandleTarget.Point(1));
        Assert.Equal(FakeHandleTarget.Point(1), _selection.Handle);

        _selection.RestoreFromHistory(_component, null);
        Assert.False(_selection.HasHandle);
    }
}
