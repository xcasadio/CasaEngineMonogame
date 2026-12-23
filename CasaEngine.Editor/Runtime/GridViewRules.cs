namespace CasaEngine.Editor.Runtime;

/// <summary>When the world viewport draws its grid (docs/tasks/editor-camera-scale-tasks.md, P5 and P7) and its axis triad.</summary>
internal static class GridViewRules
{
    /// <summary>
    /// True when the view draws its grid. The "Grid" button and the <c>viewport.show_grid</c> preference belong to the
    /// view that has the toolbar (the main world viewport): a view without toolbar, such as an asset preview, always
    /// draws its grid. No view draws it during Play, paused included, where the view shows the game; the choice of the
    /// author is left as it is.
    /// </summary>
    public static bool ShouldDrawGrid(bool showGizmoToolbar, bool showGrid, bool isPlayModeActive)
    {
        return !isPlayModeActive && (!showGizmoToolbar || showGrid);
    }

    /// <summary>
    /// True when the view draws its axis triad: not during Play, paused included, where the view shows the game. The
    /// triad is the same in the 2D and the 3D view.
    /// </summary>
    public static bool ShouldDrawAxis(bool isPlayModeActive)
    {
        return !isPlayModeActive;
    }
}
