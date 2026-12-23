using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Rendering.Depth;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The resting overlay of the cutscene preview as the status line words it: its colour and how much of the view it covers.</summary>
public sealed class CutscenePreviewOverlayStatusTests
{
    [Fact]
    public void AnOverlayOverTheWholeView_GivesItsColourOnly()
    {
        var service = new ScreenEffectService();
        service.SetOverlay(0, 0, 0, 255, SpriteBlendMode.AlphaBlend);

        Assert.Equal(" Screen overlay rgba(0,0,0,255).", CutsceneAssetInspectorPanel.DescribeOverlay(service));
    }

    [Fact]
    public void AMaskThatRevealedTheWholeView_SaysNothingIsCovered()
    {
        var service = new ScreenEffectService();
        service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 1f, SpriteBlendMode.AlphaBlend, new ScreenTransitionMask(null, Rectangle.Empty), 1f, 0f, 0.15f, false);
        service.Update(2f);

        Assert.False(service.IsFading);
        Assert.Equal(
            " Screen overlay rgba(0,0,0,255) through a mask, coverage 0: nothing is covered.",
            CutsceneAssetInspectorPanel.DescribeOverlay(service));
    }

    [Fact]
    public void AMaskOrAWipeStoppedHalfway_GivesItsCoverage()
    {
        var masked = new ScreenEffectService();
        masked.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.AlphaBlend, new ScreenTransitionMask(null, Rectangle.Empty), 0f, 0.5f, 0.1f, false);
        Assert.Equal(" Screen overlay rgba(0,0,0,255) through a mask, coverage 0.5.", CutsceneAssetInspectorPanel.DescribeOverlay(masked));

        var wiped = new ScreenEffectService();
        wiped.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.AlphaBlend, ScreenWipeEdge.Top, 0f, 0.25f);
        Assert.Equal(" Screen overlay rgba(0,0,0,255) wiped from Top, coverage 0.25.", CutsceneAssetInspectorPanel.DescribeOverlay(wiped));
    }
}
