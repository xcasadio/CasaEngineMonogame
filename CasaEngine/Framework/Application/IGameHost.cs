using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Application;

/// <summary>What owns the window when the game does not: the editor during a play session.</summary>
public interface IGameHost
{
    /// <summary>The window that really receives the text and the mouse.</summary>
    GameWindow Window { get; }

    /// <summary>True when the window has the focus of the system.</summary>
    bool IsActive { get; }

    /// <summary>The rectangle of the game in <see cref="Window"/>.</summary>
    Rectangle ScreenBounds { get; }

    /// <summary>The view that shows the game.</summary>
    RenderView MainView { get; }

    /// <summary>
    /// Makes <see cref="MainView"/> show <paramref name="world"/>, loaded or resumed: its camera, a new user interface without
    /// the screens of the previous world, and the default look of the view.
    /// </summary>
    void BindWorld(Scene.World.World world);

    /// <summary>Asks for the end of the session. The host ends it after the current update, never during it.</summary>
    void RequestExit();
}
