using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Measures the rasterizer depth bias of MonoGame on the backend of the tests (ADR-0329, plan T3.2), with
/// <see cref="RasterizerDepthBiasProbe"/>. The tests check what holds on every backend measured: the sign of both terms, an
/// offset proportional to <see cref="RasterizerState.DepthBias"/>, a slope term equal to <c>SlopeScaleDepthBias x m</c>, and a
/// state created once that can be bound again and again but not modified once bound. The size of one unit of
/// <see cref="RasterizerState.DepthBias"/> is written to the test output: it differs between the backends and the depth
/// formats (see the plan), so it is reported, not asserted.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class RasterizerDepthBiasGpuTests
{
    // The probe spans three times the bias, so that a unit up to three times the bias is still measured.
    private const float RangeInBias = 3.0f;

    private readonly ITestOutputHelper _output;

    public RasterizerDepthBiasGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [GpuFact]
    public void ANegativeBiasBringsTheStripCloser_AndAPositiveOnePushesItBack()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            var none = CreateState(0.0f, 0.0f);
            var away = CreateState(4e-3f, 0.0f);
            var closer = CreateState(-4e-3f, 0.0f);

            int coplanar = RasterizerDepthBiasProbe.CountWinningColumns(device, DepthFormat.Depth24Stencil8, none, 1e-3f, 0.0f);
            int pushedBack = RasterizerDepthBiasProbe.CountWinningColumns(device, DepthFormat.Depth24Stencil8, away, 1e-3f, 0.0f);
            int broughtCloser = RasterizerDepthBiasProbe.CountWinningColumns(device, DepthFormat.Depth24Stencil8, closer, 1e-3f, 0.0f);

            _output.WriteLine($"Winning columns: no bias {coplanar}, +4e-3 {pushedBack}, -4e-3 {broughtCloser} (step 1e-3).");
            // Without bias the coplanar strip wins the less-or-equal test, and only it.
            Assert.Equal(1, coplanar);
            Assert.Equal(0, pushedBack);
            Assert.True(broughtCloser > 1, $"A negative bias did not bring the strip closer ({broughtCloser} winning columns).");
        });
    }

    [GpuFact]
    public void TheConstantOffsetIsProportionalToTheBias_AndItsUnitIsReported()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            foreach (DepthFormat format in new[] { DepthFormat.Depth24Stencil8, DepthFormat.Depth24, DepthFormat.Depth16 })
            {
                // Depth16 resolves about 1.5e-5 in window depth: its smallest bias keeps a step well above that.
                float[] biases = format == DepthFormat.Depth16 ? new[] { -4e-3f, -1e-3f } : new[] { -4e-3f, -1e-3f, -1e-5f };
                int first = -1;
                foreach (float bias in biases)
                {
                    float step = -bias * RangeInBias / RasterizerDepthBiasProbe.Columns;
                    int winning = RasterizerDepthBiasProbe.CountWinningColumns(device, format, CreateState(bias, 0.0f), step, 0.0f);
                    // Column c is pushed back by c x step: the last winning column is within the offset, the next one beyond it.
                    float low = RasterizerDepthBiasProbe.OffsetOf(winning - 1, step);
                    float high = RasterizerDepthBiasProbe.OffsetOf(winning, step);
                    _output.WriteLine(
                        $"{format}: DepthBias {bias:G3}, {winning} winning columns of {step:G3}: offset in [{low:G4}, {high:G4}) of window depth, "
                        + $"[{low / -bias:F3}, {high / -bias:F3}) per unit of DepthBias.");

                    Assert.True(winning > 1 && winning < RasterizerDepthBiasProbe.Columns,
                        $"{format}: the offset of DepthBias {bias} is outside the probe ({winning} columns).");
                    if (first < 0)
                    {
                        first = winning;
                    }
                    else
                    {
                        Assert.InRange(winning, first - 1, first + 1);
                    }
                }
            }
        });
    }

    [GpuFact]
    public void TheSlopeTermIsTheSlopeScaleTimesTheDepthSlope_AndIgnoresAFlatPlane()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            const float planeSlope = 0.2f;
            const float depthSlopePerPixel = planeSlope / RasterizerDepthBiasProbe.Columns;
            const float step = depthSlopePerPixel / 32.0f;

            int flat = RasterizerDepthBiasProbe.CountWinningColumns(device, DepthFormat.Depth24Stencil8, CreateState(0.0f, -1.0f), step, 0.0f);
            Assert.Equal(1, flat);

            foreach (float plane in new[] { planeSlope, -planeSlope })
            {
                foreach (float slopeScale in new[] { -1.0f, -0.5f })
                {
                    int winning = RasterizerDepthBiasProbe.CountWinningColumns(
                        device, DepthFormat.Depth24Stencil8, CreateState(0.0f, slopeScale), step, plane);
                    float ratio = RasterizerDepthBiasProbe.OffsetOf(winning, step) / (-slopeScale * depthSlopePerPixel);
                    _output.WriteLine($"Plane slope {plane}, SlopeScaleDepthBias {slopeScale}: {winning} winning columns, offset / (scale x m) = {ratio:F3}.");
                    Assert.InRange(ratio, 0.95f, 1.15f);
                }
            }
        });
    }

    [GpuFact]
    public void AStateCreatedOnce_GivesTheSameOffsetEachTimeItIsBound_AndCannotBeModifiedOnceBound()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            var state = CreateState(-1e-3f, 0.0f);
            const float step = 1e-3f * RangeInBias / RasterizerDepthBiasProbe.Columns;

            int first = RasterizerDepthBiasProbe.CountWinningColumns(device, DepthFormat.Depth24Stencil8, state, step, 0.0f);
            int afterPreset = RasterizerDepthBiasProbe.CountWinningColumns(device, DepthFormat.Depth24Stencil8, CreateState(0.0f, 0.0f), step, 0.0f);
            int again = RasterizerDepthBiasProbe.CountWinningColumns(device, DepthFormat.Depth24Stencil8, state, step, 0.0f);

            Assert.Equal(first, again);
            Assert.Equal(1, afterPreset);
            Assert.Throws<InvalidOperationException>(() => state.DepthBias = 0.0f);
        });
    }

    private static RasterizerState CreateState(float depthBias, float slopeScaleDepthBias)
        => new() { CullMode = CullMode.None, DepthBias = depthBias, SlopeScaleDepthBias = slopeScaleDepthBias };
}
