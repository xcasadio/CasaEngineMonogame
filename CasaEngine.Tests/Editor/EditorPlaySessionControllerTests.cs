using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.PlayMode;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Audio;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// ADR-0259, task B7, editor side: <see cref="EditorPlaySessionController"/> puts the edit world to sleep when a session
/// starts and wakes it when it stops, and <c>GetWorldsToClose</c> chooses the worlds the editor clears when it closes. A game
/// that never ran stands for the editor runtime: it holds the manager of the current world and nothing else (no GPU).
/// </summary>
// Some tests set the global project settings: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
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

            Game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            Manager = new GameManager(null);
            Manager.SetWorldToLoad(EditWorld);
            typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(Game, Manager);
            Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;

            Controller = new EditorPlaySessionController(() => Game);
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

    [Fact]
    public void StoppingASession_GivesTheAudioOutputBackInStereo()
    {
        var session = new Session();
        using var service = new AudioService(new FakeAudioBackend());
        var audioSystem = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
        typeof(AudioSystemComponent).GetField("<Service>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(audioSystem, service);
        typeof(CasaEngineGame).GetField("<AudioSystemComponent>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(session.Game, audioSystem);
        session.Controller.StartSession();
        service.OutputMode = AudioOutputMode.Mono;

        session.Controller.StopSession();

        Assert.Equal(AudioOutputMode.Stereo, service.OutputMode);
    }

    /// <summary>ADR-0398: the player input mapping of the project is loaded for the session, before anything changes.</summary>
    [Fact]
    public void ASessionOfAProjectThatNamesAnUnknownPlayerMapping_IsRefused_AndChangesNothing()
    {
        var session = new Session();
        GiveInput(session);
        var settings = session.Game.RuntimeContext.ProjectSettings;
        string previous = settings.PlayerInputMapping;
        try
        {
            settings.PlayerInputMapping = "absent-" + Guid.NewGuid().ToString("N");
            Assert.False(session.Controller.StartSession());
        }
        finally
        {
            settings.PlayerInputMapping = previous;
        }

        Assert.False(session.EditWorld.IsAsleep);
        Assert.Same(session.EditWorld, session.Manager.CurrentWorld);
        Assert.Null(session.Controller.PlayWorld);
    }

    [Fact]
    public void StoppingASession_ForgetsThePlayerMapping()
    {
        var session = new Session();
        var input = GiveInput(session);
        session.Controller.StartSession();
        input.PlayerInputMappings.Load(() => new ButtonsMapping());

        session.Controller.StopSession();

        Assert.True(input.PlayerInputMappings.IsEmpty);
    }

    [Fact]
    public void ASessionThatCannotCopyItsWorld_ForgetsThePlayerMapping()
    {
        var session = new Session();
        var input = GiveInput(session);
        input.PlayerInputMappings.Load(() => new ButtonsMapping());
        var reference = new EntityReference { Entity = new Entity { Name = "Referenced" } };
        EditorWorldEditingService.AddEntityReference(session.EditWorld, reference);

        // The editor refuses to copy a world that references an entity asset it did not see loaded.
        reference.AssetId = Guid.NewGuid();

        Assert.Throws<InvalidOperationException>(() => session.Controller.StartSession());
        Assert.True(input.PlayerInputMappings.IsEmpty);
    }

    private static InputComponent GiveInput(Session session)
    {
        typeof(Microsoft.Xna.Framework.Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(session.Game, new Microsoft.Xna.Framework.GameComponentCollection());
        typeof(CasaEngineGame).GetField("<RuntimeContext>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(session.Game, GameSettings.CreateRuntimeContext());
        var input = new InputComponent(session.Game);
        typeof(CasaEngineGame).GetField("<InputComponent>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(session.Game, input);
        return input;
    }

    [Fact]
    public void StartingASession_ForgetsTheStateOfTheScreensOfTheOneBefore()
    {
        var session = new Session();
        var context = session.Manager.CreateScreenActionContext(new CasaEngine.Tests.UI.FirstScreenTests.StubUIViewRuntime(), new ScreenGameServices(null!, null!, null!, false, null!));
        var id = Guid.NewGuid();
        context.Memory.Keep(id, new ScreenMemory.Entry("row", new Dictionary<string, string>()));

        session.Controller.StartSession();

        Assert.Null(context.Memory.Find(id));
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

        var (edit, play) = session.Controller.GetWorldsToClose(session.Manager);
        EditorWorldSleepService.CloseWorlds(edit, play);
        session.Controller.ReleaseWorlds();

        Assert.Equal(["Root:Detach"], session.Journal.Events);
        Assert.Empty(session.EditWorld.Entities);
        Assert.Empty(play.Entities);
        Assert.Null(session.Controller.HeldEditWorld);
        Assert.Null(session.Controller.PlayWorld);

        // A stop after the close finds nothing to wake or install: the current world stays as it was.
        session.Journal.Clear();
        session.Controller.StopSession();
        Assert.Empty(session.Journal.Events);
        Assert.Same(play, session.Manager.CurrentWorld);
    }

    [Fact]
    public void ClosingOutsidePlay_ClearsTheCurrentWorld_OnDisableThenDetachOnce()
    {
        var session = new Session();
        session.Journal.Clear();

        var (edit, play) = EditorPlaySessionController.GetWorldsToClose(null!, session.Manager);
        EditorWorldSleepService.CloseWorlds(edit, play);

        Assert.Equal(["Root:OnDisable", "Root:Detach"], session.Journal.Events);
        Assert.Empty(session.EditWorld.Entities);
    }
}
