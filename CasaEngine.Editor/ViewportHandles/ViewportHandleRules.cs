#nullable enable
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>When a view shows and picks component handles, free of any graphics object (ADR-0398).</summary>
public static class ViewportHandleRules
{
    /// <summary>
    /// True only in a view that asked for the handles, outside Play and not through a camera of the world. A view that shows the
    /// edited world takes the handles of the selection; a preview, which shows another world, takes handles only when it declared
    /// a source of its own (ADR-0638). The drawing and the picking read this same rule.
    /// </summary>
    public static bool AreHandlesAvailable(
        bool isRequestedByView, bool isPlaying, bool hasWorldOverride, bool isPilotingCamera, bool hasOwnSource = false)
        => isRequestedByView && !isPlaying && (!hasWorldOverride || hasOwnSource) && !isPilotingCamera;

    /// <summary>With Ctrl, Shift or Alt held, a click keeps its meaning for the entities and ignores the handles.</summary>
    public static bool CanClickPickHandle(in KeyboardState keyboard)
        => keyboard.IsKeyUp(Keys.LeftControl) && keyboard.IsKeyUp(Keys.RightControl)
           && keyboard.IsKeyUp(Keys.LeftShift) && keyboard.IsKeyUp(Keys.RightShift)
           && keyboard.IsKeyUp(Keys.LeftAlt) && keyboard.IsKeyUp(Keys.RightAlt);
}
