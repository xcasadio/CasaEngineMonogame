using CasaEngine.Framework.UI.MGUI;

namespace CasaEngine.Framework.UI;

/// <summary>
/// What a screen says about the navigation of the UI while it takes the keys of its <see cref="ScreenStack"/> (ADR-0449, ADR-0547).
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

    /// <summary>
    /// False for a screen that never waits for keys, such as a caption or a HUD (ADR-0547): <see cref="ScreenStack.InputScreen"/>
    /// skips it, so the screens under it keep the keyboard and the gamepad. True by default. Read every frame.
    /// </summary>
    bool AcceptsInput => true;

    /// <summary>
    /// True while the open screen keeps the player of its view from reading the keyboard, the mouse and the gamepad through
    /// <see cref="CasaEngine.Framework.Input.PlayerInput"/> (ADR-0547). False by default. Not read on a screen that sets
    /// <see cref="IUIScreen.BlocksViewsBelow"/>, which has its own rule. Read every frame.
    /// </summary>
    bool BlocksPlayer => false;
}
