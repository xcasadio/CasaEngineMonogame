using System.Collections;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>The rows of the table of one update of the game while it is paused or stepped (design D3).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class SimulationPauseLoopTests
{
    private sealed class CountingComponent : EntityComponent
    {
        public int Updates { get; private set; }
        public override void Update(float elapsedTime) => Updates++;
        public override EntityComponent Clone() => new CountingComponent();
    }

    private sealed class TimeRecorder(Game game) : GameComponent(game)
    {
        public List<TimeSpan> Elapsed { get; } = [];
        public override void Update(GameTime gameTime) => Elapsed.Add(gameTime.ElapsedGameTime);
    }

    private sealed class CountingInstance : GameInstance
    {
        public int Updates { get; private set; }
        protected internal override void OnUpdate(CasaEngine.Core.Time.FrameTime frameTime) => Updates++;
    }

    /// <summary>A game in the loop the editor runs: it updates its components itself.</summary>
    private sealed class Scene
    {
        private TimeSpan _total;

        public Scene()
        {
            Rig = new HeadlessGameRig(GameplayExecutionPolicies.EditorFullGame);
            View = HeadlessGameRig.NewView("Main");
            UI = new FirstScreenTests.StubUIViewRuntime();
            View.UIView = UI;
            Rig.Manager.ViewManager.Add(View);

            World = HeadlessGameRig.NewWorld("First", "Camera");
            var entity = new Entity { Name = "Scripted" };
            Counter = new CountingComponent();
            entity.AddComponent(Counter);
            World.AddEntity(entity);
            View.World = World;

            Recorder = new TimeRecorder(Rig.Game);
            Rig.Game.Components.Add(Recorder);
            Instance = new CountingInstance();
            Rig.Manager.GameInstance = Instance;
            Rig.Manager.SetWorldToLoad(World);
            Frame();
        }

        public HeadlessGameRig Rig { get; }
        public RenderView View { get; }
        public FirstScreenTests.StubUIViewRuntime UI { get; }
        public World World { get; }
        public CountingComponent Counter { get; }
        public TimeRecorder Recorder { get; }
        public CountingInstance Instance { get; }
        public SimulationClock Clock => Rig.Game.SimulationClock;

        public void Frame(double milliseconds = 20)
        {
            var elapsed = TimeSpan.FromMilliseconds(milliseconds);
            _total += elapsed;
            Rig.Update(new GameTime(_total, elapsed));
        }
    }

    [Fact]
    public void Paused_TheWorldTheGameInterfaceAndTheGameInstanceStay()
    {
        var scene = new Scene();
        scene.Frame();
        int scripts = scene.Counter.Updates;
        int ui = scene.UI.Updates;
        int instance = scene.Instance.Updates;
        long frame = scene.Rig.Manager.LastFrameTime.FrameIndex;
        int computed = 0;
        scene.Rig.Game.FrameComputed += (_, _) => computed++;
        Assert.True(scripts > 0 && ui > 0 && instance > 0);

        scene.Clock.Pause();
        for (int i = 0; i < 10; i++)
        {
            scene.Frame();
        }

        Assert.Equal(scripts, scene.Counter.Updates);
        Assert.Equal(ui, scene.UI.Updates);
        Assert.Equal(instance, scene.Instance.Updates);
        Assert.Equal(frame, scene.Rig.Manager.LastFrameTime.FrameIndex);
        Assert.Equal(10, computed);
        // The components of a game are not skipped: they receive no time.
        Assert.Equal(Enumerable.Repeat(TimeSpan.Zero, 10), scene.Recorder.Elapsed.TakeLast(10));
    }

    [Fact]
    public void AStep_RunsOneUpdateOfTheGame()
    {
        var scene = new Scene();
        scene.Clock.Pause();
        scene.Frame();
        int scripts = scene.Counter.Updates;
        int ui = scene.UI.Updates;
        int instance = scene.Instance.Updates;
        long frame = scene.Rig.Manager.LastFrameTime.FrameIndex;

        scene.Clock.RequestSteps(1);
        scene.Frame();
        scene.Frame();

        Assert.Equal(scripts + 1, scene.Counter.Updates);
        Assert.Equal(ui + 1, scene.UI.Updates);
        Assert.Equal(instance + 1, scene.Instance.Updates);
        Assert.Equal(frame + 1, scene.Rig.Manager.LastFrameTime.FrameIndex);
        Assert.Equal([TimeSpan.FromSeconds(1f / 60f), TimeSpan.Zero], scene.Recorder.Elapsed.TakeLast(2));
    }

    [Fact]
    public void ACoroutineThatWaitsAFrame_StillWaitsWhilePaused()
    {
        var scene = new Scene();
        int resumed = 0;
        scene.World.CoroutineManager.StartCoroutine(Wait());
        scene.Frame();
        Assert.Equal(0, resumed);

        scene.Clock.Pause();
        scene.Frame();
        scene.Frame();
        Assert.Equal(0, resumed);

        scene.Clock.RequestSteps(1);
        scene.Frame();
        Assert.Equal(1, resumed);

        IEnumerator Wait()
        {
            yield return null;
            resumed++;
        }
    }

    [Fact]
    public void AWorldAskedForWhilePaused_IsLoadedAndDoesNotMove()
    {
        var scene = new Scene();
        scene.Clock.Pause();
        var next = HeadlessGameRig.NewWorld("Second", "Camera");
        var entity = new Entity { Name = "Scripted" };
        var counter = new CountingComponent();
        entity.AddComponent(counter);
        next.AddEntity(entity);

        scene.Rig.Manager.SetWorldToLoad(next);
        scene.Frame();
        scene.Frame();

        Assert.Same(next, scene.Rig.Manager.CurrentWorld);
        Assert.Equal(0, counter.Updates);
    }

    [Fact]
    public void TheTimeScaleOfTheGame_IsNeverWritten()
    {
        var scene = new Scene();
        scene.Rig.Manager.TimeScale = 0.3f;

        scene.Clock.Pause();
        scene.Frame();
        scene.Clock.Speed = 0.5f;
        scene.Clock.RequestSteps(1);
        scene.Frame();
        scene.Clock.Resume();
        scene.Frame();

        Assert.Equal(0.3f, scene.Rig.Manager.TimeScale);
        // Half speed of 20 ms, then the scale of the game.
        Assert.Equal(0.01f * 0.3f, scene.Rig.Manager.LastFrameTime.DeltaTime, 5);
    }

    [Fact]
    public void AViewWhoseCameraStopsWhilePaused_WaitsForAStep()
    {
        var rig = new HeadlessGameRig();
        var world = HeadlessGameRig.NewWorld("First", "A", "B");
        rig.Manager.SetWorldToLoad(world);
        rig.UpdateWorld();
        var view = rig.Manager.ViewManager.Views[0];
        var camera = view.Camera;
        void Frame() => rig.Manager.UpdateWorld(rig.Game.SimulationClock.BeginFrame(HeadlessGameRig.Time(), 1f / 60f));

        rig.Game.SimulationClock.Pause();
        Frame();
        camera.Owner.IsEnabled = false;
        Frame();
        Assert.Same(camera, view.Camera);

        rig.Game.SimulationClock.RequestSteps(1);
        Frame();
        Assert.NotSame(camera, view.Camera);
    }

    [Fact]
    public void SixHundredSteps_MakeExactlySixHundredStepsOfPhysics()
    {
        var scene = new Scene();
        // A fresh context: what a frame at full speed left in the accumulator would hide a step that falls short.
        scene.Rig.Game.PhysicsSystemComponent.ReleaseContext(scene.World);
        var stepped = AddFallingBody(scene.Rig.Game.PhysicsSystemComponent.GetOrCreateContext(scene.World));
        using var reference = new PhysicsWorld(true);
        var expected = AddFallingBody(reference);
        scene.Clock.RequestSteps(600);

        for (int i = 0; i < 600; i++)
        {
            scene.Frame();
            reference.Update(GameSettings.PhysicsEngineSettings.FixedTimeStep);
        }

        Assert.NotEqual(0f, expected.LinearVelocity.Y);
        Assert.Equal(expected.LinearVelocity, stepped.LinearVelocity);
        Assert.Equal(expected.WorldTransform.Translation, stepped.WorldTransform.Translation);
    }

    private static PhysicsBody AddFallingBody(PhysicsWorld world)
    {
        var definition = new PhysicsDefinition { PhysicsType = PhysicsType.Dynamic, Mass = 1f };
        var matrix = Matrix.CreateTranslation(100f, 100f, 100f);
        return world.AddRigidBody(new Sphere(), Vector3.One, ref matrix, new object(), definition, CollisionProfileIds.WorldDynamic);
    }
}
