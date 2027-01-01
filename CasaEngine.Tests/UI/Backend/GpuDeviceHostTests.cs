using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.UI.Backend;

/// <summary>What a work item of the shared device finds, whatever ran before it.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GpuDeviceHostTests
{
    [GpuFact]
    public void AWorkItem_DoesNotInheritTheScissorTestAnotherOneLeftOn()
    {
        using var scissored = new RasterizerState { ScissorTestEnable = true };
        GpuDeviceHost.Instance.Invoke(() => GpuDeviceHost.Instance.GraphicsDevice.RasterizerState = scissored);

        GpuDeviceHost.Instance.Invoke(() => Assert.False(GpuDeviceHost.Instance.GraphicsDevice.RasterizerState.ScissorTestEnable));
    }
}
