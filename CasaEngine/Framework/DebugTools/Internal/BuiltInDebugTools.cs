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
        registry.Register(new DebugToggle(
            "physics.debug_draw", "Physics volumes", "Physics", "Draws the bodies, contacts and collision fields of the physics.",
            () => game.PhysicsDebugViewRendererComponent?.DisplayPhysics ?? false,
            value =>
            {
                if (game.PhysicsDebugViewRendererComponent is { } view)
                {
                    view.DisplayPhysics = value;
                }
            })
        {
            Unavailable = () => game.PhysicsDebugViewRendererComponent == null ? "The game is not initialized." : null,
        });

        RegisterTime(game, registry);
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
                    game.SimulationClock.Pause();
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
            count => game.SimulationClock.RequestSteps(count), MaximumSteps,
            () => game.SimulationClock.PendingSteps > 0)
        {
            Unavailable = unavailable,
        });

        registry.Register(new DebugNumber(
            "time.speed", "Speed", "Time", "Slows the game down. Multiplies the time scale of the game.",
            SimulationClock.MinimumSpeed, 1f, "x",
            () => game.SimulationClock.Speed,
            value => game.SimulationClock.Speed = value)
        {
            Unavailable = unavailable,
        });

        registry.Register(new DebugReadout(
            "time.frame", "Frame", "Time", "The number of the last simulated frame.",
            () => (game.GameManager?.LastFrameTime.FrameIndex ?? 0).ToString(CultureInfo.InvariantCulture)));
    }
}
