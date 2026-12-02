using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0261: the pure layout of a lens flare against values computed by hand from the original RacingGame
/// (<c>LensFlare.Render</c>, <c>BaseGame.Convert3DPointTo2D</c>), in 32-bit float arithmetic, on a 1280 x 720 view whose
/// reference size is 250 / 1024 of the width (312 pixels, as the original's <c>250 * Width / 1024</c>).
/// </summary>
public class LensFlareLayoutTests
{
    private const int Width = 1280;
    private const int Height = 720;
    private const float Size = 250f / 1024f;
    private const float EdgeFadeStart = 1f / 1.75f;

    private static readonly Guid TextureId = Guid.Parse("0f1a0000-0000-4000-8000-000000000001");

    private static LensFlareElement Element(float position, float scale, byte alpha = 255, float intensity = 1f, bool fades = true)
        => new()
        {
            TextureAssetId = TextureId,
            Position = position,
            Scale = scale,
            Color = new Color((byte)255, (byte)255, (byte)255, alpha),
            Intensity = intensity,
            FadesAtScreenEdge = fades,
        };

    private static List<LensFlareSprite> Layout(Point source, float intensity, float edgeFadeStart, params LensFlareElement[] elements)
    {
        var output = new List<LensFlareSprite>();
        LensFlareLayout.Compute(source, Width, Height, Size, edgeFadeStart, intensity, elements, output);
        return output;
    }

    [Fact]
    public void TheReferenceSize_IsThatOfTheOriginal()
    {
        // (int)(0.24414062f * 1280) = (int)312.5 = 312; an element of scale 1 is 312 pixels wide.
        var sprite = Assert.Single(Layout(new Point(640, 360), 1f, 0f, Element(0f, 1f)));

        Assert.Equal(312, sprite.Rectangle.Width);
        Assert.Equal(312, sprite.Rectangle.Height);
    }

    [Fact]
    public void AnElementOnTheSource_IsCentredOnTheSource()
    {
        // Source (400, 150): centre (640, 360), relative (240, 210). Scale 0.9: side (int)(312 * 0.9f) = (int)280.8 = 280.
        // x = (int)(640 - 240 * 1 - 280 / 2) = 260; y = (int)(360 - 210 * 1 - 140) = 10.
        var sprite = Assert.Single(Layout(new Point(400, 150), 1f, 0f, Element(1f, 0.9f)));

        Assert.Equal(new Rectangle(260, 10, 280, 280), sprite.Rectangle);
    }

    [Fact]
    public void AnElementBeyondTheSource_FollowsTheFloatArithmeticOfTheOriginal()
    {
        // Scale 0.55: side (int)(312 * 0.55f) = (int)171.6 = 171, half 85 (integer division).
        // x: 240 * 1.2f = 288 exactly, 640 - 288 - 85 = 267.
        // y: 210 * 1.2f = 252.00002 (1.2f is 1.20000005), 360 - 252.00002 - 85 = 22.99998, truncated to 22.
        var sprite = Assert.Single(Layout(new Point(400, 150), 1f, 0f, Element(1.2f, 0.55f)));

        Assert.Equal(new Rectangle(267, 22, 171, 171), sprite.Rectangle);
    }

    [Fact]
    public void AnElementOfNegativePosition_IsOnTheOtherSideOfTheCentre()
    {
        // Scale 0.2: side (int)62.4 = 62, half 31. x = (int)(640 + 120 - 31) = 729; y = (int)(360 + 105 - 31) = 434.
        var sprite = Assert.Single(Layout(new Point(400, 150), 1f, 0f, Element(-0.5f, 0.2f)));

        Assert.Equal(new Rectangle(729, 434, 62, 62), sprite.Rectangle);
    }

    [Fact]
    public void ASourceOnTheCentre_CentresEveryElementOnTheCentre()
    {
        var sprites = Layout(new Point(640, 360), 1f, 0f, Element(1f, 0.9f), Element(1.2f, 0.55f), Element(-0.5f, 0.2f));

        Assert.Equal(3, sprites.Count);
        foreach (var sprite in sprites)
        {
            Assert.Equal(new Point(640 - sprite.Rectangle.Width / 2, 360 - sprite.Rectangle.Height / 2), sprite.Rectangle.Location);
        }
    }

    [Fact]
    public void WithinTheStartOfTheFade_TheOpacityIsWhole()
    {
        // Relative (240, 210): distance 240, under 720 / 1.75 = 411.43.
        var sprite = Assert.Single(Layout(new Point(400, 150), 1f, EdgeFadeStart, Element(1f, 0.9f)));

        Assert.Equal(255, sprite.Color.A);
        Assert.Equal(1f, LensFlareLayout.ComputeEdgeFade(new Point(240, 210), Height, EdgeFadeStart));
    }

    [Fact]
    public void BeyondTheStartOfTheFade_TheOpacityFallsLinearly()
    {
        // Source (100, 300): relative (540, 60), distance 540; 1 - (540 - 411.428) / 411.428 = 0.6875.
        float fade = LensFlareLayout.ComputeEdgeFade(new Point(540, 60), Height, EdgeFadeStart);
        Assert.InRange(fade, 0.6875f - 0.001f, 0.6875f + 0.001f);

        var sprite = Assert.Single(Layout(new Point(100, 300), 1f, EdgeFadeStart, Element(1f, 0.9f)));
        Assert.Equal((byte)(fade * 255f), sprite.Color.A);
    }

    [Fact]
    public void BeyondTwiceTheStart_TheElementsThatFadeAreGone_AndTheOthersStay()
    {
        // Source (-200, 360): relative (840, 0), distance 840 > 2 * 411.43.
        var sprites = Layout(new Point(-200, 360), 1f, EdgeFadeStart, Element(1f, 0.9f, fades: true), Element(1f, 0.5f, fades: false));

        var sprite = Assert.Single(sprites);
        Assert.Equal(156, sprite.Rectangle.Width);
        Assert.Equal(255, sprite.Color.A);
    }

    [Fact]
    public void TheOpacity_IsTheProductOfTheAlphaAndTheIntensities()
    {
        // 100 / 255 * 0.75 * 255 = 75 (truncated).
        var first = Assert.Single(Layout(new Point(640, 360), 0.75f, 0f, Element(0f, 1f, alpha: 100)));
        Assert.Equal(75, first.Color.A);

        // 255 / 255 * 0.5 * 1 * 255 = 127.5, truncated to 127.
        var second = Assert.Single(Layout(new Point(640, 360), 1f, 0f, Element(0f, 1f, alpha: 255, intensity: 0.5f)));
        Assert.Equal(127, second.Color.A);
    }

    [Fact]
    public void TheTint_IsKept()
    {
        var element = Element(0f, 1f);
        element.Color = new Color((byte)10, (byte)20, (byte)30, (byte)255);

        var sprite = Assert.Single(Layout(new Point(640, 360), 1f, 0f, element));

        Assert.Equal(new Color((byte)10, (byte)20, (byte)30, (byte)255), sprite.Color);
        Assert.Equal(TextureId, sprite.TextureAssetId);
    }

    [Fact]
    public void AZeroIntensity_GivesNothing()
    {
        Assert.Empty(Layout(new Point(640, 360), 0f, 0f, Element(0f, 1f)));
    }

    [Fact]
    public void AnElementOfZeroSideOrZeroOpacity_IsLeftOut()
    {
        Assert.Empty(Layout(new Point(640, 360), 1f, 0f, Element(0f, 0.001f), Element(0f, 1f, alpha: 0)));
    }

    [Fact]
    public void TheOutputIsClearedFirst()
    {
        var output = new List<LensFlareSprite> { new(Guid.Empty, Rectangle.Empty, Color.Black) };

        LensFlareLayout.Compute(new Point(640, 360), Width, Height, Size, 0f, 1f, new[] { Element(0f, 1f) }, output);

        Assert.Single(output);
    }

    // ---- the source point ----

    private static Matrix ViewProjection(Vector3 camera, Vector3 target)
        => Matrix.CreateLookAt(camera, target, Vector3.Up)
           * Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, Width / (float)Height, 1f, 1000f);

    [Fact]
    public void ASourceBehindTheCamera_HasNoPoint()
    {
        var viewProjection = ViewProjection(Vector3.Zero, -Vector3.UnitZ);

        Assert.False(LensFlareLayout.TryComputeSourcePoint(new Vector3(0f, 0f, 10f), viewProjection, Width, Height, out _));
    }

    [Fact]
    public void ASourceOnTheAxisOfView_IsOnTheCentre()
    {
        var viewProjection = ViewProjection(Vector3.Zero, -Vector3.UnitZ);

        Assert.True(LensFlareLayout.TryComputeSourcePoint(new Vector3(0f, 0f, -10f), viewProjection, Width, Height, out var point));
        Assert.Equal(new Point(640, 360), point);
    }

    [Fact]
    public void AnOffsetSource_IsWhereTheOriginalPutsIt()
    {
        var viewProjection = ViewProjection(Vector3.Zero, -Vector3.UnitZ);
        var source = new Vector3(3f, 2f, -10f);

        // By hand, as BaseGame.Convert3DPointTo2D: clip = (x, y, z, 1) * viewProjection, ndc = clip / w,
        // point = (Round(ndc.x * 640) + 640, Round(-ndc.y * 360) + 360). Fov 90 degrees: tan 45 = 1, aspect 16 / 9:
        // ndc.x = 3 / 10 / (16 / 9) = 0.16875, ndc.y = 2 / 10 = 0.2.
        Vector4 clip = Vector4.Transform(new Vector4(source, 1f), viewProjection);
        float ndcX = clip.X / clip.W;
        float ndcY = clip.Y / clip.W;
        Assert.InRange(ndcX, 0.16875f - 1e-5f, 0.16875f + 1e-5f);
        Assert.InRange(ndcY, 0.2f - 1e-5f, 0.2f + 1e-5f);

        Assert.True(LensFlareLayout.TryComputeSourcePoint(source, viewProjection, Width, Height, out var point));
        // 0.16875 * 640 = 108, 0.2 * 360 = 72.
        Assert.Equal(new Point(640 + 108, 360 - 72), point);
    }
}
