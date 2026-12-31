using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The world viewport draws, marks and picks the entities whose IsVisible is false, only for the view that edits the
/// world, outside Play, with the toolbar button on. None of it changes the entities.
/// </summary>
public sealed class HiddenEntitiesViewTests
{
    // ---- The setting of the view ----

    [Theory]
    [InlineData(true, false, false, true, true)]
    [InlineData(false, false, false, true, false)] // a preview: the view does not allow it, whatever the button says
    [InlineData(true, true, false, true, false)]   // a substituted world
    [InlineData(true, false, true, true, false)]   // Play
    [InlineData(true, false, false, false, false)] // button off
    [InlineData(false, true, true, false, false)]
    public void TheView_DrawsHiddenEntities_OnlyForTheEditedWorldOutsidePlayWithTheButtonOn(
        bool allows, bool hasWorldOverride, bool isPlayModeActive, bool buttonActive, bool expected)
    {
        Assert.Equal(
            expected,
            HiddenEntitiesViewRules.ShouldDrawHiddenEntities(allows, hasWorldOverride, isPlayModeActive, buttonActive));
    }

    [Fact]
    public void TheView_DrawsHiddenEntities_ForExactlyOneCombinationOfTheFourInputs()
    {
        int trueCount = 0;
        for (int bits = 0; bits < 16; bits++)
        {
            if (HiddenEntitiesViewRules.ShouldDrawHiddenEntities((bits & 1) != 0, (bits & 2) != 0, (bits & 4) != 0, (bits & 8) != 0))
            {
                trueCount++;
            }
        }

        Assert.Equal(1, trueCount);
    }

    [Fact]
    public void ThePipeline_DoesNotDrawHiddenEntities_ByDefault()
    {
        Assert.False(new OverlayViewPipeline().DrawsHiddenEntities);
    }

    // ---- What the game would not draw ----

    [Fact]
    public void AnEntity_IsHiddenInGame_WhenItOrAnAncestorIsNotVisible()
    {
        Entity parent = CreateEntity("parent", visible: true);
        Entity child = CreateEntity("child", visible: true);
        parent.AddChild(child);
        Assert.False(HiddenEntitiesViewRules.IsHiddenInGame(child));

        parent.IsVisible = false;
        Assert.True(HiddenEntitiesViewRules.IsHiddenInGame(parent));
        Assert.True(HiddenEntitiesViewRules.IsHiddenInGame(child));

        parent.IsVisible = true;
        child.IsVisible = false;
        Assert.False(HiddenEntitiesViewRules.IsHiddenInGame(parent));
        Assert.True(HiddenEntitiesViewRules.IsHiddenInGame(child));
    }

    // ---- What a click can take ----

    [Fact]
    public void TheClick_KeepsTheHiddenEntities_WhenAskedTo()
    {
        var world = new World();
        Entity visible = CreateEntity("visible", visible: true);
        Entity hidden = CreateEntity("hidden", visible: false);
        world.Entities.Add(visible);
        world.Entities.Add(hidden);

        var taken = Take(world, includeHiddenEntities: true);

        Assert.Equal(2, taken.Count);
        Assert.False(hidden.IsVisible);
    }

    [Fact]
    public void TheClick_LeavesOutAHiddenEntityAndItsSubtree_WhenTheButtonIsOff()
    {
        var world = new World();
        Entity visible = CreateEntity("visible", visible: true);
        Entity visibleChild = CreateEntity("visible child", visible: true);
        Entity hiddenChild = CreateEntity("hidden child", visible: false);
        visible.AddChild(visibleChild);
        visible.AddChild(hiddenChild);
        Entity hiddenParent = CreateEntity("hidden parent", visible: false);
        Entity childOfHidden = CreateEntity("child of hidden", visible: true);
        hiddenParent.AddChild(childOfHidden);
        world.Entities.Add(visible);
        world.Entities.Add(hiddenParent);

        var taken = Take(world, includeHiddenEntities: false);

        Assert.Equal([visibleChild, visible], taken);
        Assert.False(hiddenParent.IsVisible);
        Assert.False(hiddenChild.IsVisible);
        Assert.True(childOfHidden.IsVisible);
    }

    // Every entity here has a marker at the origin, on the line of this ray.
    private static List<Entity> Take(World world, bool includeHiddenEntities)
    {
        var ray = new Ray(new Vector3(0f, 0f, 10f), -Vector3.UnitZ);
        var taken = new List<Entity>();
        ViewportEntityPicker.Pick(world, in ray, includeHiddenEntities, taken);
        return taken;
    }

    // ---- The marks ----

    [Fact]
    public void TheCollector_MarksTheHiddenEntitiesAndTheirSubtree_AndNoVisibleOne()
    {
        var world = new World();
        Entity visible = CreateEntity("visible", visible: true);
        Entity hidden = CreateEntity("hidden", visible: false);
        Entity childOfHidden = CreateEntity("child of hidden", visible: true);
        hidden.AddChild(childOfHidden);
        world.Entities.Add(visible);
        world.Entities.Add(hidden);
        var collector = new EditorHiddenEntityOverlayCollector();

        var bounds = collector.Collect(world);

        Assert.Equal(2, bounds.Count);
        Assert.True(visible.IsVisible);
        Assert.False(hidden.IsVisible);
        Assert.True(childOfHidden.IsVisible);
    }

    [Fact]
    public void TheCollector_MarksNothing_WhenEveryEntityIsVisible()
    {
        var world = new World();
        world.Entities.Add(CreateEntity("a", visible: true));
        world.Entities.Add(CreateEntity("b", visible: true));
        var collector = new EditorHiddenEntityOverlayCollector();

        Assert.Empty(collector.Collect(world));
        Assert.Empty(collector.Collect(null));
    }

    [Fact]
    public void TheCollector_ReusesItsList_ForEachCollect()
    {
        var world = new World();
        world.Entities.Add(CreateEntity("hidden", visible: false));
        var collector = new EditorHiddenEntityOverlayCollector();

        var first = collector.Collect(world);
        var second = collector.Collect(world);

        Assert.Same(first, second);
        Assert.Single(second);
    }

    // ---- The preference ----

    [Fact]
    public void ThePreference_IsOnByDefault()
    {
        Assert.True(EditorPreferences.Default.Viewport.ShowHiddenEntities);
        Assert.True(EditorPreferencesSerializer.TryRead(string.Empty, null, out var read));
        Assert.True(read.Viewport.ShowHiddenEntities);
    }

    [Fact]
    public void ThePreference_IsWrittenAndRead()
    {
        var off = new EditorPreferences { Viewport = new ViewportPreferences { ShowHiddenEntities = false } };

        string json = EditorPreferencesSerializer.Write(off);

        Assert.True(EditorPreferencesSerializer.TryRead(json, null, out var read));
        Assert.False(read.Viewport.ShowHiddenEntities);
        Assert.Equal(off, read);
    }

    [Fact]
    public void ThePreference_KeepsItsDefault_WhenTheKeyIsMissing_AndWarnsWhenItIsMistyped()
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead("{ \"version\": 1 }", warnings.Add, out var missing));
        Assert.True(missing.Viewport.ShowHiddenEntities);
        Assert.Empty(warnings);

        Assert.True(EditorPreferencesSerializer.TryRead("{ \"viewport\": { \"show_hidden_entities\": 3 } }", warnings.Add, out var mistyped));
        Assert.True(mistyped.Viewport.ShowHiddenEntities);
        Assert.Single(warnings);
    }

    [Fact]
    public void ThePreference_SurvivesTheClamp()
    {
        var off = new EditorPreferences { Viewport = new ViewportPreferences { ShowHiddenEntities = false } };

        Assert.False(off.Clamp().Viewport.ShowHiddenEntities);
    }

    // ---- Harness ----

    private static Entity CreateEntity(string name, bool visible)
    {
        var entity = new Entity { Name = name, RootComponent = new PlainComponent() };
        entity.IsVisible = visible;
        return entity;
    }

    private sealed class PlainComponent : SceneComponent
    {
        public PlainComponent()
        {
        }

        private PlainComponent(PlainComponent other) : base(other)
        {
        }

        public override PlainComponent Clone() => new(this);
    }
}
