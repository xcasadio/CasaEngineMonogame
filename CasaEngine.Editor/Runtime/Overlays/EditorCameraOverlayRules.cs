namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>When the viewport marks the cameras of the world (ai-agent/tasks/editor-camera-gizmo-tasks.md, P1).</summary>
public static class EditorCameraOverlayRules
{
    /// <summary>
    /// True when the view draws the icons of the cameras: only in a view that shows the editor overlays, and never in
    /// Play, where the view shows the camera of the game.
    /// </summary>
    public static bool ShouldDrawCameraIcons(bool showEditorOverlays, bool isPlayModeActive)
    {
        return showEditorOverlays && !isPlayModeActive;
    }

    /// <summary>
    /// True when the view draws the frustum of the selected camera (P3): same rule as the icons, edit mode in a view that
    /// shows the editor overlays.
    /// </summary>
    public static bool ShouldDrawSelectedCameraFrustum(bool showEditorOverlays, bool isPlayModeActive)
    {
        return ShouldDrawCameraIcons(showEditorOverlays, isPlayModeActive);
    }
}
