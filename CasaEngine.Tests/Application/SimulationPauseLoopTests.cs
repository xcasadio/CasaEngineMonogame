using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scripting.Coroutines;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.CameraOcclusion;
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
        public Action<World>? Loaded { get; set; }
        protected internal override void OnWorldLoaded(World world) => Loaded?.Invoke(world);
        protected internal override void OnUpdate(CasaEngine.Core.Time.FrameTime frameTime) => Updates++;
    }

    /// <summary>A game in the loop the editor runs: it updates its components itself.</summary>
    private sealed class Scene
    {
        private TimeSpan _total;

        public Scene(Action<World>? configure = null)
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
            configure?.Invoke(World);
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
        Assert.Equal([TimeSpan.FromTicks(166667), TimeSpan.Zero], scene.Recorder.Elapsed.TakeLast(2));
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
    public void AnEntityAddedAsAWorldIsLoadedWhilePaused_IsInItAtOnceAndDoesNotMove()
    {
        var scene = new Scene();
        scene.Clock.Pause();
        var counter = new CountingComponent();
        var spawned = new Entity { Name = "Spawned" };
        spawned.AddComponent(counter);
        scene.Instance.Loaded = world => world.AddEntity(spawned);

        scene.Rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("Second", "Camera"));
        scene.Frame();

        Assert.Contains(spawned, scene.Rig.Manager.CurrentWorld!.Entities);
        Assert.Equal(0, counter.Updates);
    }

    private sealed class NoInput : IWindowInputSource
    {
        public WindowInputSnapshot GetSnapshot() => default;
    }

    [Fact]
    public void Paused_AViewOfTheEditorKeepsTheRealTime()
    {
        var scene = new Scene();
        scene.Rig.Manager.Host = new HeadlessGameRig.StandInHost(scene.View);
        var preview = HeadlessGameRig.NewView("Preview");
        preview.World = HeadlessGameRig.NewWorld("Previewed");
        var previewUi = new FirstScreenTests.StubUIViewRuntime();
        preview.UIView = previewUi;
        scene.Rig.Manager.ViewManager.Add(preview);
        using var renderHost = new ViewRenderHost(scene.Rig.Game, preview.Surface, new NoInput());
        var hostTime = TimeSpan.Zero;
        renderHost.PreviewUpdate += (_, total) => hostTime = total;
        scene.Frame();
        var uiStart = previewUi.LastTotalTime;
        var hostStart = hostTime;
        var gameStart = scene.UI.LastTotalTime;

        scene.Clock.Pause();
        for (int i = 0; i < 5; i++)
        {
            scene.Frame();
        }

        Assert.Equal(TimeSpan.FromMilliseconds(100), previewUi.LastTotalTime - uiStart);
        Assert.Equal(TimeSpan.FromMilliseconds(100), hostTime - hostStart);
        Assert.Equal(gameStart, scene.UI.LastTotalTime);
    }

    [Fact]
    public void Paused_TheWindowInterfaceOfTheGameGetsNoUpdate()
    {
        var scene = new Scene();
        var window = new FirstScreenTests.StubUIViewRuntime();
        scene.Rig.Game.SetWindowUI(window, new BackBufferSurface(new Rectangle(0, 0, 640, 360)));
        scene.Frame();
        Assert.Equal(1, window.Updates);

        scene.Clock.Pause();
        scene.Frame();
        scene.Frame();

        Assert.Equal(1, window.Updates);
    }

    [Fact]
    public void Paused_TheInterfaceAWorldHoldsGetsNoUpdate()
    {
        var scene = new Scene();
        // A world interface owns a render target; its update only needs the runtime it hosts.
        var worldUi = (WorldUIComponent)RuntimeHelpers.GetUninitializedObject(typeof(WorldUIComponent));
        var runtime = new FirstScreenTests.StubUIViewRuntime();
        worldUi.UIView = runtime;
        scene.World.RegisterWorldUI(worldUi);
        scene.Frame();
        Assert.Equal(1, runtime.Updates);

        scene.Clock.Pause();
        scene.Frame();
        scene.Frame();

        Assert.Equal(1, runtime.Updates);
        scene.World.UnregisterWorldUI(worldUi);
    }

    [Fact]
    public void Paused_TheCameraOccludersAdvanceByNoTime()
    {
        var scene = new Scene();
        scene.Rig.Set(typeof(CasaEngineGame), "_renderScopeWorlds", new List<World>());
        var occluders = scene.World.RuntimeSystems.CameraOccluders;
        var frameSeconds = typeof(CameraOccluderSystem).GetField("_frameSeconds", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var draw = typeof(CasaEngineGame).GetMethod("Draw", BindingFlags.Instance | BindingFlags.NonPublic)!;
        void DrawOneFrame() => draw.Invoke(scene.Rig.Game, [new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(20))]);
        // What the frames before the pause simulated.
        DrawOneFrame();

        scene.Clock.Pause();
        scene.Frame();
        DrawOneFrame();
        Assert.Equal(0f, (float)frameSeconds.GetValue(occluders)!);

        scene.Clock.RequestSteps(1);
        scene.Frame();
        DrawOneFrame();
        Assert.Equal(0.0166667f, (float)frameSeconds.GetValue(occluders)!, 0.000001f);
    }

    [Fact]
    public void ALoadThatDropsItsTime_DropsTheTimeTheClockGaveToo()
    {
        var scene = new Scene();
        scene.Clock.Pause();
        scene.Clock.RequestSteps(1);
        var time = scene.Clock.BeginFrame(new GameTime(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(20)), 1f / 60f);
        Assert.NotEqual(TimeSpan.Zero, time.ElapsedGameTime);

        // What LoadTimeDiscard calls; the reset of MonoGame needs its timer.
        scene.Rig.Set(typeof(Game), "_gameTimer", new System.Diagnostics.Stopwatch());
        scene.Rig.Set(typeof(Game), "_gameTime", new GameTime());
        typeof(CasaEngineGame).GetMethod("DropElapsedTime", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(scene.Rig.Game, null);

        Assert.Equal(TimeSpan.Zero, time.ElapsedGameTime);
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

    [Fact]
    public void TenSteps_MoveTheWorldAsTenNormalFramesDo()
    {
        var stepped = Run((scene, _) =>
        {
            scene.Clock.RequestSteps(10);
            for (int i = 0; i < 10; i++)
            {
                scene.Frame();
            }
        });
        var normal = Run((scene, frameMilliseconds) =>
        {
            for (int i = 0; i < 10; i++)
            {
                scene.Frame(frameMilliseconds);
            }
        });

        Assert.Equal(10, normal.CharacterSteps);
        Assert.True(normal.IsCoroutineOver);
        Assert.Equal(normal, stepped);
    }

    private readonly record struct Moved(long CharacterSteps, Vector3 Body, int Particles, bool IsCoroutineOver);

    /// <summary>A world with a fixed step character motion, a falling body, particles and a coroutine that waits.</summary>
    private static Moved Run(Action<Scene, double> frames)
    {
        var particles = new ParticleSystemComponent();
        var scene = new Scene(world =>
        {
            var entity = new Entity { Name = "Particles", RootComponent = particles };
            world.AddEntity(entity);
        });
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, EmitterId = Guid.NewGuid(), Duration = 10f, MaxParticles = 100 };
        emitter.GetOrAddModule<RateModule>().Rate = 60f;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(5f);
        asset.Emitters.Add(emitter);
        particles.SetParticleEffectAsset(asset, 4242u);

        var motion = scene.World.RuntimeSystems.CharacterMotion;
        motion.FixedTimeStep = 1f / 60f;
        // A fresh context, so that nothing is left in the accumulator of the physics.
        scene.Rig.Game.PhysicsSystemComponent.ReleaseContext(scene.World);
        var body = AddFallingBody(scene.Rig.Game.PhysicsSystemComponent.GetOrCreateContext(scene.World));
        bool isCoroutineOver = false;
        scene.World.CoroutineManager.StartCoroutine(Wait());
        long steps = motion.ExecutedFixedStepCount;

        // One frame of a MonoGame loop at its default 60 updates per second: 166 667 ticks.
        frames(scene, TimeSpan.FromTicks(166667).TotalMilliseconds);

        return new Moved(motion.ExecutedFixedStepCount - steps, body.WorldTransform.Translation,
            particles.RuntimeInstance!.AliveCount, isCoroutineOver);

        IEnumerator Wait()
        {
            yield return new WaitForSeconds(0.14f);
            isCoroutineOver = true;
        }
    }

    private static PhysicsBody AddFallingBody(PhysicsWorld world)
    {
        var definition = new PhysicsDefinition { PhysicsType = PhysicsType.Dynamic, Mass = 1f };
        var matrix = Matrix.CreateTranslation(100f, 100f, 100f);
        return world.AddRigidBody(new Sphere(), Vector3.One, ref matrix, new object(), definition, CollisionProfileIds.WorldDynamic);
    }
}
