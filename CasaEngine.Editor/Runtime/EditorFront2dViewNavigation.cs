#nullable enable

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Runtime;

/// <summary>What <see cref="EditorFront2dViewNavigation.Update"/> did with the input of a frame.</summary>
internal readonly record struct Front2dNavigationResult(bool Moved, bool PanStarted, bool PanEnded);

/// <summary>
/// The pan and the framing of the front 2D view of a document (a texture, a sprite, an image): the middle button drags the
/// picture and F frames it again. The wheel zoom stays with the view, which scales <see cref="PixelsPerWorldUnit"/>.
/// </summary>
internal sealed class EditorFront2dViewNavigation
{
    private MouseState _previousMouse;
    private KeyboardState _previousKeyboard;
    private bool _isPanning;

    /// <summary>How far the author moved the view from the centre of the framed content, in world units.</summary>
    public Vector2 Offset { get; private set; }

    /// <summary>The scale of the view; zero until the content is fitted to it.</summary>
    public float PixelsPerWorldUnit { get; set; }

    /// <summary>Forgets the pan and the zoom: the next use of the view fits the content again.</summary>
    public void Frame()
    {
        Offset = Vector2.Zero;
        PixelsPerWorldUnit = 0f;
    }

    public Front2dNavigationResult Update(MouseState mouse, KeyboardState keyboard, bool receivesInput, bool readsKeyboard)
    {
        bool moved = false;
        bool started = false;
        bool ended = false;

        if (receivesInput && mouse.MiddleButton == ButtonState.Pressed && _previousMouse.MiddleButton == ButtonState.Released)
        {
            _isPanning = true;
            started = true;
        }
        else if (_isPanning && mouse.MiddleButton == ButtonState.Pressed && PixelsPerWorldUnit > 0f)
        {
            int dx = mouse.X - _previousMouse.X;
            int dy = mouse.Y - _previousMouse.Y;
            if (dx != 0 || dy != 0)
            {
                // The picture follows the pointer: the view moves the other way, and screen Y goes down.
                Offset += new Vector2(-dx, dy) / PixelsPerWorldUnit;
                moved = true;
            }
        }

        if (_isPanning && mouse.MiddleButton == ButtonState.Released)
        {
            _isPanning = false;
            ended = true;
        }

        if (readsKeyboard && keyboard.IsKeyDown(Keys.F) && !_previousKeyboard.IsKeyDown(Keys.F)
            && !keyboard.IsKeyDown(Keys.LeftControl) && !keyboard.IsKeyDown(Keys.RightControl))
        {
            Frame();
            moved = true;
        }

        _previousMouse = mouse;
        _previousKeyboard = keyboard;
        return new Front2dNavigationResult(moved, started, ended);
    }
}
