using CasaEngine.Framework.Scene.World;

namespace CasaEngine.EditorServices.Effects;

/// <summary>
/// Keeps the images of the effects of a preview (ADR-0568) those of the game when the preview makes several steps between two renders: a
/// seek, frame steps, a fast play. The game takes an image in the render that first draws its step; here that render does not come.
/// </summary>
public static class PreviewSceneCaptures
{
    /// <summary>
    /// Takes the images that wait for the step <paramref name="world"/> shows now. Call it before each step of the preview. It costs
    /// nothing when none is due, and the drawing of the entities of an image otherwise. Does nothing for a world without a game.
    /// </summary>
    public static void TakeDue(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Game?.TakeDueSceneCaptures(world);
    }
}
