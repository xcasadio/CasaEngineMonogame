using CasaEngine.Framework.Rendering.ScreenTransitions;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenTransitions;

/// <summary>
/// The pixels of the screen transitions on a real device (ADR-0456). Each pixel of the kept image has its own colour, so a pixel tells where it comes from; the live view under it is grey.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ScreenTransitionGpuTests
{
    private const int Width = 64;
    private const int Height = 48;

    private static readonly Color Live = new(90, 90, 90, 255);
    private static readonly Color Backdrop = new(255, 255, 0, 255);

    private static readonly BlockTransition Gather = new()
    {
        Seconds = 1f, Columns = 8, Rows = 6, BackdropFrom = Backdrop, BackdropTo = Backdrop,
        Motion = new GatherMotion { MinSeconds = 1f, MaxSeconds = 1f },
    };

    [GpuFact]
    public void Blocks_ShowTheWholeImageFirst_ThenShrinkToTheCentre_ThenLeaveTheBackdrop()
    {
        var start = Draw(Gather, 0f);
        var middle = Draw(Gather, 0.5f);
        var end = Draw(Gather, 1f);

        AssertAll(start, ImageColor);

        // The first block, (0, 0) to (8, 8), shows its middle 4 x 4 pixels, cut and not scaled, half way to the centre.
        Assert.Equal(ImageColor(2, 2), At(middle, 16, 12));
        Assert.Equal(ImageColor(5, 5), At(middle, 19, 15));
        Assert.Equal(Backdrop, At(middle, 15, 12));
        Assert.Equal(Backdrop, At(middle, 0, 0));

        AssertAll(end, (_, _) => Backdrop);
    }

    [GpuFact]
    public void FallingBlocks_MoveDownWithoutChangingSize_AndUncoverTheBackdrop()
    {
        var fall = Gather with { Motion = new FallMotion { Gravity = 1f } };

        // Half of gravity times the square of the time: a quarter of the height.
        var pixels = Draw(fall, MathF.Sqrt(0.5f));

        AssertAll(pixels, (x, y) => y < 12 ? Backdrop : ImageColor(x, y - 12));
    }

    [GpuFact]
    public void ShrinkingBlocks_WaitForTheirTurn_AndUncoverTheBackdropAroundThem()
    {
        var shrink = Gather with { Seconds = 2f, StartDelaySeconds = 0.5f, Order = BlockOrder.AlternatingColumns, StartSpreadSeconds = 0.5f, Motion = new ShrinkMotion { Seconds = 1f } };

        AssertAll(Draw(shrink, 0.5f), ImageColor);

        // Half a second after the first departures: the bottom block of the first column is half as wide, the top one leaves now.
        var middle = Draw(shrink, 1f);
        Assert.Equal(ImageColor(2, 42), At(middle, 2, 42));
        Assert.Equal(ImageColor(5, 45), At(middle, 5, 45));
        Assert.Equal(Backdrop, At(middle, 1, 42));
        Assert.Equal(Backdrop, At(middle, 6, 45));
        Assert.Equal(ImageColor(0, 0), At(middle, 0, 0));
        Assert.Equal(Backdrop, At(middle, 8, 0));

        AssertAll(Draw(shrink, 2f), (_, _) => Backdrop);
    }

    [GpuFact]
    public void AStretchedImage_RepeatsTheRowOfTheFrontDownwards()
    {
        var stretch = new LineStretchTransition { Seconds = 2f, Lines = Height, StretchSeconds = 1f };

        AssertAll(Draw(stretch, 0f), ImageColor);
        AssertAll(Draw(stretch, 0.5f), (x, y) => ImageColor(x, Math.Min(y, 24)));
        AssertAll(Draw(stretch, 1f), (x, _) => ImageColor(x, 0));
        AssertAll(Draw(stretch, 2f), (x, _) => ImageColor(x, 0));
        AssertAll(Draw(stretch, 0.5f, withImage: false), (_, _) => Live);
    }

    [GpuFact]
    public void ATrail_IsBetweenTheImageAndTheBackdrop_AndDisappears()
    {
        var gather = Gather with { Seconds = 2f, Motion = new GatherMotion { MinSeconds = 0.2f, MaxSeconds = 0.2f }, BackdropFrom = Color.White, BackdropTo = Color.White };
        var trail = gather with { TrailSeconds = 0.6f };

        // All blocks are gone: without a trail only the backdrop is left. The corner was left at the start.
        Assert.Equal(Color.White, At(Draw(gather, 0.3f), 1, 1));
        var mark = At(Draw(trail, 0.3f), 1, 1);
        Assert.InRange(mark.R, (byte)(ImageColor(1, 1).R + 60), (byte)250);
        AssertAll(Draw(trail, 1.4f), (_, _) => Color.White, 12);
    }

    [GpuFact]
    public void ShakenLines_ShiftWholeLinesSideways_AndLeaveNoGap()
    {
        var lines = new LineShakeTransition { Seconds = 1f, Lines = Height, MaxShift = 0.25f, ShakesPerSecond = 10f };
        var pixels = Draw(lines, 1f);
        var shifted = 0;
        for (var y = 0; y < Height; y++)
        {
            var shift = ScreenTransitionGeometry.GetLineShift(lines, 3, y, 1f, Width);
            shifted += shift != 0 ? 1 : 0;
            for (var x = 0; x < Width; x++)
            {
                var from = x - shift;
                Assert.Equal(ImageColor(from is >= 0 and < Width ? from : x, y), At(pixels, x, y));
            }
        }

        Assert.True(shifted > Height / 2);
    }

    [GpuFact]
    public void AWindow_ShowsTheLiveViewInsideOnly()
    {
        var opening = new WindowTransition { Seconds = 1f, FromSize = 0f, ToSize = 1f, BackdropFrom = Backdrop, BackdropTo = Backdrop };

        AssertAll(Draw(opening, 0f, withImage: false), (_, _) => Backdrop);
        AssertAll(Draw(opening, 0.5f, withImage: false), (x, y) => x is >= 16 and < 48 && y is >= 12 and < 36 ? Live : Backdrop);
        AssertAll(Draw(opening, 1f, withImage: false), (_, _) => Live);
    }

    [GpuFact]
    public void WithoutAKeptImage_TheLiveViewStays_ThenTheBackdropAtTheEnd()
    {
        AssertAll(Draw(Gather, 0.5f, withImage: false), (_, _) => Live);
        AssertAll(Draw(Gather, 1f, withImage: false), (_, _) => Backdrop);
    }

    [GpuFact]
    public void DrawingATransition_AllocatesNothing_OnceWarm()
    {
        var trail = Gather with { TrailSeconds = 0.6f };
        var shake = new LineShakeTransition { Seconds = 1f, Lines = Height, MaxShift = 0.25f, ShakesPerSecond = 10f };
        var window = new WindowTransition { Seconds = 1f, FromSize = 0f, ToSize = 1f, BackdropFrom = Backdrop, BackdropTo = Backdrop };
        var shrink = Gather with { Order = BlockOrder.AlternatingColumns, Motion = new ShrinkMotion { Seconds = 1f } };
        var stretch = new LineStretchTransition { Seconds = 1f, Lines = Height };
        long allocated = -1;
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var spriteBatch = new SpriteBatch(device);
            using var pixel = new Texture2D(device, 1, 1);
            pixel.SetData(new[] { Color.White });
            using var image = new Texture2D(device, Width, Height);
            using var target = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color, DepthFormat.None);
            var previousTargets = device.GetRenderTargets();
            device.SetRenderTarget(target);
            void Frame()
            {
                ScreenTransitionRenderer.Draw(spriteBatch, image, pixel, trail, 0.3f, 3, Width, Height);
                ScreenTransitionRenderer.Draw(spriteBatch, image, pixel, shake, 0.5f, 3, Width, Height);
                ScreenTransitionRenderer.Draw(spriteBatch, image, pixel, window, 0.5f, 3, Width, Height);
                ScreenTransitionRenderer.Draw(spriteBatch, image, pixel, shrink, 0.5f, 3, Width, Height);
                ScreenTransitionRenderer.Draw(spriteBatch, image, pixel, stretch, 0.5f, 3, Width, Height);
            }

            for (var i = 0; i < 100; i++)
            {
                Frame();
            }

            var before = AllocationWindow.Start();
            for (var i = 0; i < 100; i++)
            {
                Frame();
            }

            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            device.SetRenderTargets(previousTargets);
        });

        Assert.Equal(0, allocated);
    }

    private static Color ImageColor(int x, int y) => new((byte)(x * 2), (byte)(y * 2), (byte)200, (byte)255);

    private static Color At(Color[] pixels, int x, int y) => pixels[(y * Width) + x];

    private static void AssertAll(Color[] pixels, Func<int, int, Color> expected, int tolerance = 0)
    {
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var (read, wanted) = (At(pixels, x, y), expected(x, y));
                Assert.True(Math.Abs(read.R - wanted.R) <= tolerance && Math.Abs(read.G - wanted.G) <= tolerance && Math.Abs(read.B - wanted.B) <= tolerance,
                    $"({x}, {y}): {read} instead of {wanted}");
            }
        }
    }

    // Also checks that the states of the device come back.
    private static Color[] Draw(ScreenTransition transition, float elapsedSeconds, bool withImage = true)
    {
        var pixels = new Color[Width * Height];
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var spriteBatch = new SpriteBatch(device);
            using var pixel = new Texture2D(device, 1, 1);
            pixel.SetData(new[] { Color.White });
            using var image = new Texture2D(device, Width, Height);
            image.SetData(Enumerable.Range(0, Width * Height).Select(index => ImageColor(index % Width, index / Width)).ToArray());

            using var target = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color, DepthFormat.None);
            var previousTargets = device.GetRenderTargets();
            device.SetRenderTarget(target);
            device.Clear(Live);
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullClockwise;
            device.SamplerStates[0] = SamplerState.LinearWrap;

            ScreenTransitionRenderer.Draw(spriteBatch, withImage ? image : null, pixel, transition, elapsedSeconds, 3, Width, Height);

            Assert.Same(BlendState.Additive, device.BlendState);
            Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
            Assert.Same(SamplerState.LinearWrap, device.SamplerStates[0]);

            device.SetRenderTargets(previousTargets);
            target.GetData(pixels);
        });

        return pixels;
    }
}
