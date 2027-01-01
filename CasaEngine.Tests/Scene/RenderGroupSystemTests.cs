using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The render groups of a world (ADR-0436 D1, D2): which group an entity belongs to, how the tints of a group add up and go
/// away.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class RenderGroupSystemTests : IDisposable
{
    private const string Scenery = "scenery";

    private static readonly Vector3 Red = new(1f, 0f, 0f);
    private static readonly Vector3 Blue = new(0f, 0f, 1f);

    private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0, 1]));
    private readonly CapturingLogger _logger = new();

    public RenderGroupSystemTests()
    {
        Logs.AddLogger(_logger);
    }

    public void Dispose()
    {
        Logs.RemoveLogger(_logger);
        _rig.Dispose();
    }

    private World World => _rig.World;

    private RenderGroupSystem Groups => World.RuntimeSystems.RenderGroups;

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }

        public void WriteTrace(string msg) { }

        public void WriteDebug(string msg) { }

        public void WriteInfo(string msg) { }

        public void WriteWarning(string msg) => Warnings.Add(msg);

        public void WriteError(string msg) { }
    }

    private static Entity NewEntity(string name, string group = null)
    {
        var entity = new Entity { Name = name, RootComponent = new TransformComponent() };
        if (group != null)
        {
            entity.AddComponent(new RenderGroupComponent { Group = group });
        }

        return entity;
    }

    private Entity Enter(Entity entity)
    {
        World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
        return entity;
    }

    private static RenderGroupComponent Marker(Entity entity) => entity.Components.OfType<RenderGroupComponent>().First();

    // The modulation colour of a surface after a tint, as the shaders compute it.
    private static Vector3 Apply(Vector3 modulation, RenderGroupTint tint) => Vector3.Lerp(modulation, tint.Color, tint.Amount);

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, 1e-5f);
        Assert.Equal(expected.Y, actual.Y, 1e-5f);
        Assert.Equal(expected.Z, actual.Z, 1e-5f);
    }

    // ---- members ----

    [Fact]
    public void AnEntityWithoutMarker_IsInNoGroup()
    {
        Assert.Null(Groups.GetGroup(Enter(NewEntity("Lamp"))));
        Assert.Null(Groups.GetGroup(null));
    }

    [Fact]
    public void AMarker_ReachesTheChildrenOfItsEntity()
    {
        Entity parent = Enter(NewEntity("House", Scenery));
        Entity child = NewEntity("Door");
        Entity grandchild = NewEntity("Handle");
        parent.AddChild(child);
        child.AddChild(grandchild);

        Assert.Equal(Scenery, Groups.GetGroup(parent));
        Assert.Equal(Scenery, Groups.GetGroup(child));
        Assert.Equal(Scenery, Groups.GetGroup(grandchild));
    }

    [Fact]
    public void TheNearestMarkerWins_AndAnEmptyOneExcludes()
    {
        Entity parent = Enter(NewEntity("House", Scenery));
        Entity other = NewEntity("Sign", "signs");
        Entity excluded = NewEntity("Guard", string.Empty);
        Entity underExcluded = NewEntity("Sword");
        parent.AddChild(other);
        parent.AddChild(excluded);
        excluded.AddChild(underExcluded);

        Assert.Equal("signs", Groups.GetGroup(other));
        Assert.Null(Groups.GetGroup(excluded));
        Assert.Null(Groups.GetGroup(underExcluded));
    }

    [Fact]
    public void AnEntityMovedToAnotherParent_FollowsItsGroup()
    {
        Entity first = Enter(NewEntity("First", "first"));
        Entity second = Enter(NewEntity("Second", "second"));
        Entity child = NewEntity("Child");
        first.AddChild(child);
        Assert.Equal("first", Groups.GetGroup(child));

        first.RemoveChild(child);
        second.AddChild(child);

        Assert.Equal("second", Groups.GetGroup(child));
    }

    [Fact]
    public void AMarkerRenamed_OrItsEntityDisabled_ChangesTheGroupAtOnce()
    {
        Entity parent = Enter(NewEntity("House", Scenery));
        RenderGroupComponent marker = Marker(parent);

        marker.Group = "other";
        Assert.Equal("other", Groups.GetGroup(parent));
        Assert.False(Groups.HasMembers(Scenery));

        parent.IsEnabled = false;
        Assert.Null(Groups.GetGroup(parent));
        Assert.False(Groups.HasMembers("other"));

        parent.IsEnabled = true;
        Assert.Equal("other", Groups.GetGroup(parent));
        Assert.True(Groups.HasMembers("other"));
    }

    [Fact]
    public void ASecondMarker_IsIgnoredWithAWarning_AndTakesOverWhenTheFirstLeaves()
    {
        Entity entity = NewEntity("House", Scenery);
        entity.AddComponent(new RenderGroupComponent { Name = "Spare", Group = "spare" });
        Enter(entity);

        Assert.Equal(Scenery, Groups.GetGroup(entity));
        Assert.False(Groups.HasMembers("spare"));
        string warning = Assert.Single(_logger.Warnings, text => text.Contains("RenderGroupComponent"));
        Assert.Contains("House", warning);
        Assert.Contains("Spare", warning);

        entity.RemoveComponent(Marker(entity));
        Assert.Equal("spare", Groups.GetGroup(entity));
    }

    [Fact]
    public void TheMarker_RoundTripsThroughTheEditorWriter_AndItsCopyIsEqual()
    {
        Entity entity = NewEntity("House", Scenery);
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        var markerNode = (JObject)node["components"]![0]!;

        Assert.Equal(nameof(RenderGroupComponent), (string)markerNode["type"]!);
        Assert.Equal(Scenery, (string)markerNode["group"]!);

        var loaded = new Entity();
        loaded.Load(node);
        Assert.Equal(Scenery, Marker(loaded).Group);
        Assert.Equal(Scenery, Marker(entity).Clone().Group);
        Assert.Equal(string.Empty, new RenderGroupComponent { Group = null }.Group);
    }

    // ---- tints ----

    [Fact]
    public void WithoutATint_TheGroupIsNotTinted()
    {
        Entity entity = Enter(NewEntity("House", Scenery));

        Assert.False(Groups.HasTints);
        Assert.Equal(RenderGroupTint.None, Groups.GetTint(Scenery));
        Assert.Equal(RenderGroupTint.None, Groups.GetDrawnTint(entity));
    }

    [Fact]
    public void OneTint_IsGivenAsItIs_ToItsGroupOnly()
    {
        Entity member = Enter(NewEntity("House", Scenery));
        Entity outsider = Enter(NewEntity("Hero", "actors"));
        Entity unmarked = Enter(NewEntity("Rock"));

        Groups.AddTint(Scenery, Red, 0.4f);

        Assert.Equal(new RenderGroupTint(Red, 0.4f), Groups.GetDrawnTint(member));
        Assert.True(Groups.GetDrawnTint(outsider).IsNone);
        Assert.True(Groups.GetDrawnTint(unmarked).IsNone);
    }

    [Fact]
    public void SeveralTints_AddUpInTheirOrder()
    {
        (Vector3 Color, float Amount)[] sources = [(Red, 0.5f), (Blue, 0.25f), (new Vector3(2f, 2f, 0f), 0.75f)];
        var modulation = new Vector3(0.3f, 0.6f, 0.9f);
        Vector3 expected = modulation;
        foreach ((Vector3 color, float amount) in sources)
        {
            Groups.AddTint(Scenery, color, amount);
            expected = Vector3.Lerp(expected, color, amount);

            AssertClose(expected, Apply(modulation, Groups.GetTint(Scenery)));
        }
    }

    [Fact]
    public void ALastTintAtFullAmount_HidesTheOthers()
    {
        Groups.AddTint(Scenery, Red, 0.5f);
        Groups.AddTint(Scenery, Vector3.Zero, 1f);

        Assert.Equal(new RenderGroupTint(Vector3.Zero, 1f), Groups.GetTint(Scenery));
    }

    [Fact]
    public void ATintChangedByItsSource_KeepsItsRank()
    {
        RenderGroupTintHandle first = Groups.AddTint(Scenery, Red, 0.5f);
        Groups.AddTint(Scenery, Blue, 0.5f);

        Assert.True(Groups.SetTint(first, Vector3.Zero, 1f));

        AssertClose(new Vector3(0f, 0f, 0.5f), Apply(Vector3.One, Groups.GetTint(Scenery)));
    }

    [Fact]
    public void RemovingATint_GivesBackExactlyTheOthers()
    {
        RenderGroupTintHandle first = Groups.AddTint(Scenery, Red, 0.5f);
        RenderGroupTintHandle second = Groups.AddTint(Scenery, Blue, 0.25f);

        Assert.True(Groups.RemoveTint(first));
        Assert.Equal(new RenderGroupTint(Blue, 0.25f), Groups.GetTint(Scenery));

        Assert.True(Groups.RemoveTint(second));
        Assert.Equal(RenderGroupTint.None, Groups.GetTint(Scenery));
        Assert.False(Groups.HasTints);
    }

    [Fact]
    public void AStaleHandle_DoesNothing()
    {
        RenderGroupTintHandle stale = Groups.AddTint(Scenery, Red, 0.5f);
        Groups.RemoveTint(stale);
        // The pool gives the same object to the next source.
        RenderGroupTintHandle living = Groups.AddTint(Scenery, Blue, 0.25f);

        Assert.False(stale.IsValid);
        Assert.True(living.IsValid);
        Assert.NotEqual(stale, living);
        Assert.False(Groups.SetTint(stale, Vector3.Zero, 1f));
        Assert.False(Groups.RemoveTint(stale));
        Assert.False(Groups.RemoveTint(default));
        Assert.Equal(new RenderGroupTint(Blue, 0.25f), Groups.GetTint(Scenery));
    }

    [Fact]
    public void AHandleOfAnotherWorld_DoesNothing()
    {
        var other = new World();
        RenderGroupTintHandle foreign = other.RuntimeSystems.RenderGroups.AddTint(Scenery, Red, 0.5f);

        Assert.False(Groups.SetTint(foreign, Vector3.Zero, 1f));
        Assert.False(Groups.RemoveTint(foreign));
        Assert.True(foreign.IsValid);
        Assert.False(Groups.HasTints);
    }

    [Fact]
    public void ClearingTheWorld_RemovesEveryTintAndMarker()
    {
        // A world of its own: the game of the rig has no physics to release.
        var world = new World { Name = "Cleared" };
        RenderGroupSystem groups = world.RuntimeSystems.RenderGroups;
        Entity house = NewEntity("House", Scenery);
        world.AddEntityReferenceImmediate(new EntityReference { Entity = house }, house);
        RenderGroupTintHandle handle = groups.AddTint(Scenery, Red, 0.5f);
        Assert.True(groups.HasMembers(Scenery));

        world.Clear();

        Assert.False(handle.IsValid);
        Assert.False(groups.HasTints);
        Assert.Empty(groups.Markers);
        Assert.False(groups.HasMembers(Scenery));
    }

    // ---- render time (ADR-0436 D5) ----

    private RenderGroupTint DrawnOn(RenderInterpolationClock clock, Entity entity)
    {
        clock.OpenRenderScope();
        try
        {
            return Groups.GetDrawnTint(entity);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    [Fact]
    public void ATintOnARenderClock_IsDrawnByStep_AndTheOthersAtOnce()
    {
        Entity house = Enter(NewEntity("House", Scenery));
        var clock = new RenderInterpolationClock(0.1);
        clock.Advance(0.1);
        clock.Commit();
        RenderGroupTintHandle handle = Groups.AddTint(Scenery, Red, 0.25f, clock);

        // Not committed yet: the drawn step had no tint, the logic has one.
        Assert.True(DrawnOn(clock, house).IsNone);
        Assert.Equal(new RenderGroupTint(Red, 0.25f), Groups.GetTint(Scenery));
        Assert.Equal(new RenderGroupTint(Red, 0.25f), Groups.GetDrawnTint(house));

        clock.Advance(0.1);
        clock.Commit();
        Assert.True(DrawnOn(clock, house).IsNone);
        clock.Advance(0.05);
        Assert.True(DrawnOn(clock, house).IsNone);
        clock.Advance(0.05);
        Assert.Equal(new RenderGroupTint(Red, 0.25f), DrawnOn(clock, house));

        // A change of the logic waits for its commit; a pause (no time, no commit) moves nothing.
        Groups.SetTint(handle, Blue, 0.75f);
        Assert.Equal(new RenderGroupTint(Red, 0.25f), DrawnOn(clock, house));
        clock.Commit();
        Assert.Equal(new RenderGroupTint(Red, 0.25f), DrawnOn(clock, house));
        clock.Advance(0d);
        Assert.Equal(new RenderGroupTint(Red, 0.25f), DrawnOn(clock, house));
        clock.Advance(0.1);
        Assert.Equal(new RenderGroupTint(Blue, 0.75f), DrawnOn(clock, house));

        // A tint without clock beside it is drawn as soon as it is set.
        Groups.AddTint(Scenery, Red, 1f);
        Assert.Equal(new RenderGroupTint(Red, 1f), DrawnOn(clock, house));
    }

    [Fact]
    public void SeveralCommitsInAFrame_KeepTheStepBeforeTheFirst()
    {
        Entity house = Enter(NewEntity("House", Scenery));
        var clock = new RenderInterpolationClock(0.1);
        RenderGroupTintHandle handle = Groups.AddTint(Scenery, Red, 0.1f, clock);
        clock.Advance(0.1);
        clock.Commit();
        clock.Advance(0.1);
        Groups.SetTint(handle, Red, 0.2f);
        clock.Commit();
        Groups.SetTint(handle, Red, 0.3f);
        clock.Commit();

        Assert.Equal(0.1f, DrawnOn(clock, house).Amount);
        clock.Advance(0.1);
        Assert.Equal(0.3f, DrawnOn(clock, house).Amount);
    }

    [Fact]
    public void ATintThatEnds_IsDrawnUntilItsLastStep_AndARemovedOneGoesAtOnce()
    {
        Entity house = Enter(NewEntity("House", Scenery));
        RenderInterpolationClock clock = World.RuntimeSystems.CreateRenderInterpolationClock(0.1);
        var ending = new EffectElementRenderState(World, clock, null, null, null, null) { GroupTint = Groups.AddTint(Scenery, Red, 1f, clock) };
        clock.Advance(0.1);
        clock.Commit();

        ending.MarkEnded();
        Assert.True(Groups.GetTint(Scenery).IsNone);
        clock.Advance(0.1);
        clock.Commit();
        Assert.Equal(1f, DrawnOn(clock, house).Amount);
        Assert.False(ending.IsDrawnToItsEnd);
        clock.Advance(0.1);
        Assert.True(DrawnOn(clock, house).IsNone);
        clock.Commit();
        Assert.True(ending.IsDrawnToItsEnd);
        ending.Release();
        Assert.False(Groups.HasTints);
        Assert.Equal(0, clock.AttachedCount);

        RenderGroupTintHandle stopped = Groups.AddTint(Scenery, Red, 1f, clock);
        clock.Advance(0.1);
        clock.Commit();
        clock.Advance(0.1);
        Assert.Equal(1f, DrawnOn(clock, house).Amount);
        Groups.RemoveTint(stopped);
        Assert.True(DrawnOn(clock, house).IsNone);
        Assert.Equal(0, clock.AttachedCount);

        // The pooled contribution comes back without the steps of its last hold.
        Groups.AddTint(Scenery, Blue, 1f, clock);
        Assert.True(DrawnOn(clock, house).IsNone);
    }

    [Fact]
    public void ValuesOutOfRange_AreBroughtBack()
    {
        Groups.AddTint(Scenery, new Vector3(-1f, float.NaN, 3f), 2f);
        Assert.Equal(new RenderGroupTint(new Vector3(0f, 0f, 3f), 1f), Groups.GetTint(Scenery));

        Groups.AddTint("nan", Red, float.NaN);
        Assert.True(Groups.GetTint("nan").IsNone);
        Assert.Throws<ArgumentException>(() => Groups.AddTint(string.Empty, Red, 1f));
        Assert.Throws<ArgumentNullException>(() => Groups.AddTint(null, Red, 1f));
    }

    [Fact]
    public void AddingReadingAndRemovingTints_AllocatesNothingOnceWarm()
    {
        Entity parent = Enter(NewEntity("House", Scenery));
        Entity child = NewEntity("Door");
        parent.AddChild(child);
        float sum = 0f;
        for (int warmUp = 0; warmUp < 3; warmUp++)
        {
            sum += Cycle(child);
        }

        long before = AllocationWindow.Start();
        for (int index = 0; index < 10; index++)
        {
            sum += Cycle(child);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
        Assert.True(sum > 0f);
    }

    private float Cycle(Entity entity)
    {
        RenderGroupTintHandle first = Groups.AddTint(Scenery, Red, 0.5f);
        RenderGroupTintHandle second = Groups.AddTint(Scenery, Blue, 0.25f);
        Groups.SetTint(first, Blue, 0.75f);
        float amount = Groups.GetDrawnTint(entity).Amount;
        Groups.RemoveTint(first);
        Groups.RemoveTint(second);
        return amount;
    }
}
