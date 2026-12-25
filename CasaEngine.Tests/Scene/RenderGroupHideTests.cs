using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The hide of a render group (ADR-0463): an entity is drawn when it is visible and its group is not hidden, and nothing is
/// written on the members.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class RenderGroupHideTests
{
    private const string Scenery = "scenery";

    private readonly World _world = new();

    private RenderGroupSystem Groups => _world.RuntimeSystems.RenderGroups;

    [Fact]
    public void AHiddenGroup_DrawsNothing_CastsNoShadow_AndGivesNoLight_AndComesBack()
    {
        Probe floor = Add("Floor", Scenery);
        Probe wall = AddChild(floor, "Wall");
        Probe actor = Add("Actor");

        RenderGroupHideHandle hide = Groups.Hide(Scenery);

        Assert.True(hide.IsValid);
        Assert.True(Groups.IsHidden(Scenery));
        AssertDrawn(false, floor, wall);
        AssertDrawn(true, actor);
        Assert.True(floor.Owner.IsVisible);
        Assert.True(wall.Owner.IsVisibleInHierarchy);

        Assert.True(Groups.Show(hide));
        AssertDrawn(true, floor, wall, actor);
        Assert.False(hide.IsValid);
        Assert.False(Groups.Show(hide));
        Assert.False(Groups.HasHides);
    }

    [Fact]
    public void AMemberTheGameHides_BeforeOrMeanwhile_StaysHiddenWhenTheGroupComesBack()
    {
        Probe before = Add("Before", Scenery);
        Probe meanwhile = Add("Meanwhile", Scenery);
        Probe shownMeanwhile = Add("ShownMeanwhile", Scenery);
        Probe other = Add("Other", Scenery);
        before.Owner.IsVisible = false;
        shownMeanwhile.Owner.IsVisible = false;

        RenderGroupHideHandle hide = Groups.Hide(Scenery);
        meanwhile.Owner.IsVisible = false;
        shownMeanwhile.Owner.IsVisible = true;
        AssertDrawn(false, before, meanwhile, shownMeanwhile, other);

        Groups.Show(hide);
        AssertDrawn(false, before, meanwhile);
        AssertDrawn(true, shownMeanwhile, other);
    }

    [Fact]
    public void AMemberThatArrivesOrLeaves_WhileTheGroupIsHidden_FollowsItsGroup()
    {
        Probe leaves = Add("Leaves", Scenery);
        Probe destroyed = Add("Destroyed", Scenery);
        RenderGroupHideHandle hide = Groups.Hide(Scenery);

        Probe arrives = Add("Arrives", Scenery);
        AssertDrawn(false, arrives);
        leaves.Owner.GetComponent<RenderGroupComponent>().Group = "elsewhere";
        AssertDrawn(true, leaves);
        _world.RemoveEntity(destroyed.Owner);
        _world.Update(0f);

        Groups.Show(hide);
        AssertDrawn(true, arrives, leaves);
        AssertDrawn(false, destroyed);
    }

    [Fact]
    public void AChildWithAnotherMarker_FollowsItsOwnGroup_ButNotAHiddenParent()
    {
        Probe floor = Add("Floor", Scenery);
        Probe lamp = AddChild(floor, "Lamp", group: string.Empty);
        Probe prop = AddChild(lamp, "Prop", Scenery);

        RenderGroupHideHandle hide = Groups.Hide(Scenery);
        AssertDrawn(false, floor, prop);
        AssertDrawn(true, lamp);

        Groups.Show(hide);
        floor.Owner.IsVisible = false;
        AssertDrawn(false, floor, lamp, prop);
    }

    [Fact]
    public void TwoSources_HideTheGroup_UntilBothShowIt()
    {
        Probe floor = Add("Floor", Scenery);
        RenderGroupHideHandle first = Groups.Hide(Scenery);
        RenderGroupHideHandle second = Groups.Hide(Scenery);

        Groups.Show(first);
        AssertDrawn(false, floor);

        // The pooled hide is taken again: the handle of its first hold is stale and shows nothing.
        RenderGroupHideHandle third = Groups.Hide("other");
        Assert.False(Groups.Show(first));
        Assert.True(third.IsValid);

        Groups.Show(second);
        AssertDrawn(true, floor);
    }

    [Fact]
    public void AGroupTintedWhileHidden_ComesBackWithItsTint()
    {
        Probe floor = Add("Floor", Scenery);
        RenderGroupTintHandle tint = Groups.AddTint(Scenery, Vector3.Zero, 0.25f);
        RenderGroupHideHandle hide = Groups.Hide(Scenery);
        Groups.SetTint(tint, Vector3.Zero, 0.75f);
        AssertDrawn(false, floor);

        Groups.Show(hide);
        AssertDrawn(true, floor);
        Assert.Equal(0.75f, Groups.GetDrawnTint(floor.Owner).Amount);

        hide = Groups.Hide(Scenery);
        Groups.RemoveTint(tint);
        AssertDrawn(false, floor);
        Groups.Show(hide);
        Assert.True(Groups.GetDrawnTint(floor.Owner).IsNone);
    }

    [Fact]
    public void AViewThatDrawsHiddenEntities_DrawsAHiddenGroupToo()
    {
        Probe floor = Add("Floor", Scenery);
        Groups.Hide(Scenery);

        floor.Owner.Draw(0f, true);
        floor.Owner.SubmitShadowCasters(true);

        Assert.Equal((1, 1), (floor.Draws, floor.Casters));
    }

    [Fact]
    public void AClearedWorld_HoldsNoHide()
    {
        RenderGroupHideHandle hide = Groups.Hide(Scenery);

        _world.Clear();

        Assert.False(Groups.HasHides);
        Assert.False(hide.IsValid);
        Assert.Throws<ArgumentException>(() => Groups.Hide(string.Empty));
    }

    [Fact]
    public void OnARenderClock_TheHideIsDrawnByStep_AndAllocatesNothing()
    {
        Probe floor = Add("Floor", Scenery);
        var clock = new RenderInterpolationClock(0.25d);
        clock.Commit();
        Groups.Show(Groups.Hide(Scenery, clock));
        Assert.Equal(0, clock.AttachedCount);

        long before = AllocationWindow.Start();
        RenderGroupHideHandle hide = Groups.Hide(Scenery, clock);
        clock.Advance(0.25d);
        clock.Commit();
        bool atTheStep = DrawnHidden(floor.Owner, clock);
        clock.Advance(0.25d);
        bool atItsEnd = DrawnHidden(floor.Owner, clock);
        clock.Commit();
        bool after = DrawnHidden(floor.Owner, clock);
        Groups.Show(hide);
        bool shown = DrawnHidden(floor.Owner, clock);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal((false, true, true, false), (atTheStep, atItsEnd, after, shown));
        Assert.Equal(0, allocated);
    }

    private static bool DrawnHidden(Entity entity, RenderInterpolationClock clock)
    {
        clock.OpenRenderScope();
        bool hidden = entity.IsGroupDrawnHidden;
        clock.CloseRenderScope();
        return hidden;
    }

    private void AssertDrawn(bool drawn, params Probe[] probes)
    {
        (int, int, int)[] before = probes.Select(probe => (probe.Draws, probe.Casters, probe.Lights)).ToArray();
        for (int index = 0; index < _world.Entities.Count; index++)
        {
            if (_world.Entities[index].Parent == null)
            {
                _world.Entities[index].Draw(0f);
                _world.Entities[index].SubmitShadowCasters(false);
            }
        }

        WorldLightCollector.Collect(_world, new LightingContext(), default(ResolvedEnvironmentSettings));
        int expected = drawn ? 1 : 0;
        for (int index = 0; index < probes.Length; index++)
        {
            (int draws, int casters, int lights) = before[index];
            string name = probes[index].Owner?.Name ?? "destroyed";
            Assert.True(probes[index].Draws - draws == expected, $"{name}: drawn");
            Assert.True(probes[index].Casters - casters == expected, $"{name}: shadow");
            Assert.True(probes[index].Lights - lights == expected, $"{name}: light");
        }
    }

    private Probe Add(string name, string group = null)
    {
        Probe probe = Create(name, group);
        _world.AddRuntimeEntityImmediate(probe.Owner);
        return probe;
    }

    private static Probe AddChild(Probe parent, string name, string group = null)
    {
        Probe probe = Create(name, group);
        parent.Owner.AddChild(probe.Owner);
        return probe;
    }

    private static Probe Create(string name, string group)
    {
        var probe = new Probe();
        var entity = new Entity { Name = name, RootComponent = probe };
        if (group != null)
        {
            entity.AddComponent(new RenderGroupComponent { Group = group });
        }

        return probe;
    }

    /// <summary>Counts what the entity is asked to draw: its picture, its shadow and its light.</summary>
    private sealed class Probe : SceneComponent, IRenderLightSource
    {
        public int Draws { get; private set; }

        public int Casters { get; private set; }

        public int Lights { get; private set; }

        public override void Draw(float elapsedTime) => Draws++;

        internal override void SubmitShadowCasters() => Casters++;

        public void AppendLights(LightingContext lightingContext) => Lights++;

        public override EntityComponent Clone() => new Probe();
    }
}
