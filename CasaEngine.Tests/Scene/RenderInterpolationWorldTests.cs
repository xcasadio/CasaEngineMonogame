using CasaEngine.Core.Math;
using CasaEngine.Core.Time;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// ADR-0318 in a world: the world advances its clocks before anything of its update can commit, opens and closes their
/// render scopes in balance, closes the scope of a clock released while it is drawn, and an entity that leaves the world
/// leaves its clock.
/// </summary>
public sealed class RenderInterpolationWorldTests
{
    private const double Step = 0.25d;

    [Fact]
    public void ADestroyedEntity_LeavesItsClock_AtItsRemoval()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var clock = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        var root = new TransformComponent();
        var entity = new Entity { Name = "Mover", RootComponent = root };
        EditorWorldEditingService.AddEntity(world, entity);
        world.Update(1f / 60f);
        root.AttachRenderInterpolation(clock);
        Assert.Equal(1, clock.AttachedCount);

        entity.Destroy();
        world.Update(1f / 60f);

        Assert.Equal(0, clock.AttachedCount);
        Assert.Null(root.RenderInterpolationClock);
    }

    [Fact]
    public void TheClocks_AdvanceBeforeTheGameplayMode_SoAStepItCommitsIsDatedAtItsTime()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var clock = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        var mode = new CommittingMode(clock);
        world.SetGameplayMode(mode);

        world.Update(0.25f);
        world.Update(0.25f);

        Assert.Equal(new[] { 0.25d, 0.5d }, mode.CommitTimes.ToArray());
        Assert.Equal(0.25d, clock.IntervalSeconds, 6);
        Assert.Equal(0f, clock.Alpha);
    }

    [Fact]
    public void AdvanceRenderInterpolationClocks_UnderATimeScaleOfZero_FreezesAlpha()
    {
        var world = new CasaEngine.Framework.Scene.World.World();
        var clock = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        clock.Commit();
        world.RuntimeSystems.AdvanceRenderInterpolationClocks(FrameTime.FromElapsedTime((float)Step));
        clock.Commit();
        world.RuntimeSystems.AdvanceRenderInterpolationClocks(FrameTime.FromElapsedTime((float)(Step / 2d)));
        float alpha = clock.Alpha;

        world.RuntimeSystems.AdvanceRenderInterpolationClocks(new FrameTime(0f, 1f / 60f, 0.375f, 0.4f, 0f, 3));

        Assert.Equal(0.5f, alpha, 4);
        Assert.Equal(alpha, clock.Alpha);
    }

    [Fact]
    public void OpenAndCloseRenderScopes_OpenEveryClockOfTheWorldAndCloseThemInBalance()
    {
        var world = new CasaEngine.Framework.Scene.World.World();
        var first = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        var second = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        var root = new TransformComponent();
        root.AttachRenderInterpolation(first);

        world.RuntimeSystems.OpenRenderScopes();
        Assert.True(first.IsRenderScopeOpen);
        Assert.True(second.IsRenderScopeOpen);
        Assert.True(TransformWriteGuard.IsScopeOpen);
        world.RuntimeSystems.CloseRenderScopes();

        Assert.False(first.IsRenderScopeOpen);
        Assert.False(second.IsRenderScopeOpen);
        Assert.False(TransformWriteGuard.IsScopeOpen);
        root.LocalPosition = new Vector3(1f, 2f, 3f);
        Assert.Equal(new Vector3(1f, 2f, 3f), root.Position);
    }

    [Fact]
    public void AClockReleasedWhileItIsDrawn_HasItsScopeClosed_AndTheLogicCanWriteAgain()
    {
        var world = new CasaEngine.Framework.Scene.World.World();
        var clock = world.RuntimeSystems.CreateRenderInterpolationClock(Step);
        var root = new TransformComponent();
        root.AttachRenderInterpolation(clock);

        world.RuntimeSystems.OpenRenderScopes();
        world.RuntimeSystems.ReleaseRenderInterpolationClock(clock);
        world.RuntimeSystems.CloseRenderScopes();

        Assert.False(clock.IsRenderScopeOpen);
        Assert.False(TransformWriteGuard.IsScopeOpen);
        root.LocalPosition = new Vector3(4f, 0f, 0f);
        clock.Commit();
        Assert.Equal(new Vector3(4f, 0f, 0f), root.Position);
    }

    [Fact]
    public void ReplacingTheTransformOfAnAttachedComponent_KeepsItAttached()
    {
        var clock = new RenderInterpolationClock(Step);
        var root = new ReplaceableTransformComponent();
        root.AttachRenderInterpolation(clock);
        AssertReplacingKeepsTheAttachment(clock, root);
    }

    /// <summary>Replaces the transform of an attached root and checks that it is still drawn interpolated.</summary>
    internal static void AssertReplacingKeepsTheAttachment(RenderInterpolationClock clock, ReplaceableTransformComponent root)
    {

        root.Replace(new LocalTransform());
        clock.Commit();
        clock.Advance(Step);
        root.LocalPosition = new Vector3(4f, 0f, 0f);
        clock.Commit();
        clock.Advance(Step / 2d);

        Assert.Same(clock, root.RenderInterpolationClock);
        Assert.Equal(1, clock.AttachedCount);
        clock.OpenRenderScope();
        try
        {
            Assert.Equal(2f, root.Position.X, 4);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    internal sealed class ReplaceableTransformComponent : TransformComponent
    {
        public void Replace(LocalTransform transform)
        {
            LocalTransform = transform;
        }
    }

    private sealed class CommittingMode : GameplayMode
    {
        private readonly RenderInterpolationClock _clock;

        public CommittingMode(RenderInterpolationClock clock)
        {
            _clock = clock;
        }

        public List<double> CommitTimes { get; } = [];

        public override void Update(FrameTime frameTime)
        {
            _clock.Commit();
            CommitTimes.Add(_clock.TimeSeconds);
        }
    }
}
