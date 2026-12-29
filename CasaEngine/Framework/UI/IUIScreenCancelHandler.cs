namespace CasaEngine.Framework.UI;

/// <summary>
/// A screen that acts on the UI cancel action itself while it is at the top of its <see cref="ScreenStack"/> (ADR-0420), as a
/// menu written in code does to close or to leave a sub-selection. Optional, read by <see cref="UIRoot"/> on each press of
/// <c>Cancel</c> of the project's UI input mapping that the focused element did not consume; without a mapping it is never called.
/// </summary>
public interface IUIScreenCancelHandler
{
    /// <summary>
    /// Called on a press of <c>Cancel</c> (never a repeat) that nothing consumed (an open combo box closes first, a key a focused
    /// text box keeps never gets here), while the screen is the last pushed of the highest layer, the last screen pushed is not a
    /// <see cref="DataDrivenScreen"/> (which keeps its <c>cancel_command</c>) and the navigation is not suspended by the last screen
    /// pushed (<see cref="ScreenStack.IsNavigationSuspended"/>); a screen that must not act during its own animations checks them
    /// itself. The screen may leave the stack or push another one here. True when the screen acted on the press; either way no
    /// other screen gets it.
    /// </summary>
    bool HandleCancel();
}
