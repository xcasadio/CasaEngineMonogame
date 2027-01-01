namespace CasaEngine.Editor.Runtime;

/// <summary>When a viewport shows the parallax layers moving with the view, as the game does (ADR-0612).</summary>
internal static class ParallaxLayersViewRules
{
    /// <summary>
    /// True when the view moves the layers: it shows what the game shows (a cutscene preview, Play, a piloted camera), or the
    /// "Parallax" button is on. Otherwise the view is an edit view, where a layer stays at the place of its sprite.
    /// </summary>
    public static bool ShouldMoveLayers(bool showsGameView, bool isPlayModeActive, bool isCameraPilotActive, bool buttonActive)
        => showsGameView || isPlayModeActive || isCameraPilotActive || buttonActive;
}
