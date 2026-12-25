using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.Input;

/// <summary>
/// Hides the mouse from a window that does not have the focus. MonoGame DesktopGL reads the cursor and the buttons of the
/// whole desktop (<c>SDL_GetGlobalMouseState</c>), so without this filter a click or a move made in another window, in
/// front of this one, reaches it. A drag that leaves the window keeps the focus and is not concerned.
/// </summary>
/// <remarks>
/// While the window is inactive the pointer stays where it was, every button is up and the wheels do not turn: a gesture in
/// progress ends there. The first read with the focus back only places the pointer, buttons still up, so the click that gave
/// the focus is seen on the next read, with no movement on the frame of the press. Expects one read per frame.
/// Files dropped from another program arrive without the focus, and their target is what lies under the pointer:
/// <see cref="RevealPointerOnNextRead"/> moves the pointer there, buttons up and wheels still.
/// </remarks>
internal sealed class InactiveWindowMouseFilter
{
    // Until the window has had the focus once, the pointer is outside it: nothing is hovered.
    private MouseState _reported = new(-1, -1, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
    private bool _wasActive;
    private int _ignoredWheel;
    private int _ignoredHorizontalWheel;
    private bool _revealPointer;

    /// <summary>The next read of an inactive window places the pointer where it is, once.</summary>
    public void RevealPointerOnNextRead() => _revealPointer = true;

    public MouseState Apply(in MouseState state, bool isWindowActive)
    {
        bool revealPointer = _revealPointer;
        _revealPointer = false;

        if (!isWindowActive)
        {
            _wasActive = false;
            _reported = revealPointer
                ? ReleaseButtons(state.X, state.Y)
                : ReleaseButtons(_reported.X, _reported.Y);
            return _reported;
        }

        if (!_wasActive)
        {
            _wasActive = true;

            // The wheel values are running totals: what was turned meanwhile is taken off for good.
            _ignoredWheel = state.ScrollWheelValue - _reported.ScrollWheelValue;
            _ignoredHorizontalWheel = state.HorizontalScrollWheelValue - _reported.HorizontalScrollWheelValue;
            _reported = ReleaseButtons(state.X, state.Y);
            return _reported;
        }

        _reported = new MouseState(
            state.X,
            state.Y,
            state.ScrollWheelValue - _ignoredWheel,
            state.LeftButton,
            state.MiddleButton,
            state.RightButton,
            state.XButton1,
            state.XButton2,
            state.HorizontalScrollWheelValue - _ignoredHorizontalWheel);
        return _reported;
    }

    private MouseState ReleaseButtons(int x, int y) => new(
        x,
        y,
        _reported.ScrollWheelValue,
        ButtonState.Released,
        ButtonState.Released,
        ButtonState.Released,
        ButtonState.Released,
        ButtonState.Released,
        _reported.HorizontalScrollWheelValue);
}
