using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The state of the chosen entity written above it.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityOverlayTests
{
    [Fact]
    public void TheState_FollowsAJumpAndTheGroundAgain()
    {
        var controller = new Controller();
        var entity = new Entity { Name = "Hero" };
        entity.AddComponent(controller);

        controller.Move(CharacterMovementState.Jumping);
        Assert.Contains("Jumping, in the air", EntityOverlay.Describe(entity));

        controller.Move(CharacterMovementState.Grounded);
        Assert.Contains("Grounded", EntityOverlay.Describe(entity));
    }

    [Fact]
    public void AnEntityWithoutAControllerOrAnimation_IsOnlyNamed()
        => Assert.Equal("Crate", EntityOverlay.Describe(new Entity { Name = "Crate" }));

    [Fact]
    public void AChosenEntity_ThatLeftTheWorld_IsNotWritten()
    {
        var rig = NewRig(out var overlay);
        var view = rig.Manager.GameViews[0];
        var entity = new Entity { Name = "Gone", RootComponent = new StaticModelComponent() };
        view.World!.AddEntity(entity);
        view.World.EnterPendingEntities();
        rig.Game.DebugTools.Selection.SetTarget(entity);
        overlay.IsOn = true;

        Assert.True(overlay.TryGetTarget(view, out _));
        entity.Destroy();
        Assert.False(overlay.TryGetTarget(view, out _));
        rig.Game.DebugTools.IsEnabled = false;
    }

    [Fact]
    public void WhileOff_NothingIsAllocated()
    {
        var rig = NewRig(out var overlay);
        var view = rig.Manager.GameViews[0];
        rig.Game.DebugTools.Selection.SetTarget(new Entity { Name = "Any" });

        long before = AllocationWindow.Start();
        bool has = overlay.HasSomething;
        overlay.Draw(view, default, null);
        long after = GC.GetAllocatedBytesForCurrentThread();

        Assert.False(has);
        Assert.Equal(before, after);
        rig.Game.DebugTools.IsEnabled = false;
    }

    private static HeadlessGameRig NewRig(out EntityOverlay overlay)
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
        rig.Game.DebugTools.IsEnabled = true;
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.UpdateWorld();
        overlay = rig.Game.EntityOverlay;
        return rig;
    }

    private sealed class Controller : CharacterControllerComponent
    {
        public void Move(CharacterMovementState state) => SetMovementState(state);
    }
}
