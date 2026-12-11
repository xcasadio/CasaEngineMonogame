using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The cutscene directors a world runs in addition to its own (ADR-0302).</summary>
public sealed class WorldCutsceneDirectorsTests
{
    private const float Step = 0.1f;

    private long _frame;

    [Fact]
    public void TwoPlaysOfTheSameAsset_RunAtOnce_WithTheirOwnClocksAndEnds()
    {
        var world = new World();
        Entity first = AddSprite(world, "Twin");
        Entity second = AddSprite(world, "Twin");
        CutsceneAsset asset = ActorAsset(1f);
        Probe a = Create(world);
        Probe b = Create(world);

        a.Director.Play(asset, Bind(("actor", first)));
        Advance(world, 3);
        b.Director.Play(asset, Bind(("actor", second)));
        Advance(world, 2);

        Assert.Equal(5, a.Director.PlayElapsedFrames);
        Assert.Equal(2, b.Director.PlayElapsedFrames);
        Assert.True(first.IsVisible);
        Assert.True(second.IsVisible);

        while (a.Ended.Count == 0)
        {
            Advance(world, 1);
        }

        // A ends three updates before B; its clock does not advance on the update that ends it, so B is two frames behind.
        Assert.False(first.IsVisible);
        Assert.True(second.IsVisible);
        Assert.Empty(b.Ended);
        Assert.Equal(2, a.Director.PlayElapsedFrames - b.Director.PlayElapsedFrames);

        Advance(world, 20);

        Assert.False(second.IsVisible);
        Assert.Equal([CutsceneRuntimeState.Completed], a.Ended);
        Assert.Equal([CutsceneRuntimeState.Completed], b.Ended);
        Assert.Equal(a.Director.PlayElapsedFrames, b.Director.PlayElapsedFrames);
        Assert.Equal(CutsceneRuntimeState.Idle, State(world.CutsceneDirector));
        Assert.Empty(world.CutsceneDirector.GetDebugSnapshot().ActiveCoroutines);
    }

    [Fact]
    public void TheClockOfAnExtraDirector_IsAdvancedByTheWorld_AfterTheCoroutines()
    {
        var world = new World();
        Probe a = Create(world);

        a.Director.Play(WaitAsset(5f));
        Advance(world, 4);

        Assert.Equal(4, a.Director.PlayElapsedFrames);
        Assert.InRange(a.Director.PlayElapsedSeconds, 0.39, 0.41);
    }

    [Fact]
    public void Clear_StopsEveryDirector_RaisesStoppedOnceForEach_AndKeepsThemRegistered()
    {
        var world = new World();
        Probe a = Create(world);
        Probe b = Create(world);
        var worldEnded = new List<CutsceneRuntimeState>();
        world.CutsceneDirector.Ended += (_, args) => worldEnded.Add(args.State);
        a.Director.Play(WaitAsset(5f));
        b.Director.Play(WaitAsset(5f));
        world.CutsceneDirector.Play(WaitAsset(5f));
        Advance(world, 2);

        world.RuntimeSystems.Clear();

        Assert.Equal([CutsceneRuntimeState.Stopped], a.Ended);
        Assert.Equal([CutsceneRuntimeState.Stopped], b.Ended);
        Assert.Equal([CutsceneRuntimeState.Stopped], worldEnded);
        Assert.False(a.Director.IsPlaying);
        Assert.False(b.Director.IsPlaying);
        Assert.False(world.CutsceneDirector.IsPlaying);

        // Still registered: a new play advances its clock.
        a.Director.Play(WaitAsset(5f));
        Advance(world, 2);
        Assert.Equal(2, a.Director.PlayElapsedFrames);
        Assert.Equal([CutsceneRuntimeState.Stopped], b.Ended);
    }

    [Fact]
    public void Release_StopsTheDirectorAtOnce_AndTheOthersKeepGoing()
    {
        var world = new World();
        Probe a = Create(world);
        Probe b = Create(world);
        Probe c = Create(world);
        a.Director.Play(WaitAsset(5f));
        b.Director.Play(WaitAsset(5f));
        c.Director.Play(WaitAsset(5f));
        Advance(world, 2);

        world.RuntimeSystems.ReleaseCutsceneDirector(b.Director);

        Assert.Equal([CutsceneRuntimeState.Stopped], b.Ended);
        Assert.False(b.Director.IsPlaying);
        Advance(world, 3);
        Assert.Equal(5, a.Director.PlayElapsedFrames);
        Assert.Equal(5, c.Director.PlayElapsedFrames);
        Assert.Equal(2, b.Director.PlayElapsedFrames);
        Assert.Empty(a.Ended);
        Assert.Empty(c.Ended);
        Assert.Equal([CutsceneRuntimeState.Stopped], b.Ended);
    }

    [Fact]
    public void Release_OfTheWorldDirector_AnUnknownOne_OrAReleasedOne_IsAUsageError()
    {
        var world = new World();
        Probe a = Create(world);

        Assert.Throws<ArgumentException>(() => world.RuntimeSystems.ReleaseCutsceneDirector(world.CutsceneDirector));
        Assert.Throws<ArgumentException>(() => world.RuntimeSystems.ReleaseCutsceneDirector(new CutsceneDirector(world)));
        Assert.Throws<ArgumentException>(() => world.RuntimeSystems.ReleaseCutsceneDirector(new World().RuntimeSystems.CreateCutsceneDirector()));
        Assert.Throws<ArgumentNullException>(() => world.RuntimeSystems.ReleaseCutsceneDirector(null!));

        world.RuntimeSystems.ReleaseCutsceneDirector(a.Director);

        Assert.Throws<ArgumentException>(() => world.RuntimeSystems.ReleaseCutsceneDirector(a.Director));
        Assert.Throws<InvalidOperationException>(() => a.Director.Play(WaitAsset(1f)));
    }

    [Fact]
    public void AnEndedHandler_ThatPlaysOnAnotherDirector_RestartsThatPlayOnly()
    {
        var world = new World();
        Probe a = Create(world);
        Probe b = Create(world);
        Probe c = Create(world);
        a.Director.Ended += (_, _) =>
        {
            if (a.Ended.Count == 1)
            {
                b.Director.Play(WaitAsset(0.4f));
            }
        };
        a.Director.Play(WaitAsset(0.3f));
        b.Director.Play(WaitAsset(5f));
        c.Director.Play(WaitAsset(5f));

        int updates = 0;
        while (a.Ended.Count == 0 && updates < 20)
        {
            Advance(world, 1);
            updates++;
        }

        // The update that ended A started B's new play: its clock starts at zero, the others' did not stop.
        Assert.Equal([CutsceneRuntimeState.Stopped], b.Ended);
        Assert.Equal(0, b.Director.PlayElapsedFrames);
        Assert.Equal(updates, c.Director.PlayElapsedFrames);
        Assert.Empty(c.Ended);

        Advance(world, 10);

        Assert.Equal([CutsceneRuntimeState.Stopped, CutsceneRuntimeState.Completed], b.Ended);
        Assert.Equal([CutsceneRuntimeState.Completed], a.Ended);
        Assert.Equal(updates + 10, c.Director.PlayElapsedFrames);
        Assert.Empty(c.Ended);
    }

    [Fact]
    public void AnEndedHandler_ThatReleasesItsOwnDirector_DuringUpdate_ShiftsNoOtherDirector()
    {
        var world = new World();
        Probe a = Create(world);
        Probe b = Create(world);
        Probe c = Create(world);
        a.Director.Ended += (_, _) => world.RuntimeSystems.ReleaseCutsceneDirector(a.Director);
        a.Director.Play(WaitAsset(0.3f));
        b.Director.Play(WaitAsset(5f));
        c.Director.Play(WaitAsset(5f));

        int updates = 0;
        while (a.Ended.Count == 0 && updates < 20)
        {
            Advance(world, 1);
            updates++;
            Assert.Equal(updates, b.Director.PlayElapsedFrames);
            Assert.Equal(updates, c.Director.PlayElapsedFrames);
        }

        Assert.Equal([CutsceneRuntimeState.Completed], a.Ended);
        Advance(world, 3);

        Assert.Equal(updates + 3, b.Director.PlayElapsedFrames);
        Assert.Equal(updates + 3, c.Director.PlayElapsedFrames);
        Assert.Empty(b.Ended);
        Assert.Empty(c.Ended);
        Assert.Throws<ArgumentException>(() => world.RuntimeSystems.ReleaseCutsceneDirector(a.Director));
    }

    [Fact]
    public void AnEndedHandler_ThatReleasesAnotherDirectorEarlierInTheList_ShiftsNoOtherDirector()
    {
        var world = new World();
        Probe a = Create(world);
        Probe b = Create(world);
        Probe c = Create(world);
        Probe d = Create(world);
        c.Director.Ended += (_, _) => world.RuntimeSystems.ReleaseCutsceneDirector(a.Director);
        a.Director.Play(WaitAsset(5f));
        b.Director.Play(WaitAsset(5f));
        c.Director.Play(WaitAsset(0.3f));
        d.Director.Play(WaitAsset(5f));

        int updates = 0;
        while (c.Ended.Count == 0 && updates < 20)
        {
            Advance(world, 1);
            updates++;
        }

        // A was released by the handler during the coroutine update, so the pass skipped its clock: B and D are not skipped.
        Assert.Equal([CutsceneRuntimeState.Stopped], a.Ended);
        Assert.Equal(updates, b.Director.PlayElapsedFrames);
        Assert.Equal(updates, d.Director.PlayElapsedFrames);
        Advance(world, 2);
        Assert.Equal(updates + 2, b.Director.PlayElapsedFrames);
        Assert.Equal(updates + 2, d.Director.PlayElapsedFrames);
        Assert.Equal(updates - 1, a.Director.PlayElapsedFrames);
        Assert.Empty(b.Ended);
        Assert.Empty(d.Ended);
    }

    [Fact]
    public void AnEndedHandler_ThatCreatesADirectorAndPlaysOnIt_DuringUpdate_StartsItsClockAtZeroNextUpdate()
    {
        var world = new World();
        Probe a = Create(world);
        Probe b = Create(world);
        Probe? created = null;
        a.Director.Ended += (_, _) =>
        {
            created = Create(world);
            created.Director.Play(WaitAsset(5f));
        };
        a.Director.Play(WaitAsset(0.3f));
        b.Director.Play(WaitAsset(5f));

        int updates = 0;
        while (a.Ended.Count == 0 && updates < 20)
        {
            Advance(world, 1);
            updates++;
        }

        Assert.NotNull(created);
        Assert.Equal(0, created!.Director.PlayElapsedFrames);
        Assert.Equal(CutsceneRuntimeState.Playing, State(created.Director));
        Assert.Equal(updates, b.Director.PlayElapsedFrames);

        Advance(world, 1);

        Assert.Equal(1, created.Director.PlayElapsedFrames);
        Assert.Equal(updates + 1, b.Director.PlayElapsedFrames);
        Assert.Empty(created.Ended);
        Assert.Empty(b.Ended);
    }

    [Fact]
    public void AnEndedHandler_ThatReleasesAnotherDirector_DuringClear_StopsEachDirectorOnce()
    {
        var world = new World();
        Probe a = Create(world);
        Probe b = Create(world);
        Probe c = Create(world);
        var worldEnded = new List<CutsceneRuntimeState>();
        world.CutsceneDirector.Ended += (_, args) => worldEnded.Add(args.State);
        a.Director.Ended += (_, _) => world.RuntimeSystems.ReleaseCutsceneDirector(b.Director);
        a.Director.Play(WaitAsset(5f));
        b.Director.Play(WaitAsset(5f));
        c.Director.Play(WaitAsset(5f));
        world.CutsceneDirector.Play(WaitAsset(5f));
        Advance(world, 2);

        world.RuntimeSystems.Clear();

        Assert.Equal([CutsceneRuntimeState.Stopped], a.Ended);
        Assert.Equal([CutsceneRuntimeState.Stopped], b.Ended);
        Assert.Equal([CutsceneRuntimeState.Stopped], c.Ended);
        Assert.Equal([CutsceneRuntimeState.Stopped], worldEnded);
        Assert.Throws<ArgumentException>(() => world.RuntimeSystems.ReleaseCutsceneDirector(b.Director));

        // A and C stay registered, B is gone.
        a.Director.Play(WaitAsset(5f));
        c.Director.Play(WaitAsset(5f));
        Advance(world, 2);
        Assert.Equal(2, a.Director.PlayElapsedFrames);
        Assert.Equal(2, c.Director.PlayElapsedFrames);
    }

    [Fact]
    public void AnEndedHandler_ThatCreatesADirector_DuringClear_DoesNotBreakTheClear()
    {
        var world = new World();
        Probe a = Create(world);
        Probe b = Create(world);
        Probe? created = null;
        a.Director.Ended += (_, _) =>
        {
            created = Create(world);
            created.Director.Play(WaitAsset(5f));
        };
        a.Director.Play(WaitAsset(5f));
        b.Director.Play(WaitAsset(5f));
        Advance(world, 1);

        world.RuntimeSystems.Clear();

        Assert.Equal([CutsceneRuntimeState.Stopped], a.Ended);
        Assert.Equal([CutsceneRuntimeState.Stopped], b.Ended);
        Assert.NotNull(created);

        // The director created during the clear is not stopped by that pass, but the clear stops every coroutine.
        Assert.False(created!.Director.IsPlaying);
        Advance(world, 2);
        Assert.Empty(created.Ended);
        created.Director.Stop();
        Assert.Equal([CutsceneRuntimeState.Stopped], created.Ended);
    }

    [Fact]
    public void AnUpdateWithExtraDirectors_AllocatesNothing()
    {
        var world = new World();
        Create(world);
        Create(world);
        var frameTime = FrameTime.FromElapsedTime(Step, 1);
        for (int index = 0; index < 5; index++)
        {
            world.RuntimeSystems.Update(frameTime);
        }

        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            world.RuntimeSystems.Update(frameTime);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private sealed class Probe
    {
        public Probe(CutsceneDirector director)
        {
            Director = director;
            director.Ended += (_, args) => Ended.Add(args.State);
        }

        public CutsceneDirector Director { get; }

        public List<CutsceneRuntimeState> Ended { get; } = [];
    }

    private static Probe Create(World world) => new(world.RuntimeSystems.CreateCutsceneDirector());

    private static CutsceneAsset WaitAsset(float seconds)
        => new() { Name = "Wait", RootAction = new WaitCutsceneActionData { Seconds = seconds } };

    private static CutsceneAsset ActorAsset(float seconds)
    {
        var asset = new CutsceneAsset
        {
            Name = "Actor",
            RootAction = new SequenceCutsceneActionData
            {
                Actions = { new WaitCutsceneActionData { Seconds = seconds }, new HideSpriteCutsceneActionData { EntityName = "$actor" } },
            },
        };
        asset.Roles.Add("actor");
        return asset;
    }

    private static Dictionary<string, Entity> Bind(params (string Role, Entity Entity)[] bindings)
    {
        var roles = new Dictionary<string, Entity>();
        foreach ((string role, Entity entity) in bindings)
        {
            roles[role] = entity;
        }

        return roles;
    }

    private static Entity AddSprite(World world, string name)
    {
        var entity = new Entity { Name = name, RootComponent = new StaticSpriteComponent() };
        world.Entities.Add(entity);
        return entity;
    }

    private static CutsceneRuntimeState State(CutsceneDirector director) => director.GetDebugSnapshot().State;

    private void Advance(World world, int updates)
    {
        for (int index = 0; index < updates; index++)
        {
            world.Update(FrameTime.FromElapsedTime(Step, ++_frame));
        }
    }
}
