using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices.Rendering;

/// <summary>
/// What the editor asks of the parallax layers (ADR-0612). The engine keeps it internal; this service sees it
/// (<c>InternalsVisibleTo</c>) and gives it to the editor, which does not.
/// </summary>
internal static class EditorParallaxLayerService
{
    /// <summary>Shows the layers of <paramref name="view"/> at the place of their sprite, or moving as the game shows them.</summary>
    public static void ShowLayersInPlace(RenderView view, bool inPlace) => view.ShowsParallaxLayersInPlace = inPlace;

    /// <summary>Why <paramref name="layer"/> does not act as its settings say, or null. Allocates nothing.</summary>
    public static string FindSetupProblem(ParallaxLayerComponent layer) => layer.FindSetupProblem();
}
