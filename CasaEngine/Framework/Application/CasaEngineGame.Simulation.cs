using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Application;

public partial class CasaEngineGame
{
    private SimulationClock _simulationClock;

    /// <summary>Pauses, steps and slows this game, without writing its <c>TimeScale</c>.</summary>
    public SimulationClock SimulationClock => _simulationClock ??= new SimulationClock();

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
