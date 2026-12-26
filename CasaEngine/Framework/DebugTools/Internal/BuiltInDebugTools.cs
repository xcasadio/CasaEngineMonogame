using System.Globalization;
using CasaEngine.Framework.Application;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>The tools of the engine, registered when the registry of a game is made; left out of a build without the tools.</summary>
internal static class BuiltInDebugTools
{
    // Ten seconds of steps at 60 Hz.
    private const int MaximumSteps = 600;

    public static void Register(CasaEngineGame game, DebugToolRegistry registry)
    {
        // What the volumes were before the tool changed them; null when it did not.
        bool? volumesBefore = null;
        registry.Register(new DebugToggle(
            "physics.debug_draw", "Physics volumes", "Physics", "Draws the bodies, contacts and collision fields of the physics.",
            () => game.PhysicsDebugViewRendererComponent?.DisplayPhysics ?? false,
            value =>
            {
                if (game.PhysicsDebugViewRendererComponent is { } view)
                {
                    bool before = volumesBefore ?? view.DisplayPhysics;
                    view.DisplayPhysics = value;
                    volumesBefore = value == before ? null : before;
                }
            })
        {
            Unavailable = () => game.PhysicsDebugViewRendererComponent == null ? "The game is not initialized." : null,
        });

        RegisterTime(game, registry);
        RegisterCamera(game, registry);
        RegisterInterface(game, registry);
        RegisterErrors(game, registry);

        game.RenderDebug = new RenderDebugTools(game);
        game.RenderDebug.Register(registry);

        game.EngineDraw = new EngineDrawTools(game);
        game.EngineDraw.Register(registry);

        game.DebugDrawStore = new DebugDrawStore(game);
        game.DebugDrawStore.Register(registry);

        game.EntityOverlay = new EntityOverlay(game);
        game.EntityOverlay.Register(registry);

        new ScriptReadouts(() => game.GameManager?.CurrentWorld, () => game.RealTotalTime.TotalSeconds).Register(registry);

        game.Measurement = new MeasurementTools(game);
        game.Measurement.Register(registry);

        registry.TurnedOff = () =>
        {
            // The errors first: no message may pause the game once its pause is lifted.
            if (game.ErrorPause is { } errors)
            {
                errors.IsOn = false;
                errors.Clear();
            }

            game.SimulationClock.UndoTools();
            game.FreeCamera?.SetOn(false);
            game.RenderDebug?.Reset();
            game.EngineDraw?.Reset();
            game.DebugDrawStore?.Clear();
            if (game.EntityOverlay is { } overlay)
            {
                overlay.IsOn = false;
            }

            if (game.UIInspector is { } inspector)
            {
                inspector.IsOn = false;
            }

            game.Measurement?.SetOn(false);
            if (volumesBefore is { } volumes && game.PhysicsDebugViewRendererComponent is { } view)
            {
                view.DisplayPhysics = volumes;
                volumesBefore = null;
            }
        };
    }

    private static void RegisterErrors(CasaEngineGame game, DebugToolRegistry registry)
    {
        var errors = new ErrorPause(game);
        game.ErrorPause = errors;
        registry.PauseRequested = errors.RequestPause;
        game.SimulationClock.FrameStarting = errors.ApplyDuePause;
        game.SimulationClock.Resetting = errors.Clear;

        registry.Register(new DebugToggle(
            "errors.pause", "Pause on error", "Errors", "Pauses the game at the first logged error. The same message does not pause it twice.",
            () => errors.IsOn, value => errors.IsOn = value)
        {
            Unavailable = () => game.IsEditorOutsideSession ? "No play session is running." : null,
        });

        registry.Register(new DebugReadout(
            "errors.last", "Last", "Errors", "The last error or pause reason, with the frame it paused at.", () => errors.Last));

        registry.Register(new DebugReadout(
            "errors.count", "Count", "Errors", "How many errors were logged while the game pauses on them.",
            () => errors.Count.ToString(CultureInfo.InvariantCulture)));

        registry.Register(new DebugAction(
            "errors.clear", "Clear", "Errors", "Forgets the errors seen, so that each can pause the game again.",
            _ => errors.Clear(), 1));
    }

    private static void RegisterInterface(CasaEngineGame game, DebugToolRegistry registry)
    {
        var inspector = new UIInspector(game);
        game.UIInspector = inspector;

        registry.Register(new DebugToggle(
            "ui.inspect", "Inspect", "Interface", "Frames the interface element of the game under the mouse.",
            () => inspector.IsOn, value => inspector.IsOn = value)
        {
            // Under the editor the frame has no window to be drawn over; the readouts still answer.
            Unavailable = () => game.ExecutionPolicy.UseExternalViewManagement ? "Only a game run alone draws the frame." : null,
        });

        registry.Register(new DebugReadout(
            "ui.element", "Element", "Interface", "The interface element under the mouse: its area, its state and where its values come from.",
            inspector.ElementText));

        registry.Register(new DebugReadout(
            "ui.focus", "Focus", "Interface", "The interface element that has the keyboard focus.", inspector.FocusText));
    }

    private static void RegisterCamera(CasaEngineGame game, DebugToolRegistry registry)
    {
        var camera = new FreeCamera(game);
        game.FreeCamera = camera;

        // Under the editor, the hosted game also updates the edited world: the camera only belongs to a play session.
        Func<string> unavailable = () => game.IsEditorOutsideSession ? "No play session is running." : null;
        Func<string> poseUnavailable = () => unavailable() ?? (camera.IsOn ? null : "The free camera is off.");

        registry.Register(new DebugToggle(
            "camera.free", "Free camera", "Camera", "Draws the game from a camera of its own, flown with the keyboard and the mouse.",
            () => camera.IsOn, camera.SetOn)
        {
            Unavailable = unavailable,
        });

        registry.Register(new DebugVector(
            "camera.position", "Position", "Camera", "Where the free camera is, in world units.",
            () => camera.Position, camera.SetPosition)
        {
            Unavailable = poseUnavailable,
        });

        registry.Register(new DebugNumber(
            "camera.yaw", "Yaw", "Camera", "The heading of the free camera, growing to the right.",
            -180f, 180f, "deg", () => camera.Yaw, camera.SetYaw)
        {
            Unavailable = poseUnavailable,
        });

        registry.Register(new DebugNumber(
            "camera.pitch", "Pitch", "Camera", "The elevation of the view of the free camera, growing upwards.",
            -90f, 90f, "deg", () => camera.Pitch, camera.SetPitch)
        {
            Unavailable = poseUnavailable,
        });

        registry.Register(new DebugNumber(
            "camera.speed", "Speed", "Camera", "How fast the free camera flies, pans and advances.",
            camera.MinSpeed, camera.MaxSpeed, "u/s", () => camera.Speed, value => camera.Speed = value)
        {
            Unavailable = unavailable,
        });
    }

    private static void RegisterTime(CasaEngineGame game, DebugToolRegistry registry)
    {
        // Under the editor, time only belongs to a play session: the edited world is not paused nor slowed.
        Func<string> unavailable = () => game.IsEditorOutsideSession ? "No play session is running." : null;

        registry.Register(new DebugToggle(
            "time.pause", "Pause", "Time", "Freezes the game and its sound.",
            () => game.SimulationClock.IsPaused,
            value =>
            {
                if (value)
                {
                    game.SimulationClock.PauseFromTools();
                }
                else
                {
                    game.SimulationClock.Resume();
                }
            })
        {
            Unavailable = unavailable,
        });

        registry.Register(new DebugAction(
            "time.step", "Step", "Time", "Pauses, then runs frames of one physics step each.",
            count => game.SimulationClock.RequestStepsFromTools(count), MaximumSteps,
            () => game.SimulationClock.PendingSteps > 0)
        {
            Interruptions = () => game.SimulationClock.StepInterruptions,
            Unavailable = unavailable,
        });

        registry.Register(new DebugNumber(
            "time.speed", "Speed", "Time", "Slows the game down. Multiplies the time scale of the game.",
            SimulationClock.MinimumSpeed, 1f, "x",
            () => game.SimulationClock.Speed,
            value => game.SimulationClock.SetSpeedFromTools(value))
        {
            Unavailable = unavailable,
        });

        registry.Register(new DebugReadout(
            "time.frame", "Frame", "Time", "The number of the last simulated frame.",
            () => (game.GameManager?.LastFrameTime.FrameIndex ?? 0).ToString(CultureInfo.InvariantCulture)));
    }
}
