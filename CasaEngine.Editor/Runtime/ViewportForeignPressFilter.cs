using CasaEngine.Framework.Scene.Cameras;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// Remembers the mouse buttons pressed while the pointer did not belong to a viewport (over another panel, a dock
/// splitter, a context menu). The input router routes the pointer by position only, so such a button, still held when
/// the pointer crosses the view, would otherwise read as a camera gesture. A button stays foreign until it is released.
/// </summary>
internal sealed class ViewportForeignPressFilter
{
    private ViewportMouseButtons _previousButtons;

    /// <summary>The held buttons whose press did not belong to the view.</summary>
    public ViewportMouseButtons ForeignButtons { get; private set; }

    /// <summary>True while at least one button pressed outside the view is held.</summary>
    public bool HasForeignPress => ForeignButtons != ViewportMouseButtons.None;

    /// <summary>
    /// Runs once per frame with the raw window mouse state, which reports the buttons wherever the pointer is.
    /// </summary>
    /// <param name="windowMouseState">Mouse state of the window, not the one routed to the view.</param>
    /// <param name="pressBelongsToView">The pointer belongs to the view this frame: a button pressed now is the view's.</param>
    public void Update(in MouseState windowMouseState, bool pressBelongsToView)
    {
        var heldButtons = ReadButtons(windowMouseState);
        var newlyPressedButtons = heldButtons & ~_previousButtons;

        ForeignButtons &= heldButtons;
        if (!pressBelongsToView)
        {
            ForeignButtons |= newlyPressedButtons;
        }

        _previousButtons = heldButtons;
    }

    private static ViewportMouseButtons ReadButtons(in MouseState mouseState)
    {
        var buttons = ViewportMouseButtons.None;
        if (mouseState.LeftButton == ButtonState.Pressed)
        {
            buttons |= ViewportMouseButtons.Left;
        }

        if (mouseState.RightButton == ButtonState.Pressed)
        {
            buttons |= ViewportMouseButtons.Right;
        }

        if (mouseState.MiddleButton == ButtonState.Pressed)
        {
            buttons |= ViewportMouseButtons.Middle;
        }

        return buttons;
    }
}
