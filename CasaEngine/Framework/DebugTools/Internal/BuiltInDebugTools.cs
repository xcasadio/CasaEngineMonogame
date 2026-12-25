using CasaEngine.Framework.Application;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>The tools of the engine, registered when the registry of a game is made; left out of a build without the tools.</summary>
internal static class BuiltInDebugTools
{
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
    }
}
