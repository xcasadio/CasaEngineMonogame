using CasaEngine.Framework.UI.MGUI;

namespace CasaEngine.Framework.UI;

/// <summary>
/// What a screen says about the navigation of the UI while it is at the top of its <see cref="ScreenStack"/> (ADR-0349).
/// Optional: a screen that does not implement it never suspends the navigation nor limits its directions.
/// <see cref="UIScreenBase"/> implements it with virtual properties, so a screen written in code overrides them.
/// </summary>
public interface IUIScreenInputPolicy
{
    /// <summary>
    /// True while the keyboard, the gamepad and the mouse must reach nothing, as during the wait of a data-driven screen
    /// (ADR-0081, ADR-0335). A press held through the suspension acts only once it is released. Read every frame.
    /// </summary>
    bool IsNavigationSuspended { get; }

    /// <summary>The directions that move the focus, through a UI input mapping (ADR-0337). Read every frame.</summary>
    UIScreenNavigationDirections NavigationDirections { get; }
}
