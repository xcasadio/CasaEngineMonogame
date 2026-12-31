#nullable enable
using System.Collections;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0591: the objects a click can take are read in the world at the click.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportPickReadsWorldTests : IDisposable
{
    private readonly World _world = new() { Name = "Level" };
    private readonly ViewportSelectionRig _rig;

    public ViewportPickReadsWorldTests() => _rig = new ViewportSelectionRig(_world);

    public void Dispose() => _rig.Dispose();

    // On the line of the middle of the view: the camera is at z = 50.
    private Entity Add(string name, float z)
    {
        var entity = ViewportSelectionRig.NewEntity(name, new Vector3(0, 0, z));
        _rig.Add(entity);
        return entity;
    }

    private void Click(bool add = false, bool remove = false)
    {
        var mouse = new MouseState(
            (int)ViewportSelectionRig.Middle.X, (int)ViewportSelectionRig.Middle.Y, 0,
            ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        ViewportSelectionRig.Call(
            _rig.Controller, "PickSelection",
            default(KeyboardState), mouse, new ViewportSelectionRequest(ViewportSelectionPick.OnPress, add, remove), null, null);
    }

    private int WorldWalks => (int)ViewportSelectionRig.Get(_rig.Controller, "_candidateListsBuilt")!;

    private void AssertSelection(params Entity[] expected)
        => Assert.Equal(expected.Select(entity => (object)entity.RootComponent!), _rig.Selection);

    [Fact]
    public void AClick_TakesTheNearestObject_AndReplacesTheSelection()
    {
        var far = Add("Far", 0);
        var near = Add("Near", 10);
        _rig.Select(far);

        Click();

        AssertSelection(near);
    }

    [Fact]
    public void AClickWithControl_AddsTheNearestObjectThatIsNotSelected()
    {
        var far = Add("Far", 0);
        var near = Add("Near", 10);
        Click();

        Click(add: true);

        AssertSelection(near, far);
    }

    [Fact]
    public void AClickWithAlt_RemovesTheSelectedObjectsUnderThePointer()
    {
        var far = Add("Far", 0);
        var near = Add("Near", 10);
        _rig.Select(near, far);

        Click(remove: true);

        AssertSelection();
    }

    [Fact]
    public void AnEntityHiddenByCode_IsNotTaken_WhenHiddenEntitiesAreNotPicked()
    {
        var far = Add("Far", 0);
        var near = Add("Near", 10);
        _rig.Controller.PicksHiddenEntities = false;

        near.IsVisible = false;
        Click();

        AssertSelection(far);
    }

    [Fact]
    public void AReplacedRoot_IsTakenByTheNextClick()
    {
        var entity = Add("Entity", 0);
        var root = new TransformComponent();

        entity.RootComponent = root;
        Click();

        Assert.Equal([root], _rig.Selection);
    }

    [Fact]
    public void EntitiesThatEnter_AreNotReadUntilAClick_WhichReadsTheWorldOnce()
    {
        int before = WorldWalks;

        for (int index = 0; index < 1000; index++)
        {
            Add("Entity " + index, 0);
        }

        Assert.Equal(before, WorldWalks);

        Click();

        Assert.Equal(before + 1, WorldWalks);
    }

    [Fact]
    public void OnlySelectedObjects_HaveAnAdapter()
    {
        Add("Far", 0);
        var near = Add("Near", 10);
        Add("Aside", 0).RootComponent!.LocalPosition = new Vector3(10, 0, 0);
        var adapters = (IDictionary)ViewportSelectionRig.Get(_rig.Component, "_selectionAdapters")!;

        Click();

        Assert.Equal([near.RootComponent!], adapters.Keys.Cast<object>());

        _rig.Panel.SetSelectedEntity(null!);

        Assert.Empty(adapters);
    }
}
