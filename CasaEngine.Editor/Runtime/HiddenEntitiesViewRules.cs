using CasaEngine.Framework.Scene.Entities;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// When the world viewport draws, marks and picks the entities whose <see cref="Entity.IsVisible"/> is false. The
/// entities are never changed: the view only asks the world to draw them.
/// </summary>
internal static class HiddenEntitiesViewRules
{
    /// <summary>
    /// True when the view draws the hidden entities: the view allows it (the main world viewport only), it shows the
    /// edited world rather than a substituted one, the editor is not playing, and the toolbar button is on.
    /// </summary>
    public static bool ShouldDrawHiddenEntities(
        bool allowsHiddenEntities,
        bool hasWorldOverride,
        bool isPlayModeActive,
        bool buttonActive)
    {
        return allowsHiddenEntities && !hasWorldOverride && !isPlayModeActive && buttonActive;
    }

    /// <summary>
    /// True when the game would not draw <paramref name="entity"/>: its own <see cref="Entity.IsVisible"/>, or the one
    /// of one of its ancestors, is false (a hidden entity hides its whole subtree).
    /// </summary>
    public static bool IsHiddenInGame(Entity entity)
    {
        for (Entity current = entity; current != null; current = current.Parent)
        {
            if (!current.IsVisible)
            {
                return true;
            }
        }

        return false;
    }
}
