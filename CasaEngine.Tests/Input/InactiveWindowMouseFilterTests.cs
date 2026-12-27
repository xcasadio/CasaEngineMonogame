using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Input;

public class InactiveWindowMouseFilterTests
{
    private static MouseState State(int x, int y, int wheel = 0, bool left = false, bool right = false, int horizontalWheel = 0)
        => new(
            x,
            y,
            wheel,
            left ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released,
            right ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released,
            ButtonState.Released,
            horizontalWheel);

    [Fact]
    public void ActiveWindow_PassesTheStateThrough_EvenOutsideTheWindow()
    {
        var filter = new InactiveWindowMouseFilter();
        filter.Apply(State(10, 10), isWindowActive: true);

        // A drag that leaves the window keeps the focus: it goes on.
        MouseState dragged = filter.Apply(State(-40, 900, wheel: 120, left: true), isWindowActive: true);

        Assert.Equal(State(-40, 900, wheel: 120, left: true), dragged);
    }

    [Fact]
    public void InactiveWindow_IgnoresButtonsMovesAndWheelOfOtherWindows()
    {
        var filter = new InactiveWindowMouseFilter();
        filter.Apply(State(10, 20), isWindowActive: true);
        filter.Apply(State(10, 20, wheel: 120, horizontalWheel: 40), isWindowActive: true);

        MouseState other = filter.Apply(State(500, 600, wheel: 960, right: true, horizontalWheel: 400), isWindowActive: false);

        Assert.Equal(State(10, 20, wheel: 120, horizontalWheel: 40), other);
    }

    [Fact]
    public void LosingFocusDuringAGesture_ReleasesTheButtonWhereItWas()
    {
        var filter = new InactiveWindowMouseFilter();
        filter.Apply(State(10, 20), isWindowActive: true);
        filter.Apply(State(30, 40, left: true), isWindowActive: true);

        MouseState lost = filter.Apply(State(700, 700, left: true), isWindowActive: false);

        Assert.Equal(State(30, 40), lost);
    }

    [Fact]
    public void FocusBack_MovesThePointerBeforeAnyPress_AndForgetsTheWheelTurnedMeanwhile()
    {
        var filter = new InactiveWindowMouseFilter();
        filter.Apply(State(10, 20), isWindowActive: true);
        filter.Apply(State(10, 20, wheel: 120), isWindowActive: true);
        filter.Apply(State(500, 500, wheel: 600), isWindowActive: false);

        // The click that gives the focus back: one read places the pointer, the next one presses there, so no gesture
        // sees the jump.
        MouseState first = filter.Apply(State(300, 300, wheel: 840, right: true), isWindowActive: true);
        MouseState second = filter.Apply(State(300, 300, wheel: 840, right: true), isWindowActive: true);
        MouseState turned = filter.Apply(State(300, 300, wheel: 960), isWindowActive: true);

        Assert.Equal(State(300, 300, wheel: 120), first);
        Assert.Equal(State(300, 300, wheel: 120, right: true), second);
        Assert.Equal(State(300, 300, wheel: 240), turned);
    }

    [Fact]
    public void WindowThatNeverHadTheFocus_HasItsPointerOutside()
    {
        var filter = new InactiveWindowMouseFilter();

        MouseState state = filter.Apply(State(5, 5, wheel: 120, left: true), isWindowActive: false);

        Assert.Equal(State(-1, -1), state);
    }
}
