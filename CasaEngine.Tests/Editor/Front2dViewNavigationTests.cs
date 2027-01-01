using CasaEngine.Editor.Runtime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

public sealed class Front2dViewNavigationTests
{
    private static MouseState Mouse(int x, int y, bool middle)
        => new(x, y, 0, ButtonState.Released, middle ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released);

    private static readonly KeyboardState NoKey = new();

    [Fact]
    public void AMiddleDrag_MovesThePictureWithThePointer()
    {
        var view = new EditorFront2dViewNavigation { PixelsPerWorldUnit = 2f };

        Assert.True(view.Update(Mouse(100, 100, true), NoKey, receivesInput: true, readsKeyboard: false).PanStarted);
        Assert.True(view.Update(Mouse(120, 90, true), NoKey, true, false).Moved);
        Assert.True(view.Update(Mouse(120, 90, false), NoKey, true, false).PanEnded);

        Assert.Equal(new Vector2(-10f, -5f), view.Offset);
        Assert.False(view.Update(Mouse(200, 200, false), NoKey, true, false).Moved);
    }

    [Fact]
    public void ADragStartedElsewhere_DoesNotMoveTheView()
    {
        var view = new EditorFront2dViewNavigation { PixelsPerWorldUnit = 1f };

        view.Update(Mouse(0, 0, true), NoKey, receivesInput: false, readsKeyboard: false);
        view.Update(Mouse(50, 50, true), NoKey, receivesInput: true, readsKeyboard: false);

        Assert.Equal(Vector2.Zero, view.Offset);
    }

    [Fact]
    public void F_FramesAgain_WhenTheViewReadsTheKeyboard_AndWithoutControl()
    {
        var view = new EditorFront2dViewNavigation { PixelsPerWorldUnit = 3f };
        var f = new KeyboardState(Keys.F);

        Assert.False(view.Update(Mouse(0, 0, false), f, true, readsKeyboard: false).Moved);
        view.Update(Mouse(0, 0, false), NoKey, true, true);
        Assert.False(view.Update(Mouse(0, 0, false), new KeyboardState(Keys.LeftControl, Keys.F), true, true).Moved);
        view.Update(Mouse(0, 0, false), NoKey, true, true);
        Assert.True(view.Update(Mouse(0, 0, false), f, true, true).Moved);

        Assert.Equal(0f, view.PixelsPerWorldUnit);
    }
}
