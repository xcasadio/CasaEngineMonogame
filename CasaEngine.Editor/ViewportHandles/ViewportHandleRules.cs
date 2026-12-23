#nullable enable
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>When a view shows and picks component handles, free of any graphics object (ADR-0398).</summary>
public static class ViewportHandleRules
{
    /// <summary>
    /// True only in a view that asked for the handles, which shows the edited world, outside Play and not through a camera of the
    /// world. The drawing and the picking read this same rule.
    /// </summary>
    public static bool AreHandlesAvailable(bool isRequestedByView, bool isPlaying, bool hasWorldOverride, bool isPilotingCamera)
        => isRequestedByView && !isPlaying && !hasWorldOverride && !isPilotingCamera;

    /// <summary>With Ctrl, Shift or Alt held, a click keeps its meaning for the entities and ignores the handles.</summary>
    public static bool CanClickPickHandle(in KeyboardState keyboard)
        => keyboard.IsKeyUp(Keys.LeftControl) && keyboard.IsKeyUp(Keys.RightControl)
           && keyboard.IsKeyUp(Keys.LeftShift) && keyboard.IsKeyUp(Keys.RightShift)
           && keyboard.IsKeyUp(Keys.LeftAlt) && keyboard.IsKeyUp(Keys.RightAlt);
}
