using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Assets;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0260, task B5 (third group): a view whose camera stops being active while its world is the current world, awake and
/// not being cleared moves to the first active camera of that world (roots in list order, each one's own cameras and then its
/// child entities, depth first); with none it keeps its camera and a warning is written once. The clearing of the world, a
/// change of world by name, the close of the game and an editor that manages the views change nothing and create no camera.
/// The views are given their cameras by hand, as a game does.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class ViewCameraRebindingTests
{
    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();
        public List<string> Infos { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) => Infos.Add(msg);
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private sealed class Rig : IDisposable
    {
        private readonly CapturingLogger _logger = new();
        private readonly GameplayExecutionPolicy _policy;

        public Rig(bool editorManagesTheViews = false, int viewWidth = 640, int viewHeight = 360, bool managerHasTheGame = false)
        {
            World = EntityLeavesWorldDetachTests.CreateWorld();
            // A game that never ran has no window: under the runtime policy its screen size reads the window, under the
            // editor policy it reads the size the host gave, which the cameras need when they enter the world.
            typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(World.Game, 800);
            typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(World.Game, 600);
            _policy = editorManagesTheViews ? GameplayExecutionPolicies.EditorPreview : GameplayExecutionPolicies.Runtime;
            World.Game.ExecutionPolicy = _policy;
            // A manager without a game reads the defaults (the editor does not manage the views, no virtual resolution): the
            // game of this rig has no window nor project settings. The editor policy is the case that needs the game.
            Manager = editorManagesTheViews || managerHasTheGame ? new GameManager(World.Game) : new GameManager(null);
            ViewRectangle = new Rectangle(0, 0, viewWidth, viewHeight);
            Logs.AddLogger(_logger);
        }

        public World World { get; }

        public GameManager Manager { get; }

        public Rectangle ViewRectangle { get; }

        public RenderView? View { get; private set; }

        public IReadOnlyList<string> Warnings => _logger.Warnings;

        public IReadOnlyList<string> Infos => _logger.Infos;

        public int DefaultCameraWarnings => _logger.Warnings.Count(w => w.Contains("Create default one"));

        /// <summary>A root entity with a camera as root component, entered in the world.</summary>
        public (Entity Entity, PerspectiveCameraComponent Camera) AddCamera(string name, Entity? parent = null)
        {
            var camera = new PerspectiveCameraComponent { Name = name };
            var entity = new Entity { Name = name, RootComponent = camera };
            if (parent != null)
            {
                WithEntryPolicy(() => parent.AddChild(entity));
            }
            else
            {
                Enter(entity);
            }

            return (entity, camera);
        }

        /// <summary>A root entity with no camera, entered in the world (a child can be added to it before).</summary>
        public Entity AddEntity(string name, Action<Entity>? build = null)
        {
            var entity = new Entity { Name = name };
            build?.Invoke(entity);
            Enter(entity);
            return entity;
        }

        public void Enter(Entity entity)
            => WithEntryPolicy(() => EditorWorldEditingService.AddEntityReference(World, new EntityReference { AssetId = Guid.Empty, Entity = entity }));

        private void WithEntryPolicy(Action entry)
        {
            World.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            try
            {
                entry();
            }
            finally
            {
                World.Game.ExecutionPolicy = _policy;
            }
        }

        /// <summary>Creates the view over the camera, then installs the world as the current world, in that order: the manager
        /// reads the input of a game when a view is added to a current world, and this game has none.</summary>
        public RenderView Install(CameraComponent camera)
        {
            var id = Manager.ViewManager.CreateView(new ViewDefinition
            {
                World = World,
                Camera = camera,
                Surface = new BackBufferSurface(ViewRectangle),
                Name = "View",
            });
            Assert.True(Manager.ViewManager.TryGetView(id, out var view));
            View = view;
            Manager.RestoreWorld(World);
            return view;
        }

        /// <summary>
        /// The cameras need the game to enter the world; clearing a world that has a game reads services this game does not
        /// have (physics), as the tests of the close of the game avoid by building a world without one.
        /// </summary>
        public void DetachTheGameFromTheWorld()
            => typeof(World).GetProperty(nameof(World.Game), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                .SetValue(World, null);

        public void Dispose() => Logs.RemoveLogger(_logger);
    }

    // ---- the rebinding ----

    [Fact]
    public void DisablingTheEntityOfTheCameraOfAView_MovesTheViewOnceToTheNextActiveCamera()
    {
        using var rig = new Rig();
        var (first, firstCamera) = rig.AddCamera("First");
        var (_, secondCamera) = rig.AddCamera("Second");
        var view = rig.Install(firstCamera);

        first.IsEnabled = false;
        // Nothing before the end of the update: the cascade of a disable may not be over.
        Assert.Same(firstCamera, view.Camera);
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(secondCamera, view.Camera);
        Assert.Single(rig.Infos, i => i.Contains("Second"));
        Assert.Empty(rig.Warnings);

        // The camera is sized like the view it now serves.
        Assert.Equal(640, secondCamera.Viewport.Width);
        Assert.Equal(360, secondCamera.Viewport.Height);

        // Once: a second pass changes nothing.
        rig.Manager.RebindViewsOfInactiveCameras();
        Assert.Same(secondCamera, view.Camera);
        Assert.Single(rig.Infos, i => i.Contains("Second"));
    }

    [Fact]
    public void TheEndOfTheUpdateOfTheGameManager_DoesTheRebinding_BeforeTheDraw()
    {
        using var rig = new Rig();
        var (first, firstCamera) = rig.AddCamera("First");
        var (_, secondCamera) = rig.AddCamera("Second");
        var view = rig.Install(firstCamera);

        first.IsEnabled = false;
        rig.Manager.UpdateWorld(new GameTime());

        Assert.Same(secondCamera, view.Camera);
    }

    [Fact]
    public void ADestroyedCameraEntity_MovesTheViewToo()
    {
        using var rig = new Rig();
        var (first, firstCamera) = rig.AddCamera("First");
        var (_, secondCamera) = rig.AddCamera("Second");
        var view = rig.Install(firstCamera);

        first.Destroy();
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(secondCamera, view.Camera);
    }

    [Fact]
    public void ADisabledParent_MovesTheViewToACameraOutsideItsSubtree()
    {
        using var rig = new Rig();
        var parent = rig.AddEntity("Parent");
        var (_, nestedCamera) = rig.AddCamera("Nested", parent);
        var (_, otherCamera) = rig.AddCamera("Other");
        var view = rig.Install(nestedCamera);

        parent.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(otherCamera, view.Camera);
    }

    [Fact]
    public void TheWalkIsDepthFirst_TheOwnCamerasOfAnEntityBeforeItsChildren_ThenTheNextRoot()
    {
        using var rig = new Rig();
        var (first, firstCamera) = rig.AddCamera("First");

        // Second root: no camera of its own, a child with a camera, which comes before the third root.
        var second = new Entity { Name = "SecondRoot" };
        var (_, secondChildCamera) = rig.AddCamera("SecondChild", second);
        rig.Enter(second);
        rig.AddCamera("Third");
        var view = rig.Install(firstCamera);

        first.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(secondChildCamera, view.Camera);
    }

    [Fact]
    public void AnEntityOwnCamera_ComesBeforeTheCamerasOfItsChildEntities()
    {
        using var rig = new Rig();
        var (first, firstCamera) = rig.AddCamera("First");
        var second = new Entity { Name = "SecondRoot", RootComponent = new PerspectiveCameraComponent { Name = "SecondOwn" } };
        rig.AddCamera("SecondChild", second);
        rig.Enter(second);
        var view = rig.Install(firstCamera);

        first.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Equal("SecondOwn", view.Camera.Name);
    }

    [Fact]
    public void TheWalkSkipsInactiveCameras_AndTheSubtreeOfADisabledEntity()
    {
        using var rig = new Rig();
        var (first, firstCamera) = rig.AddCamera("First");
        var (disabled, _) = rig.AddCamera("Disabled");
        var parent = rig.AddEntity("DisabledParent");
        rig.AddCamera("UnderDisabledParent", parent);
        var (_, lastCamera) = rig.AddCamera("Last");
        var view = rig.Install(firstCamera);
        disabled.IsEnabled = false;
        parent.IsEnabled = false;

        first.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(lastCamera, view.Camera);
    }

    [Fact]
    public void ACameraThatIsNotTheOneOfTheView_ChangesNothingWhenItIsDisabled()
    {
        using var rig = new Rig();
        var (_, firstCamera) = rig.AddCamera("First");
        var (second, _) = rig.AddCamera("Second");
        var view = rig.Install(firstCamera);

        second.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(firstCamera, view.Camera);
        Assert.Empty(rig.Warnings);
        Assert.Empty(rig.Infos);
    }

    [Fact]
    public void ACameraDisabledAndEnabledAgainWithinTheSameUpdate_KeepsItsView()
    {
        using var rig = new Rig();
        rig.AddCamera("First");
        var (second, secondCamera) = rig.AddCamera("Second");
        var view = rig.Install(secondCamera);

        second.IsEnabled = false;
        second.IsEnabled = true;
        rig.Manager.RebindViewsOfInactiveCameras();

        // Another camera comes first in the world, and the view stays on its own, which is active again.
        Assert.Same(secondCamera, view.Camera);
        Assert.Empty(rig.Warnings);
        Assert.Empty(rig.Infos);
    }

    [Fact]
    public void DisablingEveryCameraAtOnce_LeavesTheViewOnItsCamera_AndWarnsOnce()
    {
        using var rig = new Rig();
        var parent = rig.AddEntity("Parent");
        var (_, firstCamera) = rig.AddCamera("First", parent);
        rig.AddCamera("Second", parent);
        var view = rig.Install(firstCamera);

        // The cascade is over when the views look: neither camera is a candidate.
        parent.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(firstCamera, view.Camera);
        Assert.Single(rig.Warnings);
    }

    // ---- no active camera ----

    [Fact]
    public void WithNoActiveCamera_TheViewKeepsItsCamera_AndTheWarningIsWrittenOnceUntilTheCameraIsActiveAgain()
    {
        using var rig = new Rig();
        var (only, camera) = rig.AddCamera("Only");
        var view = rig.Install(camera);

        only.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(camera, view.Camera);
        var warning = Assert.Single(rig.Warnings);
        Assert.Contains("View", warning);
        Assert.Contains("Only", warning);

        // Another camera that comes and goes does not warn again for this view.
        var (other, _) = rig.AddCamera("Other");
        other.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();
        Assert.Single(rig.Warnings);

        // Its camera is active again: the next loss warns again.
        only.IsEnabled = true;
        only.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Equal(2, rig.Warnings.Count);
        Assert.Same(camera, view.Camera);
    }

    [Fact]
    public void WithNoActiveCamera_NoDefaultCameraIsCreated()
    {
        using var rig = new Rig();
        var (only, camera) = rig.AddCamera("Only");
        rig.Install(camera);
        var entityCount = rig.World.Entities.Count;

        only.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Equal(entityCount, rig.World.Entities.Count);
        Assert.Equal(0, rig.DefaultCameraWarnings);
    }

    // ---- what is not a loss of camera ----

    [Fact]
    public void ClearingTheCurrentWorld_MovesNoViewAndWritesNoWarning()
    {
        using var rig = new Rig();
        var (_, firstCamera) = rig.AddCamera("First");
        rig.AddCamera("Second");
        var view = rig.Install(firstCamera);
        var entityCount = rig.World.Entities.Count;

        rig.DetachTheGameFromTheWorld();
        rig.World.Clear();
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(firstCamera, view.Camera);
        Assert.Empty(rig.Warnings);
        Assert.Empty(rig.Infos);
        Assert.Equal(0, rig.DefaultCameraWarnings);
        Assert.True(rig.World.Entities.Count <= entityCount);
        Assert.Empty(rig.World.Entities);
    }

    [Fact]
    public void ClearingTheEntitiesOfTheCurrentWorld_MovesNoViewAndWritesNoWarning()
    {
        using var rig = new Rig();
        var (_, firstCamera) = rig.AddCamera("First");
        rig.AddCamera("Second");
        var view = rig.Install(firstCamera);

        rig.DetachTheGameFromTheWorld();
        rig.World.ClearEntities();
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(firstCamera, view.Camera);
        Assert.Empty(rig.Warnings);
        Assert.Empty(rig.Infos);
    }

    [Fact]
    public void AChangeOfWorldByName_ClearsTheCurrentWorldWithoutMovingViewsNorWarning()
    {
        using var rig = new Rig();
        var (_, firstCamera) = rig.AddCamera("First");
        rig.AddCamera("Second");
        var view = rig.Install(firstCamera);
        const string unloadableWorld = @"Maps\No Such World\Unloadable.world";
        var unloadableId = Guid.NewGuid();
        AssetCatalog.AddInternal(unloadableId, "unloadable", unloadableWorld);
        rig.Manager.WorldSourceOverride = _ => throw new InvalidOperationException("no world");
        rig.Manager.SetWorldToLoad(unloadableWorld);
        rig.DetachTheGameFromTheWorld();

        // The manager clears the current world, then fails to load the other one: the clearing is what is under test.
        try
        {
            Assert.Throws<InvalidOperationException>(() => rig.Manager.UpdateWorld(new GameTime()));
        }
        finally
        {
            AssetCatalog.RemoveInternal(unloadableId, out _);
        }
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Empty(rig.World.Entities);
        Assert.Same(firstCamera, view.Camera);
        Assert.Empty(rig.Warnings);
        Assert.Empty(rig.Infos.Where(i => i.Contains("moved to the active camera")));
        Assert.Equal(0, rig.DefaultCameraWarnings);
    }

    [Fact]
    public void TheCloseOfTheGame_ClearsTheCurrentWorldWithoutMovingViewsNorWarning()
    {
        using var rig = new Rig();
        var (_, firstCamera) = rig.AddCamera("First");
        rig.AddCamera("Second");
        var view = rig.Install(firstCamera);
        rig.DetachTheGameFromTheWorld();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, rig.Manager);

        typeof(CasaEngineGame).GetMethod("UnloadContent", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)!
            .Invoke(game, null);
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Empty(rig.World.Entities);
        Assert.Same(firstCamera, view.Camera);
        Assert.Empty(rig.Warnings);
        Assert.Empty(rig.Infos.Where(i => i.Contains("moved to the active camera")));
        Assert.Equal(0, rig.DefaultCameraWarnings);
    }

    [Fact]
    public void AWorldThatIsNotTheCurrentWorldAnyMore_IsNotWatched()
    {
        using var rig = new Rig();
        var (first, firstCamera) = rig.AddCamera("First");
        rig.AddCamera("Second");
        var view = rig.Install(firstCamera);
        // The caller keeps ownership of the world it replaces (ADR-0253).
        rig.Manager.SetWorldToLoad(new World { Name = "Next" });

        first.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(firstCamera, view.Camera);
        Assert.Empty(rig.Warnings);
    }

    [Fact]
    public void AViewOfAnotherWorld_IsNotMoved()
    {
        using var rig = new Rig();
        var (first, firstCamera) = rig.AddCamera("First");
        rig.AddCamera("Second");
        var id = rig.Manager.ViewManager.CreateView(new ViewDefinition
        {
            World = new World { Name = "Other" },
            Camera = firstCamera,
            Surface = new BackBufferSurface(new Rectangle(0, 0, 100, 100)),
            Name = "Minimap",
        });
        rig.Manager.RestoreWorld(rig.World);
        Assert.True(rig.Manager.ViewManager.TryGetView(id, out var view));

        first.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(firstCamera, view.Camera);
    }

    [Fact]
    public void WhenTheEditorManagesTheViews_NothingIsMovedNorLogged()
    {
        using var rig = new Rig(editorManagesTheViews: true);
        var (first, firstCamera) = rig.AddCamera("First");
        rig.AddCamera("Second");
        var view = rig.Install(firstCamera);

        first.IsEnabled = false;
        rig.Manager.RebindViewsOfInactiveCameras();

        Assert.Same(firstCamera, view.Camera);
        Assert.Empty(rig.Warnings);
        Assert.Empty(rig.Infos);
    }

    [Fact]
    public void ThePolicyIsReadWhenTheCameraGoesInactive_AndAgainWhenTheViewsAreRebound()
    {
        // The manager has the game here, to read its policy; a runtime policy would make it read a window the test has not.
        using var rig = new Rig(managerHasTheGame: true);
        var (first, firstCamera) = rig.AddCamera("First");
        rig.AddCamera("Second");
        var view = rig.Install(firstCamera);

        // The camera goes inactive while the editor manages the views: nothing is marked, even if the policy changes back.
        rig.World.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        first.IsEnabled = false;
        rig.World.Game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
        rig.Manager.RebindViewsOfInactiveCameras();
        Assert.Same(firstCamera, view.Camera);

        // The camera goes inactive in play, then the editor takes the views before the end of the update: nothing moves.
        first.IsEnabled = true;
        first.IsEnabled = false;
        rig.World.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        rig.Manager.RebindViewsOfInactiveCameras();
        Assert.Same(firstCamera, view.Camera);
        Assert.Empty(rig.Warnings);
        Assert.Empty(rig.Infos);
    }

    [Fact]
    public void TheWorldOfTheViewIsReadWhenTheCameraGoesInactive_AndAgainWhenTheViewsAreRebound()
    {
        using var rig = new Rig();
        var (first, firstCamera) = rig.AddCamera("First");
        rig.AddCamera("Second");
        var view = rig.Install(firstCamera);
        var other = new World { Name = "Other" };

        // The view looks at another world when the camera goes inactive, and is back by the end of the update.
        view.World = other;
        first.IsEnabled = false;
        view.World = rig.World;
        rig.Manager.RebindViewsOfInactiveCameras();
        Assert.Same(firstCamera, view.Camera);

        // The reverse: marked in play, then given to another world before the end of the update.
        first.IsEnabled = true;
        first.IsEnabled = false;
        view.World = other;
        rig.Manager.RebindViewsOfInactiveCameras();
        Assert.Same(firstCamera, view.Camera);
    }

    [Fact]
    public void AnAwakeWorld_SuspendsTheRebindingOnlyWhileItClears()
    {
        var world = new World();

        Assert.False(world.SuspendsViewRebinding);
        Assert.False(world.IsBeingCleared);
        Assert.False(world.IsAsleep);
    }

    [Fact]
    public void ASleepingWorld_DoesNotMoveTheViewsWhoseCameraIsDisabledByTheSleep_AndTheViewKeepsItsCameraAtTheWake()
    {
        using var rig = new Rig();
        var (_, firstCamera) = rig.AddCamera("First");
        rig.AddCamera("Second");
        var view = rig.Install(firstCamera);

        // Every camera of the world is disabled by the sleep (ADR-0259): no view is marked, whatever the end of the update does.
        rig.World.Sleep();
        Assert.True(rig.World.SuspendsViewRebinding);
        Assert.False(firstCamera.IsActiveInWorld);
        rig.Manager.RebindViewsOfInactiveCameras();
        rig.Manager.UpdateWorld(new GameTime());

        Assert.Same(firstCamera, view.Camera);
        Assert.Empty(rig.Infos);
        Assert.Empty(rig.Warnings);

        rig.World.Wake();

        Assert.False(rig.World.SuspendsViewRebinding);
        Assert.True(firstCamera.IsActiveInWorld);
        rig.Manager.RebindViewsOfInactiveCameras();
        Assert.Same(firstCamera, view.Camera);
        Assert.Empty(rig.Infos);
    }
}
