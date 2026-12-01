namespace CasaEngine.Editor.Runtime;

/// <summary>When the world viewport draws its grid (ai-agent/tasks/editor-camera-scale-tasks.md, P5 and P7).</summary>
internal static class GridViewRules
{
    /// <summary>
    /// True when the view draws its grid. The "Grid" button and the <c>viewport.show_grid</c> preference belong to the
    /// view that has the toolbar (the main world viewport): a view without toolbar, such as an asset preview, always
    /// draws its grid.
    /// </summary>
    public static bool ShouldDrawGrid(bool showGizmoToolbar, bool showGrid)
    {
        return !showGizmoToolbar || showGrid;
    }
}
