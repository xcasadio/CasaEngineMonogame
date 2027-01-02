using CasaEngine.Framework.Application;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Application;

[Trait("Category", "Graphics")]
public sealed class DefaultTextureTests
{
    [GpuFact]
    public void EveryLevelTheReplacementTextureDeclares_IsOrange()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var texture = CasaEngineGame.CreateDefaultImage(GpuDeviceHost.Instance.GraphicsDevice);
            for (var level = 0; level < texture.LevelCount; level++)
            {
                var side = Math.Max(1, texture.Width >> level);
                var pixels = new Color[side * side];
                texture.GetData(level, null, pixels, 0, pixels.Length);
                Assert.All(pixels, pixel => Assert.Equal(Color.Orange, pixel));
            }

            return true;
        });
    }
}
