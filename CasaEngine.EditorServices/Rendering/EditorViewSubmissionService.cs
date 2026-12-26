using CasaEngine.Framework.Rendering;

namespace CasaEngine.EditorServices.Rendering;

/// <summary>
/// What an editor view pipeline does to the renderers when the drawing of its world fails. The engine keeps the queues of its
/// renderers internal; this service sees them (<c>InternalsVisibleTo</c>) and gives the editor, which does not, a way to empty
/// them.
/// </summary>
internal static class EditorViewSubmissionService
{
    /// <summary>Drops the meshes queued for a view that will not be drawn, so the next view does not get them.</summary>
    public static void DiscardMeshes(IReadOnlyList<IViewFlushableRenderer> renderers)
        => DefaultViewPipeline.ClearMeshSubmissions(renderers);
}
