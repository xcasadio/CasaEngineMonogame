using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.PlayMode;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// ADR-0259, task B7, editor side: <see cref="EditorPlaySessionController"/> puts the edit world to sleep when a session
/// starts and wakes it when it stops, and <c>GetWorldsToClose</c> chooses the worlds the editor clears when it closes. The game
/// has no device, and the session no view.
/// </summary>
public class EditorPlaySessionControllerTests
{
    private sealed class Session
    {
        public Session()
        {
            Journal = new ComponentActivityLifecycleTests.Journal();
            EditWorld = new World { Name = "EditedWorld", ExecutionPolicyOverride = GameplayExecutionPolicies.Runtime };
            Root = new ComponentActivityLifecycleTests.ProbeScene(Journal, "Root");
            Entity = new Entity { Name = "Edited", RootComponent = Root };
            EditorWorldEditingService.EnterWorld(EditWorld, Entity, null);

            var rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorPreview);
            Game = rig.Game;
            Manager = rig.Manager;
            Manager.RestoreWorld(EditWorld);

            Controller = new EditorPlaySessionController(() => Game, mode => new EditorGameHost(Game, null, mode, rig.Window, () => true, () => Rectangle.Empty, _ => { }));
        }

        public ComponentActivityLifecycleTests.Journal Journal { get; }
        public World EditWorld { get; }
        public ComponentActivityLifecycleTests.ProbeScene Root { get; }
        public Entity Entity { get; }
        public CasaEngineGame Game { get; }
        public GameManager Manager { get; }
        public EditorPlaySessionController Controller { get; }
    }

    [Fact]
    public void StartingASession_PutsTheEditWorldToSleep_AndStoppingWakesItAndInstallsItAgain()
    {
        var session = new Session();
        session.Journal.Clear();

        Assert.True(session.Controller.StartSession());

        Assert.True(session.EditWorld.IsAsleep);
        Assert.False(session.Entity.IsActiveInWorld);
        Assert.False(session.Root.IsActiveInWorld);
        Assert.Equal(["Root:OnDisable"], session.Journal.Events);
        Assert.Same(session.EditWorld, session.Controller.HeldEditWorld);
        Assert.NotSame(session.EditWorld, session.Manager.CurrentWorld);
        Assert.Same(session.Controller.PlayWorld, session.Manager.CurrentWorld);
        Assert.Same(session.Entity, Assert.Single(session.EditWorld.Entities));
        Assert.Equal(EntityWorldPhase.Entered, session.Entity.WorldPhase);
        Assert.True(session.Entity.IsEnabled);

        session.Journal.Clear();
        session.Controller.StopSession();

        Assert.False(session.EditWorld.IsAsleep);
        Assert.True(session.Entity.IsActiveInWorld);
        Assert.True(session.Root.IsActiveInWorld);
        Assert.Equal(["Root:OnEnable"], session.Journal.Events);
        Assert.Same(session.EditWorld, session.Manager.CurrentWorld);
        Assert.Null(session.Controller.PlayWorld);
        Assert.Null(session.Controller.HeldEditWorld);
    }

    [Fact]
    public void ARefusedSession_DoesNotPutAnythingToSleep()
    {
        var session = new Session();
        var emptyManager = new GameManager(null);
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(session.Game, emptyManager);

        Assert.False(session.Controller.StartSession());

        Assert.False(session.EditWorld.IsAsleep);
        Assert.True(session.Entity.IsActiveInWorld);
    }

    // ---- the worlds to clear when the editor closes ----

    [Fact]
    public void GetWorldsToClose_WithNoController_IsTheCurrentWorldAndNoPlayWorld()
    {
        var session = new Session();

        var (edit, play) = EditorPlaySessionController.GetWorldsToClose(null!, session.Manager);

        Assert.Same(session.EditWorld, edit);
        Assert.Null(play);
    }

    [Fact]
    public void GetWorldsToClose_WithNoControllerAndNoManager_IsNothing_AndClosingThemDoesNotThrow()
    {
        var (edit, play) = EditorPlaySessionController.GetWorldsToClose(null!, null!);

        Assert.Null(edit);
        Assert.Null(play);
        EditorWorldSleepService.CloseWorlds(edit, play);
    }

    [Fact]
    public void GetWorldsToClose_WithAControllerThatNeverStarted_IsTheCurrentWorldAndNoPlayWorld()
    {
        var session = new Session();

        var (edit, play) = session.Controller.GetWorldsToClose(session.Manager);

        Assert.Same(session.EditWorld, edit);
        Assert.Null(play);
    }

    [Fact]
    public void GetWorldsToClose_AfterAStop_IsTheRestoredEditWorldAndNoPlayWorld()
    {
        var session = new Session();
        session.Controller.StartSession();
        session.Controller.StopSession();

        var (edit, play) = session.Controller.GetWorldsToClose(session.Manager);

        Assert.Same(session.EditWorld, edit);
        Assert.Null(play);
    }

    [Fact]
    public void GetWorldsToClose_DuringPlay_IsTheHeldEditWorldAndThePlayWorld_NotTheCurrentWorldTwice()
    {
        var session = new Session();
        session.Controller.StartSession();

        var (edit, play) = session.Controller.GetWorldsToClose(session.Manager);

        // The current world is the play world: the edit world is the one the controller holds.
        Assert.Same(session.EditWorld, edit);
        Assert.Same(session.Controller.PlayWorld, play);
        Assert.Same(play, session.Manager.CurrentWorld);
        Assert.NotSame(edit, play);
    }

    [Fact]
    public void ClosingDuringPlay_ClearsBothWorlds_EditComponentsGetOnDisableAtTheStartThenDetachOnly_AndTheControllerForgetsThem()
    {
        var session = new Session();
        session.Controller.StartSession();
        Assert.Equal(["Root:OnDisable"], session.Journal.Events.Skip(session.Journal.Events.Count - 1));
        session.Journal.Clear();

        var play = session.Controller.PlayWorld;
        EditorPlaySessionController.CloseWorlds(session.Controller, session.Game);

        Assert.Equal(["Root:Detach"], session.Journal.Events);
        Assert.Empty(session.EditWorld.Entities);
        Assert.Empty(play.Entities);
        Assert.Null(session.Controller.HeldEditWorld);
        Assert.Null(session.Controller.PlayWorld);

        // A stop after the close finds nothing to wake or install: the current world stays as it was.
        session.Journal.Clear();
        session.Controller.StopSession();
        Assert.Empty(session.Journal.Events);
        Assert.Null(session.Manager.CurrentWorld);
        Assert.Null(session.Game.Host);
    }

    [Fact]
    public void ClosingOutsidePlay_ClearsTheCurrentWorld_OnDisableThenDetachOnce()
    {
        var session = new Session();
        session.Journal.Clear();

        EditorPlaySessionController.CloseWorlds(null!, session.Game);

        Assert.Equal(["Root:OnDisable", "Root:Detach"], session.Journal.Events);
        Assert.Empty(session.EditWorld.Entities);
    }
}
