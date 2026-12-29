using System.Collections.Generic;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Input;

/// <summary>A file dropped from another program arrives while the window has no focus: its target is the element under
/// the pointer, so the pointer has to be where the drop happened.</summary>
public class WindowFileDropPointerTests
{
    private static MouseState State(int x, int y, int wheel = 0, bool left = false)
        => new(
            x,
            y,
            wheel,
            left ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released,
            ButtonState.Released,
            ButtonState.Released,
            ButtonState.Released);

    [Fact]
    public void FileDropWithoutFocus_PutsThePointerWhereItIs_WithoutButtonsOrWheel()
    {
        bool active = true;
        MouseState device = State(10, 20);
        var source = new MonoGameWindowInputSource(() => active) { ReadMouse = () => device };
        source.GetMouseState();
        source.GetMouseState();

        // In the other program: the pointer moved, the wheel turned, and the button of the drag is still seen down.
        active = false;
        device = State(400, 300, wheel: 240, left: true);
        source.QueueDroppedFiles(new[] { "picture.png" });

        MouseState dropFrame = source.GetMouseState();
        device = State(900, 900, wheel: 480);
        MouseState nextFrame = source.GetMouseState();

        Assert.Equal(State(400, 300), dropFrame);
        Assert.Equal(State(400, 300), nextFrame);
        var files = new List<string>();
        source.DrainDroppedFiles(files);
        Assert.Equal(new[] { "picture.png" }, files);
    }

    [Fact]
    public void NoFocusAndNoDrop_LeavesThePointerWhereItWas()
    {
        bool active = true;
        MouseState device = State(10, 20);
        var source = new MonoGameWindowInputSource(() => active) { ReadMouse = () => device };
        source.GetMouseState();
        source.GetMouseState();

        active = false;
        device = State(400, 300);
        source.QueueDroppedFiles(new string[0]);

        Assert.Equal(State(10, 20), source.GetMouseState());
    }
}
