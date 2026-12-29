namespace CasaEngine.Framework.UI;

/// <summary>
/// A screen that acts on the UI submit action itself, without the focus (ADR-0446), as the dialogue box does to go on. Optional,
/// read by <see cref="UIRoot"/> on each press of <c>Submit</c> of the project's UI input mapping, before the desktop sees it;
/// without a mapping it is never called.
/// <para/>
/// A modal one gets the press while it is the last pushed of the highest layer. One that is not modal gets it unless a screen
/// above it has the focus or acts on <c>Submit</c> too (ADR-0569).
/// </summary>
public interface IUIScreenSubmitHandler
{
    /// <summary>
    /// Called on a press of <c>Submit</c> (never a repeat) that the screen gets, while it does not suspend the navigation itself
    /// (<see cref="IUIScreenInputPolicy.IsNavigationSuspended"/>); a screen that must not act during its own animations checks them itself. True consumes the press: the desktop does not get it. False lets it go on, to the focused element.
    /// </summary>
    bool HandleSubmit();

    /// <summary>
    /// True when the game must not read, before the player releases it, a press the interface used (ADR-0569): the screen leaves the
    /// devices to the game. Read right after <see cref="HandleSubmit"/>, for the press it was called for. When that returned true,
    /// the press is hidden; when it returned false, it is hidden only if an element then handles it. Answer false for a press
    /// that is consumed without any effect. False by default.
    /// </summary>
    bool HidesSubmitFromGame => false;
}
