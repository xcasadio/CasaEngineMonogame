namespace CasaEngine.Framework.UI;

/// <summary>
/// A screen that acts on the UI submit action itself while it is at the top of its <see cref="ScreenStack"/> (ADR-0410), as the
/// dialogue box does to go on. Optional, read by <see cref="UIRoot"/> on each press of <c>Submit</c> of the project's UI input
/// mapping, before the desktop sees it; without a mapping it is never called.
/// </summary>
public interface IUIScreenSubmitHandler
{
    /// <summary>
    /// Called on a press of <c>Submit</c> (never a repeat) while the screen is the last pushed of the highest layer and the
    /// navigation is not suspended by the last screen pushed (<see cref="ScreenStack.IsNavigationSuspended"/>); a screen that
    /// must not act during its own animations checks them itself. True consumes the press: the desktop does not get it. False lets it go on, to the focused element.
    /// </summary>
    bool HandleSubmit();
}
