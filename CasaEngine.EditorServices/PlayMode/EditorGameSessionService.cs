using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;

namespace CasaEngine.EditorServices.PlayMode;

/// <summary>
/// What a play session asks of the engine that a game must not do itself: these members are internal to the engine, and this
/// service sees them for the editor, like <see cref="EditorWorldSleepService"/>.
/// </summary>
internal static class EditorGameSessionService
{
    /// <summary>Gives a registered view a new interface, without the screens of the previous one.</summary>
    public static void RecreateViewUI(CasaEngineGame game, RenderView view) => game.RecreateViewUI(view);
}
