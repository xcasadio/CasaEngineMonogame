using CasaEngine.Core.Time;
using CasaEngine.Framework.Configuration.Project;

namespace CasaEngine.Framework.Application;

/// <summary>
/// The object of a game that lives from its start to its end, across worlds: it holds the services and the state of the
/// session as fields. A project names its class with <see cref="ProjectSettings.GameInstanceClass"/>, or a host gives the
/// object with <see cref="EngineRuntimeContext.GameInstanceFactory"/>. There is one new object per session, with the launcher
/// as in the play mode of the editor.
/// <para/>
/// State kept in static fields survives the session in the editor: keep it here or in a world.
/// </summary>
public abstract class GameInstance
{
    /// <summary>The running game. Set by the engine before <see cref="OnStart"/>.</summary>
    public CasaEngineGame Game { get; internal set; }

    /// <summary>
    /// Called once, when the services of the game are ready and before the first world loads. A world asked for here with
    /// <see cref="GameManager.SetWorldToLoad(string)"/> replaces the first world of the project, except when the session plays
    /// the world open in the editor (<see cref="GameStartMode.OpenWorld"/>).
    /// </summary>
    protected internal virtual void OnStart(GameInstanceContext context)
    {
    }

    /// <summary>
    /// Called for each world that loaded, the first one included: the world has begun play and the views of the game
    /// (<see cref="GameManager.GameViews"/>) show it, with their default look. Comes just before
    /// <see cref="GameManager.WorldLoaded"/>, so before the first screen of the project. A world asked for here is loaded at the next
    /// update: the event, the first screen and the update of <paramref name="world"/> are skipped.
    /// </summary>
    protected internal virtual void OnWorldLoaded(Scene.World.World world)
    {
    }

    /// <summary>
    /// Called when a sleeping world was given back with <see cref="GameManager.ResumeWorld"/>, with the same guarantees on the
    /// views as <see cref="OnWorldLoaded"/>. Comes just before <see cref="GameManager.WorldResumed"/>.
    /// </summary>
    protected internal virtual void OnWorldResumed(Scene.World.World world)
    {
    }

    /// <summary>
    /// Called once per update of the game, last: after the world, the components of the game and the user interface. Still
    /// called when the time scale is zero.
    /// </summary>
    protected internal virtual void OnUpdate(FrameTime frameTime)
    {
    }

    /// <summary>
    /// Called once per started object, after the current world is cleared and before the services of the game are released.
    /// It must release what the object holds, including a world it put to sleep. It is also called when
    /// <see cref="OnStart"/> or a later step of the game threw, so it must accept an object that is only partly started.
    /// </summary>
    protected internal virtual void OnShutdown()
    {
    }
}
