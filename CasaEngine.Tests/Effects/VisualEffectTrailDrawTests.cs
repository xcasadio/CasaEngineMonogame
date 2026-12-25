using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>
/// The quads of a trail element (ADR-0380): corners, texture coordinates and colours of a segment, sorted with the particles, and
/// drawn by the particle renderer next to its billboards on a real device.
/// </summary>
public sealed class VisualEffectTrailDrawTests
{
    private static readonly Vector3 Up = new(0f, 0f, 1f);

    // Three samples one quarter of a second apart, the most recent at 0.5 s: two segments, of ages 0 to 0.25 and 0.25 to 0.5.
    private static EffectTrailSamples ThreeSamples(double lifetime = 1.0)
    {
        var samples = new EffectTrailSamples(4, lifetime);
        samples.Add(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f) + Up, 0.0);
        samples.Add(new Vector3(1f, 0f, 0f), new Vector3(1f, 0f, 0f) + Up, 0.25);
        samples.Add(new Vector3(2f, 0f, 0f), new Vector3(2f, 0f, 0f) + Up, 0.5);
        return samples;
    }

    private static VisualEffectTrailElement Trail(VisualEffectTrailTextureMode mode = VisualEffectTrailTextureMode.Stretch)
        => new() { Tip = Up, SegmentLifetimeSeconds = 1.0, TextureMode = mode, UvRect = new VisualEffectUvRect(0.1f, 0.2f, 0.9f, 0.8f) };

    private static ParticleExplicitQuad Quad(VisualEffectTrailElement trail, EffectTrailSamples samples, int segment,
        Vector3? color = null, float opacity = 1f)
    {
        var quad = new ParticleExplicitQuad();
        EffectTrailComponent.BuildQuad(trail, samples, samples.Logic, segment, 0.5, color ?? Vector3.One, opacity, ref quad);
        return quad;
    }

    private static void AssertNear(Vector2 expected, Vector2 actual)
        => Assert.True(Vector2.Distance(expected, actual) <= 1e-5f, $"Expected {expected}, got {actual}.");

    [Fact]
    public void TheCornersOfASegment_AreItsTwoSamples_TheMostRecentFirst()
    {
        ParticleExplicitQuad quad = Quad(Trail(), ThreeSamples(), 0);

        Assert.Equal(new Vector3(2f, 0f, 0f), quad.Position0);
        Assert.Equal(new Vector3(1f, 0f, 0f), quad.Position1);
        Assert.Equal(new Vector3(1f, 0f, 1f), quad.Position2);
        Assert.Equal(new Vector3(2f, 0f, 1f), quad.Position3);
    }

    [Fact]
    public void Stretch_SpreadsTheRectangleAlongTheRibbonByTheAgeOfEachSample()
    {
        EffectTrailSamples samples = ThreeSamples();
        ParticleExplicitQuad newer = Quad(Trail(), samples, 0);
        ParticleExplicitQuad older = Quad(Trail(), samples, 1);

        // u0 at age 0, u1 at the lifetime: 0.1 + 0.8 * age; v0 at the base, v1 at the tip.
        AssertNear(new Vector2(0.1f, 0.2f), newer.TextureCoordinate0);
        AssertNear(new Vector2(0.3f, 0.2f), newer.TextureCoordinate1);
        AssertNear(new Vector2(0.3f, 0.8f), newer.TextureCoordinate2);
        AssertNear(new Vector2(0.1f, 0.8f), newer.TextureCoordinate3);
        AssertNear(new Vector2(0.3f, 0.2f), older.TextureCoordinate0);
        AssertNear(new Vector2(0.5f, 0.2f), older.TextureCoordinate1);
        AssertNear(new Vector2(0.5f, 0.8f), older.TextureCoordinate2);
        AssertNear(new Vector2(0.3f, 0.8f), older.TextureCoordinate3);
    }

    [Fact]
    public void RepeatPerSegment_PutsTheWholeRectangleOnEverySegment()
    {
        EffectTrailSamples samples = ThreeSamples();
        for (int segment = 0; segment < 2; segment++)
        {
            ParticleExplicitQuad quad = Quad(Trail(VisualEffectTrailTextureMode.RepeatPerSegment), samples, segment);
            AssertNear(new Vector2(0.1f, 0.2f), quad.TextureCoordinate0);
            AssertNear(new Vector2(0.9f, 0.2f), quad.TextureCoordinate1);
            AssertNear(new Vector2(0.9f, 0.8f), quad.TextureCoordinate2);
            AssertNear(new Vector2(0.1f, 0.8f), quad.TextureCoordinate3);
        }
    }

    [Fact]
    public void AReversedRectangle_FlipsTheImage()
    {
        VisualEffectTrailElement trail = Trail(VisualEffectTrailTextureMode.RepeatPerSegment);
        trail.UvRect = new VisualEffectUvRect(1f, 1f, 0f, 0f);
        ParticleExplicitQuad quad = Quad(trail, ThreeSamples(), 0);

        AssertNear(new Vector2(1f, 1f), quad.TextureCoordinate0);
        AssertNear(new Vector2(0f, 0f), quad.TextureCoordinate2);
    }

    [Fact]
    public void TheAgeGradient_GivesEachCornerTheColourOfItsSample_ContinuousFromOneSegmentToTheNext()
    {
        VisualEffectTrailElement trail = Trail();
        trail.AgeColorStart = new Vector4(1f, 0f, 0f, 1f);
        trail.AgeColorEnd = new Vector4(0f, 0f, 1f, 0f);
        EffectTrailSamples samples = ThreeSamples();
        var color = new Vector3(0.5f, 1f, 1f);
        ParticleExplicitQuad newer = Quad(trail, samples, 0, color, opacity: 0.5f);
        ParticleExplicitQuad older = Quad(trail, samples, 1, color, opacity: 0.5f);

        // Age 0.25: gradient (0.75, 0, 0.25, 0.75), times the colour track (0.5, 1, 1) and the opacity track 0.5.
        var atQuarter = new Color(0.375f, 0f, 0.25f, 0.375f);
        Assert.Equal(new Color(0.5f, 0f, 0f, 0.5f), newer.Color0);
        Assert.Equal(newer.Color0, newer.Color3);
        Assert.Equal(atQuarter, newer.Color1);
        Assert.Equal(atQuarter, newer.Color2);
        Assert.Equal(newer.Color1, older.Color0);
        Assert.Equal(newer.Color2, older.Color3);
    }

    [Fact]
    public void WithoutAnAgeGradient_EveryCornerIsTheColourAndOpacityOfTheTracks()
    {
        ParticleExplicitQuad quad = Quad(Trail(), ThreeSamples(), 1, new Vector3(1f, 0.5f, 0f), opacity: 0.25f);
        var expected = new Color(1f, 0.5f, 0f, 0.25f);

        Assert.Equal(expected, quad.Color0);
        Assert.Equal(expected, quad.Color1);
        Assert.Equal(expected, quad.Color2);
        Assert.Equal(expected, quad.Color3);
    }

    [Fact]
    public void AViewOfTheRing_KeepsItsSamplesForOneMoreSample_ThenLosesThoseOverwritten()
    {
        // Two samples kept by the logic, three in the ring.
        var samples = new EffectTrailSamples(2, 1.0);
        samples.Add(Vector3.Zero, Up, 0.0);
        samples.Add(Vector3.UnitX, Up, 0.25);
        EffectTrailView view = samples.Logic;

        samples.Add(2f * Vector3.UnitX, Up, 0.5);
        Assert.Equal(2, samples.Readable(view).Count);
        samples.Get(samples.Readable(view), 1, out Vector3 oldest, out _, out _);
        Assert.Equal(Vector3.Zero, oldest);

        samples.Add(3f * Vector3.UnitX, Up, 0.75);
        Assert.Equal(1, samples.Readable(view).Count);
        samples.Add(4f * Vector3.UnitX, Up, 1.0);
        Assert.Equal(0, samples.Readable(view).Count);

        EffectTrailView last = samples.Logic;
        samples.Clear();
        Assert.Equal(0, samples.Readable(last).Count);
    }

    [Fact]
    public void AParticlePacket_HasNoExplicitQuad()
    {
        Assert.Equal(-1, new ParticleRenderPacket().ExplicitQuadIndex);
        Assert.Equal(-1, default(ParticleRenderPacket).ExplicitQuadIndex);
    }

    [Fact]
    public void ATrailPacket_IsSortedBetweenTwoParticlesByItsDistance()
    {
        ParticleRenderPacket Packet(float distanceSquared, int index) => new()
        {
            RenderQueue = EffectTrailComponent.TrailRenderQueue, Layer = 0, SortMode = ParticleSortMode.Distance,
            DistanceToCameraSquared = distanceSquared, ParticleIndex = index,
        };

        ParticleRenderPacket trail = Packet(4f, 1);
        trail.ExplicitQuad = 1;
        var packets = new List<ParticleRenderPacket> { Packet(1f, 0), trail, Packet(9f, 2) };

        ParticleRenderPacketSorter.Sort(packets);

        Assert.Equal([2, 1, 0], packets.Select(packet => packet.ParticleIndex));
        Assert.Equal(0, packets[1].ExplicitQuadIndex);
        Assert.Equal(-1, packets[0].ExplicitQuadIndex);
    }

    // ---- Real device ------------------------------------------------------------------------------------------

    // A camera above the plane y = 0 looking down, 2 m wide on 32 pixels: +X to the right, -Z up.
    private static RenderFrame TopView()
    {
        var eye = new Vector3(0f, 3f, 0f);
        return new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Forward),
            Matrix.CreateOrthographic(2f, 2f, 0.1f, 10f), eye, new Rectangle(0, 0, 32, 32));
    }

    // A quad of the plane y = 0 from x = -0.9 to -0.1 and z = -0.4 to 0.4: around the pixel (8, 16).
    private static ParticleExplicitQuad LeftQuad(Color color) => new()
    {
        Position0 = new Vector3(-0.1f, 0f, -0.4f),
        Position1 = new Vector3(-0.9f, 0f, -0.4f),
        Position2 = new Vector3(-0.9f, 0f, 0.4f),
        Position3 = new Vector3(-0.1f, 0f, 0.4f),
        TextureCoordinate0 = new Vector2(0f, 0f),
        TextureCoordinate1 = new Vector2(1f, 0f),
        TextureCoordinate2 = new Vector2(1f, 1f),
        TextureCoordinate3 = new Vector2(0f, 1f),
        Color0 = color,
        Color1 = color,
        Color2 = color,
        Color3 = color,
    };

    private static ParticleRenderPacket TrailPacket(ParticleBlendMode blend) => new()
    {
        Position = new Vector3(-0.5f, 0f, 0f), BlendMode = blend, SortMode = ParticleSortMode.Distance, DepthTest = true,
        RenderQueue = EffectTrailComponent.TrailRenderQueue, DistanceToCameraSquared = 9f,
    };

    // A billboard of the fallback texture around the pixel (24, 16).
    private static ParticleRenderPacket Billboard() => new()
    {
        Position = new Vector3(0.5f, 0f, 0f), Size = new Vector2(0.6f), Color = Color.White, Alpha = 1f, FlipbookColumns = 1,
        FlipbookRows = 1, DepthTest = true, RenderQueue = EffectTrailComponent.TrailRenderQueue, DistanceToCameraSquared = 9f,
    };

    internal static Color[] Render(ParticleRendererComponent renderer, GraphicsDevice device, Action submit)
    {
        using var target = new RenderTarget2D(device, 32, 32, false, SurfaceFormat.Color, DepthFormat.Depth24);
        var previousTargets = device.GetRenderTargets();
        try
        {
            device.SetRenderTarget(target);
            device.Clear(Color.Black);
            submit();
            RenderFrame frame = TopView();
            renderer.Flush(in frame);
            device.SetRenderTargets(previousTargets);
            var pixels = new Color[32 * 32];
            target.GetData(pixels);
            return pixels;
        }
        finally
        {
            device.SetRenderTargets(previousTargets);
        }
    }

    private static void AssertNear(Color expected, Color actual)
    {
        Assert.True(Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2 && Math.Abs(expected.B - actual.B) <= 2,
            $"Expected {expected}, got {actual}.");
    }

    [GpuFact]
    public void AnAdditiveTrailQuadWithoutTexture_AddsItsVertexColourToBlack()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            using var renderer = new ParticleRendererComponent(host.Game);
            renderer.Initialize();
            renderer.ReserveExplicitQuads(1);
            var color = new Color(64, 128, 32, 255);

            Color[] pixels = Render(renderer, host.GraphicsDevice,
                () => renderer.SubmitExplicitQuad(TrailPacket(ParticleBlendMode.Additive), LeftQuad(color)));

            // White without a texture: the green of the vertex colour is kept whole (the fallback checker would remove it).
            AssertNear(color, pixels[16 * 32 + 8]);
            AssertNear(Color.Black, pixels[16 * 32 + 24]);
            AssertNear(Color.Black, pixels[2 * 32 + 8]);
            Assert.Equal(1, renderer.FrameDrawCallCount);
            Assert.Null(GpuDeviceHost.BoundVertexBuffer(host.GraphicsDevice));
            renderer.ReleaseExplicitQuads(1);
        });
    }

    [GpuFact]
    public void ABillboard_DrawsTheSamePixelsWithOrWithoutATrailQuadInTheSameFlush()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var host = GpuDeviceHost.Instance;
            using var renderer = new ParticleRendererComponent(host.Game);
            renderer.Initialize();
            renderer.ReserveExplicitQuads(1);

            Color[] alone = Render(renderer, host.GraphicsDevice, () => renderer.Submit(Billboard()));
            Color[] together = Render(renderer, host.GraphicsDevice, () =>
            {
                renderer.Submit(Billboard());
                renderer.SubmitExplicitQuad(TrailPacket(ParticleBlendMode.Alpha), LeftQuad(Color.White));
            });

            for (int y = 0; y < 32; y++)
            {
                for (int x = 16; x < 32; x++)
                {
                    Assert.Equal(alone[y * 32 + x], together[y * 32 + x]);
                }
            }

            Assert.NotEqual(Color.Black, alone[16 * 32 + 24]);
            AssertNear(Color.Black, alone[16 * 32 + 8]);
            AssertNear(Color.White, together[16 * 32 + 8]);

            // One batch for the billboard alone, then two: the billboard keeps the fallback texture, the trail quad is white.
            Assert.Equal(3, renderer.FrameDrawCallCount);
            renderer.ReleaseExplicitQuads(1);
        });
    }
}
