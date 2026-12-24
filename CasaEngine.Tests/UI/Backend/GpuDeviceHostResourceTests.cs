using System.Runtime.InteropServices;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.UI.Backend;

/// <summary>
/// Regression test of the incident of 2026-12-23 (docs/audits/testhost-user-object-exhaustion.md): once the GPU test thread
/// owns its SDL window, the USER objects of the test process must stay bounded. <see cref="GpuDeviceHost"/> has two
/// barriers: it turns SDL's raw-input joystick driver off, and its thread processes the events of the window. With both
/// off the objects grow by about 1 300 per second on a machine with a HID game device; with the driver on, they still
/// grow while a work item keeps the thread busy.<para/>
/// Limits: on a machine without any HID game device nothing leaks, so these tests pass whatever the host does; and with
/// the driver off they do not show whether the event pump still runs: <see cref="GpuDeviceHostWindowTests"/> does.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class GpuDeviceHostResourceTests
{
    private const uint UserObjects = 1;
    private const int WindowMilliseconds = 1000;
    private const int MaximumGrowth = 200;

    private readonly ITestOutputHelper _output;

    public GpuDeviceHostResourceTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [GpuFact]
    public void IdleGpuThread_DoesNotGrowTheUserObjectsOfTheProcess()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        AssertBoundedGrowth("while the GPU test thread was idle", () => Thread.Sleep(WindowMilliseconds));
    }

    [GpuFact]
    public void BusyGpuThread_DoesNotGrowTheUserObjectsOfTheProcess()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        // A work item that keeps the thread away from its event pump, like a long rendering test does.
        AssertBoundedGrowth("while one work item kept the GPU test thread busy", () => GpuDeviceHost.Instance.Invoke(() => Thread.Sleep(WindowMilliseconds)));
    }

    private void AssertBoundedGrowth(string situation, Action window)
    {
        // Makes sure the device, hence the window, exists before the first reading.
        GpuDeviceHost.Instance.Invoke(() => Assert.NotNull(GpuDeviceHost.Instance.GraphicsDevice));

        // The pseudo-handle of kernel32 never closes; Process.Handle closes when its Process object is collected.
        IntPtr process = GetCurrentProcess();
        uint before = GetGuiResources(process, UserObjects);
        window();
        uint after = GetGuiResources(process, UserObjects);

        _output.WriteLine($"USER objects: {before} before, {after} after {WindowMilliseconds} ms {situation}");
        Assert.True((long)after - before < MaximumGrowth,
            $"The USER objects of the test process grew from {before} to {after} in {WindowMilliseconds} ms {situation} (docs/audits/testhost-user-object-exhaustion.md).");
    }

    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr process, uint flags);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
}
