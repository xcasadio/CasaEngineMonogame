using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// What gives the interface of a view its design resolution and its time when the game does not (ADR-0569): the view of a preview of
/// the editor, where the editor has no design resolution of its own and where the time follows the preview.
/// </summary>
internal interface IUIRootDriver
{
    /// <summary>The design resolution of the screens (ADR-0447), or null for screens that are not scaled.</summary>
    Point? DesignResolution { get; }

    /// <summary>The time the screens advance by in this update, taken once per update.</summary>
    TimeSpan TakeElapsedTime();
}
