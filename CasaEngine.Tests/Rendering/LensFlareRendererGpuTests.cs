using CasaEngine.EditorServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0261 on a real device: what <see cref="LensFlareRendererComponent"/> draws on a black target, through the flush
/// of the legacy pipeline and the post-tone-curve flush of the linear one, and the states it gives back. The textures are
/// a white texel given by the test seam of the renderer. View of 64 x 64 pixels, camera at the origin looking down -Z,
/// field of view 90 degrees, near plane 1, far plane 1000: a flare of <c>Size</c> 0.25 has a reference size of 16 pixels.
/// The target has a depth buffer and the view is kept from one frame to the next, so the occlusion queries of ADR-0262 are
/// measured against the depth of a scene (quads drawn with depth, no colour) as the pipelines bind it. The linear flow is
/// the hook of <see cref="ISceneDepthQueryRenderer"/> then <see cref="IPostTonemapRenderer.FlushPostTonemap"/>.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class LensFlareRendererGpuTests
{
    private const int ViewSize = 64;

    private static readonly Guid WhiteId = Guid.Parse("0f1a0000-0000-4000-8000-000000000031");
    private static readonly Guid OtherWhiteId = Guid.Parse("0f1a0000-0000-4000-8000-000000000032");

    private sealed class Rig : IDisposable
    {
        private static readonly BlendState NoColor = new() { ColorWriteChannels = ColorWriteChannels.None };

        private readonly Texture2D _white;
        private readonly Effect _sceneEffect;
        private readonly Effect _queryEffect;
        private readonly VertexPositionColor[] _quad = new VertexPositionColor[6];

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
            View = new RenderView(Harness.World, null, null);

            // The debug primitive effect of the engine draws the occluders, and, for the renderer, the test squares.
            var content = GpuDeviceHost.Instance.Game.Content;
            _sceneEffect = content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName).Clone();
            _queryEffect = content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName).Clone();
            Renderer.QueryEffect = _queryEffect;
        }

        /// <summary>The view, kept from one frame to the next: the occlusion of a flare is measured per view.</summary>
        public RenderView View { get; }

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
        /// (with a depth buffer cleared to 1) whose view is <paramref name="view"/>, bound as <c>BackBufferSurface.Apply</c>
        /// binds it, and reads the target back. <paramref name="drawScene"/> draws the scene into the depth buffer first. With
        /// <paramref name="postTonemap"/> the flow is that of the linear pipeline (the hook of the queries, then the flush after
        /// the tone curve), otherwise that of the legacy one (the flush).
        /// </summary>
        public Color[] Render(Vector3 camera, Rectangle view, int targetWidth, int targetHeight, bool postTonemap = false, Action drawScene = null, ResolvedEnvironmentSettings environment = default)
        {
            using var target = new RenderTarget2D(Device, targetWidth, targetHeight, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var previousTargets = Device.GetRenderTargets();
            var previousViewport = Device.Viewport;
            try
            {
                Device.SetRenderTarget(target);
                Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Color.Black, 1f, 0);
                Device.Viewport = new Viewport(view);
                drawScene?.Invoke();

                var frame = new RenderFrame(
                    Matrix.CreateLookAt(camera, camera - Vector3.UnitZ, Vector3.Up),
                    Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, view.Width / (float)view.Height, 1f, 1000f),
                    camera,
                    view,
                    in environment,
                    null);
                Renderer.BeginView(View);
                if (postTonemap)
                {
                    Renderer.QuerySceneDepth(View, in frame);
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

        public Color[] Render(Vector3 camera, bool postTonemap = false, Action drawScene = null, ResolvedEnvironmentSettings environment = default)
            => Render(camera, new Rectangle(0, 0, ViewSize, ViewSize), ViewSize, ViewSize, postTonemap, drawScene, environment);

        /// <summary>
        /// Renders frames until the occlusion of <paramref name="flare"/> has its first result, and returns the pixels of that
        /// frame (the result is read before the drawing) and the state. Earlier frames draw nothing for the flare.
        /// </summary>
        public (Color[] Pixels, LensFlareOcclusionState State) Measure(LensFlareComponent flare, Vector3 camera, bool postTonemap = false, Action drawScene = null, ResolvedEnvironmentSettings environment = default)
        {
            for (var frame = 0; frame < 200; frame++)
            {
                var pixels = Render(camera, postTonemap, drawScene, environment);
                var state = Renderer.GetOcclusionState(flare, View);
                if (state != null && state.HasResult)
                {
                    return (pixels, state);
                }

                Thread.Sleep(5);
            }

            throw new TimeoutException("The occlusion query gave no result in 200 frames.");
        }

        /// <summary>
        /// Draws a quad of the scene into the depth buffer only: <paramref name="pixels"/> of the view of
        /// <see cref="ViewSize"/> x <see cref="ViewSize"/>, at the normalized depth <paramref name="depth"/>.
        /// </summary>
        public void DrawOccluder(Rectangle pixels, float depth)
        {
            float left = pixels.Left / (float)ViewSize * 2f - 1f;
            float right = pixels.Right / (float)ViewSize * 2f - 1f;
            float top = 1f - pixels.Top / (float)ViewSize * 2f;
            float bottom = 1f - pixels.Bottom / (float)ViewSize * 2f;
            _quad[0] = new VertexPositionColor(new Vector3(left, top, depth), Color.White);
            _quad[1] = new VertexPositionColor(new Vector3(right, top, depth), Color.White);
            _quad[2] = new VertexPositionColor(new Vector3(right, bottom, depth), Color.White);
            _quad[3] = new VertexPositionColor(new Vector3(left, top, depth), Color.White);
            _quad[4] = new VertexPositionColor(new Vector3(right, bottom, depth), Color.White);
            _quad[5] = new VertexPositionColor(new Vector3(left, bottom, depth), Color.White);
            _sceneEffect.Parameters["WorldViewProj"]?.SetValue(Matrix.Identity);

            Device.BlendState = NoColor;
            Device.DepthStencilState = DepthStencilState.Default;
            Device.RasterizerState = RasterizerState.CullNone;
            _sceneEffect.CurrentTechnique.Passes[0].Apply();
            Device.DrawUserPrimitives(PrimitiveType.TriangleList, _quad, 0, 2);
        }

        public void Dispose()
        {
            Renderer.Dispose();
            DisposeResources();
        }

        /// <summary>Disposes what the rig made but the renderer: for a test that disposes the renderer itself.</summary>
        public void DisposeResources()
        {
            _sceneEffect.Dispose();
            _queryEffect.Dispose();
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

    // ---- (7) the occlusion of ADR-0262 ----

    /// <summary>A query that never completes: it counts what the renderer does with it.</summary>
    // ---- the depth warp (ADR-0322) ----

    // Pivot 0, strength 0.05: a source 10 units ahead is drawn at half its height. The source at (0, 10, -10) sits on the top
    // edge of the view of a 90 degree field; warped, at (0, 5, -10), it sits a quarter of the view below it: the test square
    // goes from (24, 8) to (40, 24) instead of being clipped to the top rows.
    private static readonly ResolvedEnvironmentSettings WarpedEnvironment = new()
    {
        DepthWarpEnabled = true,
        DepthWarpPivotHeight = 0f,
        DepthWarpStrength = 0.05f,
    };

    private static readonly Rectangle WarpedSourceSquare = new(24, 8, 16, 16);

    [GpuFact]
    public void Occlusion_WithTheDepthWarp_TheSquareIsTestedAndTheFlareDrawnAtTheWarpedSource()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 10f, -10f));

            var (pixels, state) = rig.Measure(flare, Vector3.Zero, postTonemap, environment: WarpedEnvironment);

            Assert.Equal(1f, state.Measured);
            AssertSquare(pixels, ViewSize, WarpedSourceSquare, Color.White);
        });
    }

    [GpuFact]
    public void Occlusion_WithTheDepthWarp_SceneCoveringTheWarpedSourceHidesIt()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 10f, -10f));

            // The scene covers the square of the warped source, at a depth in front of it (0.9009).
            var (pixels, state) = rig.Measure(
                flare, Vector3.Zero, postTonemap, () => rig.DrawOccluder(WarpedSourceSquare, 0.5f), WarpedEnvironment);

            Assert.Equal(0f, state.Measured);
            Assert.All(pixels, pixel => Assert.Equal(Color.Black, pixel));
        });
    }

    [GpuFact]
    public void Occlusion_WithoutTheDepthWarp_TheSourceStaysWhereItIs()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 10f, -10f));

            // The same scene, the same source, a view without warp: the square is on the top edge, clipped to the view, and
            // the scene that covered the warped square does not touch it.
            var (pixels, state) = rig.Measure(
                flare, Vector3.Zero, postTonemap, () => rig.DrawOccluder(WarpedSourceSquare, 0.5f), default);

            Assert.Equal(1f, state.Measured);
            Assert.Equal(Color.Black, pixels[12 * ViewSize + 32]);
        });
    }

    private sealed class FakeQuery : IVisibilityQuery
    {
        public int BeginCount { get; private set; }

        public int EndCount { get; private set; }

        public bool Disposed { get; private set; }

        public bool IsComplete => false;

        public int PixelCount => 0;

        public void Begin() => BeginCount++;

        public void End() => EndCount++;

        public void Dispose() => Disposed = true;
    }

    /// <summary>A real query that counts how many times the renderer begins it.</summary>
    private sealed class CountingQuery : IVisibilityQuery
    {
        private readonly GpuVisibilityQuery _inner;

        public CountingQuery(GraphicsDevice device)
        {
            _inner = new GpuVisibilityQuery(device);
        }

        public int BeginCount { get; private set; }

        public bool IsComplete => _inner.IsComplete;

        public int PixelCount => _inner.PixelCount;

        public void Begin()
        {
            BeginCount++;
            _inner.Begin();
        }

        public void End() => _inner.End();

        public void Dispose() => _inner.Dispose();
    }

    // A sun 5000 units away, camera-relative, seen from a camera 5000 units to the right: with the camera added the source is
    // on the axis of the view (the centre); without it, it would be at the left edge of the view.
    private static readonly Vector3 SunCamera = new(5000f, 0f, 0f);

    private static readonly Rectangle CentreOfTheView = new(16, 16, 32, 32);

    // A state no renderer sets for itself: what the device must hold again after the occlusion queries.
    private static readonly DepthStencilState ProbeDepthState = new()
    {
        DepthBufferEnable = true,
        DepthBufferWriteEnable = false,
        DepthBufferFunction = CompareFunction.Always,
    };

    private static readonly Rectangle SourceSquare = new(24, 24, 16, 16);

    /// <summary>Runs <paramref name="body"/> in the flow of the legacy pipeline, then in that of the linear one.</summary>
    private static void InBothFlows(Action<Rig, bool> body)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            foreach (var postTonemap in new[] { false, true })
            {
                using var rig = new Rig();
                body(rig, postTonemap);
            }
        });
    }

    /// <summary>
    /// A flare of one white element at <paramref name="position"/> with the occlusion on and a test square of the size of the
    /// element (side 16, from (24, 24) when the source is on the centre of the view).
    /// </summary>
    private static LensFlareComponent AddOccludedFlare(Rig rig, Vector3 position, bool cameraRelative = false)
    {
        var flare = rig.AddFlare(position, Element(Color.White));
        flare.CameraRelative = cameraRelative;
        flare.Occlusion = true;
        flare.OcclusionSize = 1f;
        return flare;
    }

    [GpuFact]
    public void Occlusion_BeforeTheFirstResult_NothingIsDrawn_ThenAFreeSquareGivesOne()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));

            Assert.All(rig.Render(Vector3.Zero, postTonemap), pixel => Assert.Equal(Color.Black, pixel));
            Assert.Equal(1, rig.Renderer.OcclusionStateCount);

            var (pixels, state) = rig.Measure(flare, Vector3.Zero, postTonemap);

            Assert.Equal(1f, state.Measured);
            Assert.Equal(1f, state.Visibility);
            AssertSquare(pixels, ViewSize, SourceSquare, Color.White);
        });
    }

    [GpuFact]
    public void Occlusion_ASquareCoveredByTheScene_GivesZero_AndTheFlareIsNotDrawn()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));

            var (pixels, state) = rig.Measure(flare, Vector3.Zero, postTonemap, () => rig.DrawOccluder(new Rectangle(0, 0, ViewSize, ViewSize), 0.5f));

            Assert.Equal(0f, state.Measured);
            Assert.Equal(0f, state.Visibility);
            Assert.All(pixels, pixel => Assert.Equal(Color.Black, pixel));
        });
    }

    [GpuFact]
    public void Occlusion_ASquareHalfCovered_GivesAboutHalf_AndTheFlareIsDrawnWithThatShare()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));

            // The left half of the view is covered: the square, from x 24 to 40, is covered from 24 to 32.
            var (pixels, state) = rig.Measure(flare, Vector3.Zero, postTonemap, () => rig.DrawOccluder(new Rectangle(0, 0, 32, ViewSize), 0.5f));

            // Within a border pixel (a column of the 16 x 16 square is 1/16 of it).
            Assert.InRange(state.Measured, 0.5f - 1f / 16f, 0.5f + 1f / 16f);
            Assert.Equal(state.Measured, state.Visibility);
            AssertClose(Scaled(Color.White, (byte)(state.Visibility * 255f)), pixels[32 * ViewSize + 36], "the square, drawn with the share that is visible");
        });
    }

    [GpuFact]
    public void Occlusion_ASceneBehindTheSource_DoesNotHideIt()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));

            // The source is at the normalized depth 0.9009; the quad at 0.95 is behind it.
            var (pixels, state) = rig.Measure(flare, Vector3.Zero, postTonemap, () => rig.DrawOccluder(new Rectangle(0, 0, ViewSize, ViewSize), 0.95f));

            Assert.Equal(1f, state.Measured);
            AssertSquare(pixels, ViewSize, SourceSquare, Color.White);
        });
    }

    [GpuFact]
    public void Occlusion_ASunBeyondTheFarPlane_WithNothingInFront_IsVisibleAndDrawn()
    {
        InBothFlows((rig, postTonemap) =>
        {
            // 5000 units from a camera whose far plane is at 1000: the square is drawn at the depth 1, not clipped, and passes
            // where the depth is still that of the clear.
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -5000f), cameraRelative: true);

            var (pixels, state) = rig.Measure(flare, SunCamera, postTonemap);

            Assert.Equal(1f, state.Measured);
            Assert.Equal(1f, state.Visibility);
            AssertSquare(pixels, ViewSize, SourceSquare, Color.White);
        });
    }

    [GpuFact]
    public void Occlusion_ASunBeyondTheFarPlane_IsHiddenByGeometryJustBeforeTheFarPlane()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -5000f), cameraRelative: true);

            // The geometry covers the centre only: the square is hidden only if it is where the camera puts the sun (the centre).
            var (pixels, state) = rig.Measure(flare, SunCamera, postTonemap, () => rig.DrawOccluder(CentreOfTheView, 0.99999f));

            Assert.Equal(0f, state.Measured);
            Assert.All(pixels, pixel => Assert.Equal(Color.Black, pixel));
        });
    }

    [GpuFact]
    public void Occlusion_Off_DrawsTheFlareAsBefore_WithNoStateAndNoQuery()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = rig.AddFlare(new Vector3(0f, 0f, -10f), Element(Color.White));
            var fakes = new List<FakeQuery>();
            rig.Renderer.QueryFactory = () =>
            {
                var query = new FakeQuery();
                fakes.Add(query);
                return query;
            };
            Assert.False(flare.Occlusion);

            // The scene covers the source, and the flare is drawn at once all the same.
            var pixels = rig.Render(Vector3.Zero, postTonemap, () => rig.DrawOccluder(new Rectangle(0, 0, ViewSize, ViewSize), 0.5f));

            AssertSquare(pixels, ViewSize, SourceSquare, Color.White);
            Assert.Equal(0, rig.Renderer.OcclusionStateCount);
            Assert.Null(rig.Renderer.GetOcclusionState(flare, rig.View));
            Assert.Empty(fakes);
        });
    }

    [GpuFact]
    public void Occlusion_TheStatesOfTheDeviceAreGivenBack()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));
            var device = rig.Device;

            using var vertexBuffer = new VertexBuffer(device, typeof(VertexPositionColor), 3, BufferUsage.WriteOnly);
            using var indexBuffer = new IndexBuffer(device, IndexElementSize.SixteenBits, 3, BufferUsage.WriteOnly);

            void SetStates()
            {
                device.BlendState = BlendState.NonPremultiplied;
                device.DepthStencilState = ProbeDepthState;
                device.RasterizerState = RasterizerState.CullClockwise;
                device.SamplerStates[0] = SamplerState.PointWrap;
                device.SetVertexBuffer(vertexBuffer);
                device.Indices = indexBuffer;
            }

            void AssertStatesGivenBack()
            {
                Assert.Same(BlendState.NonPremultiplied, device.BlendState);
                Assert.Same(ProbeDepthState, device.DepthStencilState);
                Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
                Assert.Same(SamplerState.PointWrap, device.SamplerStates[0]);

                Assert.Same(vertexBuffer, GpuDeviceHost.BoundVertexBuffer(device));
                Assert.Same(indexBuffer, device.Indices);
            }

            // A first frame (the queries only) then the frame of the first result (queries and drawing).
            rig.Render(Vector3.Zero, postTonemap, SetStates);
            AssertStatesGivenBack();

            rig.Measure(flare, Vector3.Zero, postTonemap, SetStates);
            AssertStatesGivenBack();
        });
    }

    [GpuFact]
    public void Occlusion_PreservesTheEmptyVertexBindingsFromTheParticlePass()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));
            using var particles = new ParticleRendererComponent(GpuDeviceHost.Instance.Game);
            particles.Initialize();
            using var buffer = new VertexBuffer(rig.Device, typeof(VertexPositionColor), 3, BufferUsage.WriteOnly);

            var (_, state) = rig.Measure(flare, Vector3.Zero, postTonemap, () =>
            {
                rig.Device.SetVertexBuffer(buffer);
                particles.Flush(default);
                Assert.Null(GpuDeviceHost.BoundVertexBuffer(rig.Device));
            });
            Assert.Equal(1f, state.Visibility);
            Assert.Null(GpuDeviceHost.BoundVertexBuffer(rig.Device));
        });
    }

    [GpuFact]
    public void Occlusion_AQueryStillPending_IsNeverRestarted_AndTwoQueriesAreEverCreated()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var fakes = new List<FakeQuery>();
            rig.Renderer.QueryFactory = () =>
            {
                var query = new FakeQuery();
                fakes.Add(query);
                return query;
            };
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));

            for (var frame = 0; frame < 6; frame++)
            {
                Assert.All(rig.Render(Vector3.Zero, postTonemap: frame % 2 == 1), pixel => Assert.Equal(Color.Black, pixel));
            }

            Assert.Equal(2, fakes.Count);
            Assert.All(fakes, query => Assert.Equal(1, query.BeginCount));
            Assert.All(fakes, query => Assert.Equal(1, query.EndCount));
            Assert.False(rig.Renderer.GetOcclusionState(flare, rig.View)!.HasResult);
            Assert.Equal(2, rig.Renderer.GetOcclusionState(flare, rig.View)!.PendingCount);
        });
    }

    [GpuFact]
    public void Occlusion_OfAHiddenRenderGroup_IsNotMeasured()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            LensFlareComponent flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));
            flare.Owner.AddComponent(new RenderGroupComponent { Group = "sky" });
            RenderGroupSystem groups = rig.Harness.World.RuntimeSystems.RenderGroups;

            RenderGroupHideHandle hide = groups.Hide("sky");
            rig.Render(Vector3.Zero, postTonemap: true);
            Assert.Equal(0, rig.Renderer.OcclusionStateCount);

            groups.Show(hide);
            rig.Render(Vector3.Zero, postTonemap: true);
            Assert.Equal(1, rig.Renderer.OcclusionStateCount);
        });
    }

    [GpuFact]
    public void Occlusion_ASquareEntirelyOutsideTheView_IssuesNoQuery_AndKeepsTheLastVisibility()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var queries = new List<CountingQuery>();
            rig.Renderer.QueryFactory = () =>
            {
                var query = new CountingQuery(rig.Device);
                queries.Add(query);
                return query;
            };
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));
            var state = rig.Measure(flare, Vector3.Zero).State;
            Assert.Equal(1f, state.Visibility);
            var beginsBefore = queries.Sum(query => query.BeginCount);
            Assert.True(beginsBefore >= 1);

            // 100 units to the right at 10 units of depth: far outside a view whose half width is 10 units at that depth.
            flare.LocalPosition = new Vector3(100f, 0f, -10f);
            for (var frame = 0; frame < 8; frame++)
            {
                rig.Render(Vector3.Zero, postTonemap: frame % 2 == 1);
                Thread.Sleep(5);
            }

            Assert.Equal(beginsBefore, queries.Sum(query => query.BeginCount));
            Assert.Equal(1, rig.Renderer.OcclusionStateCount);
            Assert.Equal(1f, state.Measured);
            Assert.Equal(1f, state.Visibility);
        });
    }

    [GpuFact]
    public void Occlusion_SwitchedOffThenOn_WaitsForANewFirstResult_AndDoesNotReuseTheOldMeasure()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));
            Assert.Equal(1f, rig.Measure(flare, Vector3.Zero, postTonemap).State.Visibility);

            // Off: drawn as without the feature, the measure is dropped.
            flare.Occlusion = false;
            AssertSquare(rig.Render(Vector3.Zero, postTonemap), ViewSize, SourceSquare, Color.White);
            Assert.Equal(0, rig.Renderer.OcclusionStateCount);

            // On again while the scene now covers the source: the old measure (1) must not be drawn, nothing is before the
            // first new result.
            flare.Occlusion = true;
            var pixels = rig.Render(Vector3.Zero, postTonemap, () => rig.DrawOccluder(new Rectangle(0, 0, ViewSize, ViewSize), 0.5f));

            Assert.All(pixels, pixel => Assert.Equal(Color.Black, pixel));
            Assert.False(rig.Renderer.GetOcclusionState(flare, rig.View)!.HasResult);
        });
    }

    [GpuFact]
    public void Occlusion_ASourceBehindTheCamera_DrawsNothingAndIssuesNoQuery()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            AddOccludedFlare(rig, new Vector3(0f, 0f, 10f));

            for (var frame = 0; frame < 4; frame++)
            {
                Assert.All(rig.Render(Vector3.Zero, postTonemap: frame % 2 == 1), pixel => Assert.Equal(Color.Black, pixel));
            }

            Assert.Equal(0, rig.Renderer.OcclusionStateCount);
        });
    }

    [GpuFact]
    public void Occlusion_TheFadeIsAdvancedByTheUpdate_AtTheRateOfTheFlare()
    {
        InBothFlows((rig, postTonemap) =>
        {
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));
            var state = rig.Measure(flare, Vector3.Zero, postTonemap).State;
            Assert.Equal(1f, state.Visibility);

            // The scene now covers the source: the measure falls to zero, the visibility does not move before the update.
            Action cover = () => rig.DrawOccluder(new Rectangle(0, 0, ViewSize, ViewSize), 0.5f);
            for (var frame = 0; frame < 200 && state.Measured != 0f; frame++)
            {
                rig.Render(Vector3.Zero, postTonemap, cover);
                Thread.Sleep(5);
            }

            Assert.Equal(0f, state.Measured);
            Assert.Equal(1f, state.Visibility);

            rig.Renderer.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 60.0)));
            Assert.Equal(MathF.Exp(-6.3f / 60f), state.Visibility, 4);

            // A rate of zero follows the measure at once.
            flare.OcclusionFadeSpeed = 0f;
            rig.Renderer.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 60.0)));
            Assert.Equal(0f, state.Visibility);
        });
    }

    [GpuFact]
    public void Occlusion_TheStatesAreFreedWhenTheComponentLeaves()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var fakes = new List<FakeQuery>();
            rig.Renderer.QueryFactory = () =>
            {
                var query = new FakeQuery();
                fakes.Add(query);
                return query;
            };
            var flare = AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));
            rig.Render(Vector3.Zero);
            rig.Render(Vector3.Zero);
            Assert.Equal(1, rig.Renderer.OcclusionStateCount);
            Assert.Equal(2, fakes.Count);

            rig.Renderer.Unregister(flare);

            Assert.Equal(0, rig.Renderer.OcclusionStateCount);
            Assert.All(fakes, query => Assert.True(query.Disposed));
        });
    }

    [GpuFact]
    public void Occlusion_TheStatesAreFreedWhenTheRendererIsDisposed()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var rig = new Rig();
            try
            {
                var fakes = new List<FakeQuery>();
                rig.Renderer.QueryFactory = () =>
                {
                    var query = new FakeQuery();
                    fakes.Add(query);
                    return query;
                };
                AddOccludedFlare(rig, new Vector3(0f, 0f, -10f));
                rig.Render(Vector3.Zero);
                Assert.Equal(1, rig.Renderer.OcclusionStateCount);

                rig.Renderer.Dispose();

                Assert.Equal(0, rig.Renderer.OcclusionStateCount);
                Assert.NotEmpty(fakes);
                Assert.All(fakes, query => Assert.True(query.Disposed));
            }
            finally
            {
                rig.DisposeResources();
            }
        });
    }
}
