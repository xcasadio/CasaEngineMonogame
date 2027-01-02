using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The blend table of the MGUI drawing code the engine draws with, which throws on a value it lacks.</summary>
public class MguiBlendStateTableTests
{
    [Fact]
    public void EveryBlendType_HasAnEntry()
    {
        foreach (var blendType in Enum.GetValues<BlendType>())
        {
            Assert.NotNull(MonoGameRenderInterop.GetBlendState(DrawSettings.Default with { BlendType = blendType }));
        }
    }

    /// <summary>The same formula as a subtractive sprite: BlendFunction.Subtract would compute source - destination.</summary>
    [Fact]
    public void Subtractive_TakesTheSourceFromTheDestination_AndKeepsTheDestinationAlpha()
    {
        var state = MonoGameRenderInterop.GetBlendState(DrawSettings.Default with { BlendType = BlendType.Subtractive });

        Assert.Equal(BlendFunction.ReverseSubtract, state.ColorBlendFunction);
        Assert.Equal(Blend.One, state.ColorSourceBlend);
        Assert.Equal(Blend.One, state.ColorDestinationBlend);
        Assert.Equal(BlendFunction.Add, state.AlphaBlendFunction);
        Assert.Equal(Blend.Zero, state.AlphaSourceBlend);
        Assert.Equal(Blend.One, state.AlphaDestinationBlend);
    }
}
