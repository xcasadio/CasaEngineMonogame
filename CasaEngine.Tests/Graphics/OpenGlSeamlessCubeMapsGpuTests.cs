using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.UI.Backend;
using Xunit;

namespace CasaEngine.Tests.Graphics;

/// <summary>
/// ADR-0157: the engine turns on seamless cube map filtering in the OpenGL context of the device. Skipped where no device can be
/// created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class OpenGlSeamlessCubeMapsGpuTests
{
    [GpuFact]
    public void Enable_TurnsOnSeamlessCubeMapFiltering_InTheContextOfTheDevice()
    {
        bool enabled = GpuDeviceHost.Instance.Invoke(() =>
        {
            OpenGlSeamlessCubeMaps.Enable();
            return OpenGlSeamlessCubeMaps.IsEnabled();
        });

        Assert.True(enabled);
    }
}
