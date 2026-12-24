#nullable enable
using CasaEngine.Editor.ViewportHandles;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

public sealed class ViewportHandleRulesTests
{
    [Theory]
    [InlineData(true, false, false, false, true)]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, true, false, false, false)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, false, false, true, false)]
    public void HandlesAreAvailable_OnlyInTheViewThatEditsTheWorld(bool requested, bool playing, bool preview, bool piloting, bool expected)
        => Assert.Equal(expected, ViewportHandleRules.AreHandlesAvailable(requested, playing, preview, piloting));

    [Theory]
    [InlineData(Keys.LeftControl)]
    [InlineData(Keys.RightControl)]
    [InlineData(Keys.LeftShift)]
    [InlineData(Keys.RightShift)]
    [InlineData(Keys.LeftAlt)]
    [InlineData(Keys.RightAlt)]
    public void AModifier_KeepsTheClickForTheEntities(Keys key)
        => Assert.False(ViewportHandleRules.CanClickPickHandle(new KeyboardState(key)));

    [Fact]
    public void WithoutModifier_AClickPicksHandles()
        => Assert.True(ViewportHandleRules.CanClickPickHandle(new KeyboardState(Keys.W)));
}
