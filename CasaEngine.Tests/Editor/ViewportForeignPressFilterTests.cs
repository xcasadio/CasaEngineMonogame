using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Scene.Cameras;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

public class ViewportForeignPressFilterTests
{
    private static MouseState Mouse(bool left = false, bool right = false, bool middle = false)
    {
        return new MouseState(
            0,
            0,
            0,
            left ? ButtonState.Pressed : ButtonState.Released,
            middle ? ButtonState.Pressed : ButtonState.Released,
            right ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released,
            ButtonState.Released);
    }

    [Fact]
    public void RightPressedOutsideTheView_StaysForeignOnceThePointerEntersTheView()
    {
        var filter = new ViewportForeignPressFilter();

        filter.Update(Mouse(), pressBelongsToView: false);
        filter.Update(Mouse(right: true), pressBelongsToView: false);
        filter.Update(Mouse(right: true), pressBelongsToView: true);

        Assert.True(filter.HasForeignPress);
        Assert.Equal(ViewportMouseButtons.Right, filter.ForeignButtons);
    }

    [Fact]
    public void MiddlePressedOutsideTheView_IsForgottenOnRelease()
    {
        var filter = new ViewportForeignPressFilter();

        filter.Update(Mouse(middle: true), pressBelongsToView: false);
        filter.Update(Mouse(middle: true), pressBelongsToView: true);
        filter.Update(Mouse(), pressBelongsToView: true);

        Assert.False(filter.HasForeignPress);
    }

    [Fact]
    public void PressInsideTheView_IsNotForeign_EvenWhenThePointerLeavesTheView()
    {
        var filter = new ViewportForeignPressFilter();

        filter.Update(Mouse(), pressBelongsToView: true);
        filter.Update(Mouse(right: true), pressBelongsToView: true);
        filter.Update(Mouse(right: true), pressBelongsToView: false);

        Assert.False(filter.HasForeignPress);
    }

    [Fact]
    public void ButtonPressedInTheView_WhileAForeignOneIsHeld_DoesNotClearTheForeignOne()
    {
        var filter = new ViewportForeignPressFilter();

        filter.Update(Mouse(right: true), pressBelongsToView: false);
        filter.Update(Mouse(left: true, right: true), pressBelongsToView: true);

        Assert.Equal(ViewportMouseButtons.Right, filter.ForeignButtons);

        filter.Update(Mouse(left: true), pressBelongsToView: true);

        Assert.False(filter.HasForeignPress);
    }

    [Fact]
    public void HeldButton_IsNotNewlyPressedOnTheNextFrame()
    {
        var filter = new ViewportForeignPressFilter();

        filter.Update(Mouse(right: true), pressBelongsToView: true);
        filter.Update(Mouse(right: true), pressBelongsToView: false);
        filter.Update(Mouse(right: true), pressBelongsToView: true);

        Assert.False(filter.HasForeignPress);
    }
}
