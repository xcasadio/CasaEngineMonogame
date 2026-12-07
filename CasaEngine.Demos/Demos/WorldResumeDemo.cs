using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A world that sleeps while another one plays, then comes back (ADR-0289). World A (a virtual resolution of 320 x 240,
/// a camera above and behind, three cubes that swing and count their frames) is put to sleep by <see cref="World.Sleep"/>,
/// and world B (640 x 360, a camera above, two spinning cubes), built by this demo and installed with
/// <see cref="GameManager.SetWorldToLoad(World)"/>, plays. <see cref="GameManager.ResumeWorld"/> then gives A back: the
/// next update A is the current world again, with its resolution, its entities where they were and its counters where they
/// stopped, and the views the runtime view bootstrapper builds for it. B is cleared once <see cref="GameManager.WorldResumed"/>
/// is raised: the demo owns B, and owns A while B plays.
/// <para/>
/// The UI screens the app opened on the view of A are gone with that view (<c>ViewManager.Clear()</c> when B is
/// installed): the app opens them again on <c>WorldResumed</c> (see <c>DemosGame</c>).
/// </summary>
/// <remarks>
/// With <c>CASAENGINE_DEMO_WORLD_RESUME=&lt;frames&gt;</c> (a positive number of frames, 30 when the value is not a number)
/// the demo plays A for that many frames, B for that many frames, A again for that many frames, writes one
/// <c>[WorldResume]</c> line for each moment (the virtual resolution in force, the camera of the view, the counters and
/// the positions of A), then the result, sets the exit code (0 when every check holds) and closes itself. Run it from the
/// <c>CasaEngine.Demos</c> folder with <c>CASAENGINE_START_DEMO="World resume demo"</c>.
/// </remarks>
public class WorldResumeDemo : Demo
{
    private const string AutomationVariable = "CASAENGINE_DEMO_WORLD_RESUME";
    private const string LeaveAction = "WorldResume.Leave";
    private const string ReturnAction = "WorldResume.Return";
    private const int DefaultAutomationFrames = 30;
    private const float PositionTolerance = 0.0001f;

    private static readonly Vector3 CameraAPosition = new(0f, 6f, 12f);
    private static readonly Vector3 CameraBPosition = new(0f, 14f, 0.5f);

    private enum Phase
    {
        PlayingA,
        LeavingA,
        PlayingB,
        ReturningToA,
        BackInA,
        Done,
    }

    private CasaEngineGame _game;
    private World _worldA;
    private World _worldB;
    private CameraComponent _cameraA;
    private CameraComponent _cameraB;
    private readonly List<Swinger> _swingersA = new();
    private readonly List<Swinger> _swingersB = new();
    private Phase _phase;
    private int _automationFrames;
    private int _framesInPhase;
    private bool _eventSubscribed;

    // What A looked like when it fell asleep, for the checks.
    private int _sleepCounter;
    private readonly List<Vector3> _sleepPositions = new();
    private int _sleepEntityCount;
    private string _virtualResolutionBefore = string.Empty;
    private string _virtualResolutionDuringB = string.Empty;
    private string _virtualResolutionAfter = string.Empty;
    private bool _cameraAfterIsCameraA;
    private bool _aWasFrozenDuringB;
    private bool _bIsClearedAfterTheReturn;
    private int _failedChecks;
    private readonly ErrorCounter _errors = new();

    public override string Title => "World resume demo";

    public override string Description =>
        "A game leaves a world and comes back to it as it was. World A (three cubes that swing and count their frames) is " +
        "put to sleep, world B plays with its own virtual resolution and its own camera, then A is resumed: the cubes are " +
        "where they stopped, the counters go on from where they were, and A has its resolution and its camera back.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("put world A to sleep and play world B", LeaveAction),
        DemoControl.ForActions("resume world A, and clear world B", ReturnAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "In world A the cubes swing and the counter above them goes up; in world B two other cubes spin.",
        "While B plays, A is asleep: nothing of it is updated, drawn or lost.",
        "Back in A, the cubes are where they stopped and the counter goes on from the value it had.",
        "The world, the resolution and the camera of each moment are written to log.txt on the lines [WorldResume].",
    };

    public override string DocumentationPath => "docs/engine/entity-component-lifecycle.md";

    public override World CreateWorld(CasaEngineGame game)
    {
        var world = new World
        {
            Name = "World A",
            VirtualResolution = new VirtualResolutionSettings { Width = 320, Height = 240 },
        };
        _worldA = world;
        return world;
    }

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _worldA = game.GameManager.CurrentWorld;
        _swingersA.Clear();
        _phase = Phase.PlayingA;
        _framesInPhase = 0;
        _failedChecks = 0;
        _aWasFrozenDuringB = false;
        _bIsClearedAfterTheReturn = false;

        if (!_errors.Installed)
        {
            Logs.AddLogger(_errors);
            _errors.Installed = true;
        }

        _errors.Count = 0;

        _automationFrames = ReadAutomationFrames();

        AddCube(game, _worldA, _swingersA, "A cube left", new Color(220, 70, 60), new Vector3(-3f, 0.5f, 0f), 2f, 0.07f);
        AddCube(game, _worldA, _swingersA, "A cube middle", new Color(240, 200, 60), new Vector3(0f, 0.5f, -2f), 1f, 0.11f);
        AddCube(game, _worldA, _swingersA, "A cube right", new Color(80, 170, 90), new Vector3(3f, 0.5f, 0f), 2f, 0.05f);

        if (!_eventSubscribed)
        {
            game.GameManager.WorldResumed += OnWorldResumed;
            _eventSubscribed = true;
        }
    }

    // World A has the default lights of the demos: ConfigureSceneLighting of the base class adds them to the world it is given.

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = "A camera" };
        var camera = new PerspectiveCameraComponent();
        entity.RootComponent = camera;
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        _cameraA = camera;
        return camera;
    }

    // Called each time a world of this demo is loaded: the camera it receives is the one of the view, A's or B's.
    public override void InitializeCamera(CameraComponent camera)
    {
        camera.SetPositionAndTarget(ReferenceEquals(camera, _cameraB) ? CameraBPosition : CameraAPosition, Vector3.Zero);
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null || _worldA == null)
        {
            return;
        }

        switch (_phase)
        {
            case Phase.PlayingA:
                if (_swingersA.Count > 0 && _swingersA[0].Frames > 0)
                {
                    _framesInPhase++;
                    if (WantsToLeave())
                    {
                        Leave();
                    }
                }

                break;

            case Phase.LeavingA:
                // B is the current world at once, and loads in the update that follows: it plays when its cubes count.
                if (_swingersB.Count > 0 && _swingersB[0].Frames > 0)
                {
                    _phase = Phase.PlayingB;
                    _framesInPhase = 0;
                }

                break;

            case Phase.PlayingB:
                _framesInPhase++;
                if (_automationFrames > 0 && _framesInPhase == _automationFrames / 2)
                {
                    LogMoment("during B (middle)");
                }

                if (WantsToReturn())
                {
                    Return();
                }

                break;

            case Phase.BackInA:
                _framesInPhase++;
                if (_automationFrames > 0 && _framesInPhase >= _automationFrames)
                {
                    Finish();
                }

                break;
        }
    }

    public override void Clean()
    {
        if (_game != null && _eventSubscribed)
        {
            _game.GameManager.WorldResumed -= OnWorldResumed;
        }

        // The app clears the current world, and B, when it is the current one, with it. A world that sleeps is the demo's
        // (ADR-0289): it is not the current world, nobody else clears it.
        if (_worldA is { IsAsleep: true })
        {
            _worldA.Clear();
        }

        _eventSubscribed = false;
        _swingersA.Clear();
        _swingersB.Clear();
        _cameraA = null;
        _cameraB = null;
        _worldA = null;
        _worldB = null;
        _game = null;
    }

    // ---- The switch ---------------------------------------------------------------------------------------------------

    private bool WantsToLeave()
        => _automationFrames > 0 ? _framesInPhase >= _automationFrames : DemoInput.WasPressed(_game, LeaveAction);

    private bool WantsToReturn()
        => _automationFrames > 0 ? _framesInPhase >= _automationFrames : DemoInput.WasPressed(_game, ReturnAction);

    private void Leave()
    {
        var game = _game!;
        var worldA = _worldA!;

        LogMoment("before B");
        _virtualResolutionBefore = DescribeVirtualResolution();
        _sleepCounter = _swingersA[0].Frames;
        _sleepEntityCount = worldA.Entities.Count;
        _sleepPositions.Clear();
        for (int i = 0; i < _swingersA.Count; i++)
        {
            _sleepPositions.Add(_swingersA[i].Owner!.RootComponent.Position);
        }

        // The demo owns A from here on, until ResumeWorld: the engine clears only the current world.
        worldA.Sleep();

        // B is loaded by the demo, not by name: SetWorldToLoad(string) throws while the current world sleeps.
        _worldB = CreateWorldB(game);
        game.GameManager.SetWorldToLoad(_worldB);
        _phase = Phase.LeavingA;
        _framesInPhase = 0;
    }

    private void Return()
    {
        LogMoment("leaving B");
        _virtualResolutionDuringB = DescribeVirtualResolution();
        _aWasFrozenDuringB = _swingersA[0].Frames == _sleepCounter && PositionsAreTheSleepOnes();

        // Deferred like SetWorldToLoad: A is the current world again in the next update.
        _game!.GameManager.ResumeWorld(_worldA!);
        _phase = Phase.ReturningToA;
        _framesInPhase = 0;
    }

    private void OnWorldResumed(object sender, EventArgs e)
    {
        if (_game == null || _worldA == null || _phase != Phase.ReturningToA)
        {
            return;
        }

        // Raised by UpdateWorld before A is updated: what is logged here is exactly what A was when it fell asleep.
        _virtualResolutionAfter = DescribeVirtualResolution();
        var viewCamera = _game.GameManager.ViewManager.ActiveView?.Camera;
        _cameraAfterIsCameraA = ReferenceEquals(viewCamera, _cameraA);
        LogMoment("after the return (WorldResumed)");

        // The manager never clears the world it replaces: B is the demo's to clear, now that it is no longer current.
        _worldB?.Clear();
        _bIsClearedAfterTheReturn = _worldB != null && _worldB.Entities.Count == 0 && !ReferenceEquals(_worldB, _game.GameManager.CurrentWorld);
        _swingersB.Clear();
        _cameraB = null;
        _worldB = null;

        _phase = Phase.BackInA;
        _framesInPhase = 0;

        if (_automationFrames == 0)
        {
            Logs.WriteInfo("[WorldResume] back in world A");
        }
    }

    private void Finish()
    {
        LogMoment("after the return, a few frames later");

        Check(_aWasFrozenDuringB, "world A was frozen while B played (counter and positions unchanged)");
        Check(_virtualResolutionBefore == "320x240", $"before B the virtual resolution is 320x240 ({_virtualResolutionBefore})");
        Check(_virtualResolutionDuringB == "640x360", $"during B the virtual resolution is 640x360 ({_virtualResolutionDuringB})");
        Check(_virtualResolutionAfter == "320x240", $"after the return the virtual resolution is 320x240 ({_virtualResolutionAfter})");
        Check(_cameraAfterIsCameraA, "after the return the camera of the view is the camera of A");
        Check(ReferenceEquals(_game!.GameManager.CurrentWorld, _worldA), "A is the current world");
        Check(_bIsClearedAfterTheReturn, "B was cleared after WorldResumed, and is not the current world");
        Check(!_worldA!.IsAsleep, "A is awake");
        Check(_worldA.Entities.Count == _sleepEntityCount, $"A holds the same entities ({_worldA.Entities.Count} / {_sleepEntityCount})");
        Check(_swingersA[0].Frames > _sleepCounter, "the counter of A goes on after the return");
        Check(_errors.Count == 0, $"no error was logged ({_errors.Count})");

        Logs.WriteInfo($"[WorldResume] result={(_failedChecks == 0 ? "PASS" : "FAIL")} failedChecks={_failedChecks}");
        _phase = Phase.Done;
        Environment.ExitCode = _failedChecks == 0 ? 0 : 1;
        _game.Exit();
    }

    private void Check(bool condition, string what)
    {
        if (!condition)
        {
            _failedChecks++;
            Logs.WriteInfo($"[WorldResume] FAIL: {what}");
        }
    }

    private bool PositionsAreTheSleepOnes()
    {
        for (int i = 0; i < _swingersA.Count; i++)
        {
            if (Vector3.Distance(_swingersA[i].Owner!.RootComponent.Position, _sleepPositions[i]) > PositionTolerance)
            {
                return false;
            }
        }

        return true;
    }

    // ---- Worlds -------------------------------------------------------------------------------------------------------

    private World CreateWorldB(CasaEngineGame game)
    {
        var world = new World
        {
            Name = "World B",
            VirtualResolution = new VirtualResolutionSettings { Width = 640, Height = 360 },
        };

        _swingersB.Clear();
        AddCube(game, world, _swingersB, "B cube left", new Color(70, 110, 230), new Vector3(-2f, 0.5f, 0f), 0f, 0.2f);
        AddCube(game, world, _swingersB, "B cube right", new Color(200, 80, 220), new Vector3(2f, 0.5f, 0f), 0f, 0.13f);

        // B has its own camera, above the cubes, so that the camera of the view tells the two worlds apart.
        var cameraEntity = new Entity { Name = "B camera" };
        var camera = new PerspectiveCameraComponent();
        cameraEntity.RootComponent = camera;
        camera.SetPositionAndTarget(CameraBPosition, Vector3.Zero);
        cameraEntity.Initialize();
        world.AddEntity(cameraEntity);
        _cameraB = camera;

        var environment = world.EnvironmentSettings;
        environment.Type = EnvironmentType.None;
        environment.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        environment.BackgroundColor = new Color(45, 25, 70);
        environment.BackgroundCubemap = null;
        environment.SpecularEnvironmentCubemap = null;
        environment.AmbientColor = Vector3.One;
        environment.AmbientIntensity = 0.35f;
        environment.MarkDirty();
        DemoSceneLightRig.AddLegacyDirectionalRig(world);

        return world;
    }

    private static void AddCube(CasaEngineGame game, World world, List<Swinger> swingers, string name, Color color, Vector3 origin, float swing, float speed)
    {
        StaticModel model = StaticModel.CreateFromPrimitive(new BoxPrimitive());
        model.Meshes[0].Initialize(game.GraphicsDevice);
        model.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color };

        var entity = new Entity { Name = name };
        entity.RootComponent = new StaticModelComponent { StaticModel = model, Position = origin };
        var swinger = new Swinger { Origin = origin, Swing = swing, Speed = speed };
        entity.AddComponent(swinger);
        world.AddEntity(entity);
        swingers.Add(swinger);
    }

    // ---- Log ----------------------------------------------------------------------------------------------------------

    private string DescribeVirtualResolution()
    {
        var virtualResolution = _game!.ActiveVirtualResolution;
        return virtualResolution == null
            ? "none"
            : string.Create(CultureInfo.InvariantCulture, $"{virtualResolution.Width}x{virtualResolution.Height}");
    }

    /// <summary>
    /// One line: the current world, the virtual resolution in force, the camera of the active view (which world it belongs
    /// to, its position, its viewport), the UI screens on that view, and the state of world A (sleeping, counters, positions).
    /// </summary>
    private void LogMoment(string moment)
    {
        var game = _game!;
        var view = game.GameManager.ViewManager.ActiveView;
        var camera = view?.Camera;
        var uiScreens = game.GameManager.ViewManager.GetActiveUIView() is UIRoot uiRoot ? uiRoot.ScreenStack.Screens.Count : 0;

        var line = new System.Text.StringBuilder("[WorldResume] ");
        line.Append(CultureInfo.InvariantCulture, $"{moment}: world={game.GameManager.CurrentWorld?.Name}, virtual={DescribeVirtualResolution()}");
        if (camera != null)
        {
            var p = camera.Position;
            var vp = camera.Viewport;
            line.Append(CultureInfo.InvariantCulture,
                $", viewCamera={camera.Owner?.Name} of {camera.Owner?.World?.Name} at ({p.X:0.##}, {p.Y:0.##}, {p.Z:0.##}) viewport={vp.Width}x{vp.Height}");
        }

        line.Append(CultureInfo.InvariantCulture, $", uiScreens={uiScreens}");
        if (_worldA != null && _swingersA.Count > 0)
        {
            line.Append(CultureInfo.InvariantCulture, $", A asleep={_worldA.IsAsleep}, A counter={_swingersA[0].Frames}, A positions=");
            for (int i = 0; i < _swingersA.Count; i++)
            {
                var p = _swingersA[i].Owner!.RootComponent.Position;
                line.Append(CultureInfo.InvariantCulture, $"({p.X:0.####}, {p.Y:0.####}, {p.Z:0.####})");
            }
        }

        Logs.WriteInfo(line.ToString());
    }

    private static int ReadAutomationFrames()
    {
        var value = Environment.GetEnvironmentVariable(AutomationVariable);
        if (string.IsNullOrWhiteSpace(value))
        {
            return 0;
        }

        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int frames) && frames > 1
            ? frames
            : DefaultAutomationFrames;
    }

    // ---- Components ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// Counts the frames the world updates it, and swings (or spins) its cube from them: nothing runs while its world sleeps.
    /// A cube alone is a static decoration that is never updated, so this component asks for an update every frame.
    /// </summary>
    private sealed class Swinger : EntityComponent, IEntityPolicyDefaultsProvider
    {
        public Vector3 Origin { get; set; }

        public float Swing { get; set; }

        public float Speed { get; set; }

        public int Frames { get; private set; }

        public void ApplyEntityPolicyDefaults(Entity owner, ref EntityPolicyDefaultsBuilder defaults)
            => defaults.Apply(EntityPolicySet.DynamicDefault);

        public override void Update(float elapsedTime)
        {
            Frames++;
            var root = Owner!.RootComponent;
            root.Position = Origin + new Vector3(MathF.Sin(Frames * Speed) * Swing, 0f, 0f);
            root.Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, Frames * Speed);
            base.Update(elapsedTime);
        }

        public override EntityComponent Clone() => throw new NotSupportedException();
    }

    private sealed class ErrorCounter : ILogger
    {
        private int _count;

        public bool Installed { get; set; }

        public int Count
        {
            get => Volatile.Read(ref _count);
            set => Volatile.Write(ref _count, value);
        }

        public void Close()
        {
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }

        public void WriteWarning(string msg)
        {
        }

        public void WriteError(string msg)
        {
            Interlocked.Increment(ref _count);
        }
    }
}
