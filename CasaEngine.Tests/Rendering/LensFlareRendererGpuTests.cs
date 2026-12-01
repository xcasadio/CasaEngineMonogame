using CasaEngine.EditorServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0186 on a real device: what <see cref="LensFlareRendererComponent"/> draws on a black target, through the flush
/// of the legacy pipeline and the post-tone-curve flush of the linear one, and the states it gives back. The textures are
/// a white texel given by the test seam of the renderer. View of 64 x 64 pixels, camera at the origin looking down -Z,
/// field of view 90 degrees: a flare of <c>Size</c> 0.25 has a reference size of 16 pixels.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class LensFlareRendererGpuTests
{
    private const int ViewSize = 64;

    private static readonly Guid WhiteId = Guid.Parse("0f1a0000-0000-4000-8000-000000000031");
    private static readonly Guid OtherWhiteId = Guid.Parse("0f1a0000-0000-4000-8000-000000000032");

    private sealed class Rig : IDisposable
    {
        private readonly Texture2D _white;

        public Rig()
        {
            Device = GpuDeviceHost.Instance.GraphicsDevice;
            Harness = new WorldVideoHarness(null, Device);
            _white = new Texture2D(Device, 1, 1);
            _white.SetData(new[] { Color.White });
            Renderer = new LensFlareRendererComponent(Harness.Game)
            {
                TextureResolver = id => id == WhiteId || id == OtherWhiteId ? _white : null,
            };
        }

        public GraphicsDevice Device { get; }

        public WorldVideoHarness Harness { get; }

        public LensFlareRendererComponent Renderer { get; }

        public LensFlareComponent AddFlare(Vector3 position, params LensFlareElement[] elements)
        {
            var flare = new LensFlareComponent { LocalPosition = position };
            flare.Elements.AddRange(elements);
            EditorWorldEditingService.AddEntity(Harness.World, new Entity { Name = "Sun", RootComponent = flare });
            return flare;
        }

        /// <summary>
        /// Renders the registered flares into a black target of <paramref name="targetWidth"/> x <paramref name="targetHeight"/>
        /// whose view is <paramref name="view"/>, bound as <c>BackBufferSurface.Apply</c> binds it, and reads the target back.
        /// </summary>
        public Color[] Render(Vector3 camera, Rectangle view, int targetWidth, int targetHeight, bool postTonemap = false)
        {
            using var target = new RenderTarget2D(Device, targetWidth, targetHeight, false, SurfaceFormat.Color, DepthFormat.None);
            var previousTargets = Device.GetRenderTargets();
            var previousViewport = Device.Viewport;
            try
            {
                Device.SetRenderTarget(target);
                Device.Clear(Color.Black);
                Device.Viewport = new Viewport(view);

                var frame = new RenderFrame(
                    Matrix.CreateLookAt(camera, camera - Vector3.UnitZ, Vector3.Up),
                    Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, view.Width / (float)view.Height, 1f, 1000f),
                    camera,
                    view);
                Renderer.BeginView(new RenderView(Harness.World, null, null));
                if (postTonemap)
                {
                    Renderer.FlushPostTonemap(in frame);
                }
                else
                {
                    Renderer.Flush(in frame);
                }
            }
            finally
            {
                Device.SetRenderTargets(previousTargets);
                Device.Viewport = previousViewport;
            }

            var pixels = new Color[targetWidth * targetHeight];
            target.GetData(pixels);
            return pixels;
        }

        public Color[] Render(Vector3 camera, bool postTonemap = false)
            => Render(camera, new Rectangle(0, 0, ViewSize, ViewSize), ViewSize, ViewSize, postTonemap);

        public void Dispose()
        {
            Renderer.Dispose();
            _white.Dispose();
        }
    }

    private static LensFlareElement Element(Color color, float position = 1f, float scale = 1f, Guid? texture = null)
        => new() { TextureAssetId = texture ?? WhiteId, Position = position, Scale = scale, Color = color };

    private static void AssertClose(Color expected, Color actual, string what)
    {
        Assert.True(Math.Abs(expected.R - actual.R) <= 1 && Math.Abs(expected.G - actual.G) <= 1 && Math.Abs(expected.B - actual.B) <= 1,
            $"{what}: expected {expected}, read {actual}");
    }

    /// <summary>Every pixel inside <paramref name="square"/> is <paramref name="inside"/>, every other one is black.</summary>
    private static void AssertSquare(Color[] pixels, int width, Rectangle square, Color inside)
    {
        for (var y = 0; y < pixels.Length / width; y++)
        {
            for (var x = 0; x < width; x++)
            {
                Color expected = square.Contains(x, y) ? inside : Color.Black;
                AssertClose(expected, pixels[y * width + x], $"pixel ({x}, {y})");
            }
        }
    }

    private static Color Scaled(Color tint, byte alpha)
        => new((byte)(tint.R * alpha / 255f + 0.5f), (byte)(tint.G * alpha / 255f + 0.5f), (byte)(tint.B * alpha / 255f + 0.5f), (byte)255);

    // ---- (1) nothing registered ----

    [GpuFact]
    public void NothingRegistered_LeavesTheTargetAndTheStatesAlone()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var device = rig.Device;
            device.BlendState = BlendState.NonPremultiplied;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullClockwise;
            device.SamplerStates[0] = SamplerState.PointWrap;

            foreach (var postTonemap in new[] { false, true })
            {
                var pixels = rig.Render(Vector3.Zero, postTonemap);

                Assert.All(pixels, pixel => Assert.Equal(Color.Black, pixel));
                Assert.Same(BlendState.NonPremultiplied, device.BlendState);
                Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
                Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
                Assert.Same(SamplerState.PointWrap, device.SamplerStates[0]);
            }
        });
    }

    // ---- (2) one element, then two that add up ----

    [GpuFact]
    public void OneElement_PaintsItsSquare_TintTimesOpacity_AndNothingElse()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var tint = new Color((byte)200, (byte)100, (byte)50, (byte)128);
            rig.AddFlare(new Vector3(0f, 0f, -10f), Element(tint));

            foreach (var postTonemap in new[] { false, true })
            {
                // The source is on the centre (32, 32); side 16, from (24, 24).
                AssertSquare(rig.Render(Vector3.Zero, postTonemap), ViewSize, new Rectangle(24, 24, 16, 16), Scaled(tint, 128));
            }
        });
    }

    [GpuFact]
    public void TwoElementsOnTheSameSquare_AddUp()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            rig.AddFlare(
                new Vector3(0f, 0f, -10f),
                Element(new Color((byte)200, (byte)100, (byte)50, (byte)255)),
                Element(new Color((byte)20, (byte)30, (byte)40, (byte)255), texture: OtherWhiteId));

            AssertSquare(rig.Render(Vector3.Zero), ViewSize, new Rectangle(24, 24, 16, 16), new Color(220, 130, 90));
        });
    }

    // ---- (3) the states are given back ----

    [GpuFact]
    public void AfterTheDrawing_TheStatesAreTheObjectsSetBefore()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            rig.AddFlare(new Vector3(0f, 0f, -10f), Element(Color.White));
            var device = rig.Device;
            device.BlendState = BlendState.NonPremultiplied;
            device.DepthStencilState = DepthStencilState.DepthRead;
            device.RasterizerState = RasterizerState.CullClockwise;
            device.SamplerStates[0] = SamplerState.PointWrap;

            var pixels = rig.Render(Vector3.Zero, postTonemap: true);

            Assert.NotEqual(Color.Black, pixels[32 * ViewSize + 32]);
            Assert.Same(BlendState.NonPremultiplied, device.BlendState);
            Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
            Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
            Assert.Same(SamplerState.PointWrap, device.SamplerStates[0]);
        });
    }

    // ---- (4) relative to the camera ----

    [GpuFact]
    public void AFlareRelativeToTheCamera_FollowsTheCameraOfTheFrame()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var flare = rig.AddFlare(new Vector3(0f, 0f, -10f), Element(Color.White));
            flare.CameraRelative = true;

            // Camera at (50, 0, 0): camera plus offset is on the axis of view, at the centre; the offset taken as a position
            // would be 50 units to the left, out of a view 20 units wide at that depth.
            AssertSquare(rig.Render(new Vector3(50f, 0f, 0f)), ViewSize, new Rectangle(24, 24, 16, 16), Color.White);

            flare.CameraRelative = false;
            Assert.All(rig.Render(new Vector3(50f, 0f, 0f)), pixel => Assert.Equal(Color.Black, pixel));
        });
    }

    // ---- (5) behind the camera ----

    [GpuFact]
    public void ASourceBehindTheCamera_DrawsNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            rig.AddFlare(new Vector3(0f, 0f, 10f), Element(Color.White));

            Assert.All(rig.Render(Vector3.Zero), pixel => Assert.Equal(Color.Black, pixel));
        });
    }

    // ---- (6) a view away from the origin of the target ----

    [GpuFact]
    public void AViewAwayFromTheOrigin_DrawsAtTheOriginOfTheViewPlusTheRectangleOfTheLayout()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            rig.AddFlare(new Vector3(0f, 0f, -10f), Element(Color.White));

            var pixels = rig.Render(Vector3.Zero, new Rectangle(100, 50, ViewSize, ViewSize), 256, 128);

            // The layout gives (24, 24, 16, 16) in the view; the view starts at (100, 50).
            AssertSquare(pixels, 256, new Rectangle(124, 74, 16, 16), Color.White);
        });
    }
}
