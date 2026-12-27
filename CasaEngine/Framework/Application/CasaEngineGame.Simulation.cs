using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Application;

public partial class CasaEngineGame
{
    private SimulationClock _simulationClock;

    /// <summary>Pauses, steps and slows this game, without writing its <c>TimeScale</c>.</summary>
    public SimulationClock SimulationClock => _simulationClock ??= CreateSimulationClock();

    /// <summary>The total time of MonoGame at the last update, whatever the clock made of the time.</summary>
    internal TimeSpan RealTotalTime { get; private set; }

    /// <summary>True for the game of the editor while nothing is played.</summary>
    internal bool IsEditorOutsideSession => ExecutionPolicy.UseExternalViewManagement && _session == null;

    private SimulationClock CreateSimulationClock()
    {
        var clock = new SimulationClock();

        // At once, not at the next update of the audio: a sound started in between is silent too. A step leaves it silent.
        clock.PausedChanged += () =>
        {
            AudioSystemComponent?.Service.SetSuspended(
                clock.IsPaused, ExecutionPolicy.UseExternalViewManagement ? AudioBusNames.Editor : null);
            // The rumble the game started would go on by itself. What a game sends to MonoGame itself is not seen.
            InputComponent?.GamePadManager?.SetVibrationSuspended(clock.IsPaused);
        };
        return clock;
    }

    /// <summary>MonoGame drops the time it has to catch up; the clock drops the time it gave to this frame.</summary>
    private void DropElapsedTime()
    {
        ResetElapsedTime();
        SimulationClock.DropFrameTime();
    }

    /// <summary>True for the surface of a view of the game or of its window interface: not of a view of the editor.</summary>
    internal bool IsGameSurface(IRenderSurface surface)
    {
        if (ReferenceEquals(surface, _windowUISurface))
        {
            return true;
        }

        var views = GameManager?.GameViews;
        for (int i = 0; i < (views?.Count ?? 0); i++)
        {
            if (ReferenceEquals(views[i].Surface, surface))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A view of the editor keeps its interface while the game is paused.</summary>
    private bool IsGameWorld(Scene.World.World world)
    {
        if (ReferenceEquals(world, GameManager.CurrentWorld))
        {
            return true;
        }

        var views = GameManager.GameViews;
        for (int i = 0; i < views.Count; i++)
        {
            if (ReferenceEquals(views[i].World, world))
            {
                return true;
            }
        }

        return false;
    }
}
