using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Shadows;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The perspective light matrix of the directional shadow map (ADR-0147), tested on the processor with the constants of the
/// shadow of the original RacingGame: a virtual light 129.25 from the aimed point, near plane 1, far plane 218.75, a rectangle of
/// atan2(129.25, 171.6) * 129.25 (about 83.45) by 129.25 at the distance of the aimed point (so a near-plane rectangle of 0.6456
/// by 1). The light direction is not aligned on an axis.
/// <para>The expected values are written from the geometry, not from the code under test: the view axes of the light are
/// <c>right = direction x up</c> and <c>up = right x direction</c> (a right-handed look-at), and a point at depth w from the light
/// that is x to the right of the axis projects to x / (width / 2) when w is the distance of the aimed point.</para>
/// </summary>
public class ShadowPassPerspectiveTests
{
    private const float LightDistance = 129.25f;
    private const float ViewHeight = 129.25f;
    private const float NearPlane = 1.0f;
    private const float FarPlane = 218.75f;
    private const double Tolerance = 1e-4;

    private static readonly float ViewWidth = (float)(Math.Atan2(129.25, 171.6) * 129.25);
    private static readonly Vector3 Focus = new(123.4f, 5.6f, -78.9f);
    private static readonly Vector3 LightDirection = Vector3.Normalize(new Vector3(-0.5265408f, -0.5735765f, -0.6275069f));

    private static Matrix Build(Vector3 focus)
        => ShadowPass.BuildPerspectiveShadowViewProjection(focus, LightDirection, LightDistance, ViewWidth, ViewHeight, NearPlane, FarPlane);

    private static Vector4 Project(Vector3 point, Matrix matrix)
        => Vector4.Transform(new Vector4(point, 1.0f), matrix);

    private static Vector3 Right()
        => Vector3.Normalize(Vector3.Cross(LightDirection, Vector3.Up));

    private static Vector3 Up()
        => Vector3.Normalize(Vector3.Cross(Right(), LightDirection));

    [Fact]
    public void TheAimedPointProjectsToTheCentreAtADepthOfTheLightDistance()
    {
        Vector4 clip = Project(Focus, Build(Focus));

        Assert.InRange(Math.Abs(clip.X / clip.W), 0.0, Tolerance);
        Assert.InRange(Math.Abs(clip.Y / clip.W), 0.0, Tolerance);
        Assert.InRange(Math.Abs(clip.W - 129.25), 0.0, 1e-3);

        // Stored depth of the post-projection kind (not what the casters write in this mode): far (w - near) / ((far - near) w).
        double expectedZ = 218.75 * (129.25 - 1.0) / ((218.75 - 1.0) * 129.25);
        Assert.InRange(Math.Abs(clip.Z / clip.W - expectedZ), 0.0, Tolerance);
    }

    [Theory]
    [InlineData(1.0f)]
    [InlineData(-1.0f)]
    public void AHalfWidthOnTheRightAxisOfTheViewGivesAnXOfPlusOrMinusOne(float side)
    {
        Vector3 point = Focus + Right() * (side * ViewWidth * 0.5f);

        Vector4 clip = Project(point, Build(Focus));

        Assert.InRange(Math.Abs(clip.X / clip.W - side), 0.0, Tolerance);
        Assert.InRange(Math.Abs(clip.Y / clip.W), 0.0, Tolerance);
        Assert.InRange(Math.Abs(clip.W - 129.25), 0.0, 1e-3);
    }

    [Theory]
    [InlineData(1.0f)]
    [InlineData(-1.0f)]
    public void AHalfHeightOnTheUpAxisOfTheViewGivesAYOfPlusOrMinusOne(float side)
    {
        Vector3 point = Focus + Up() * (side * ViewHeight * 0.5f);

        Vector4 clip = Project(point, Build(Focus));

        Assert.InRange(Math.Abs(clip.Y / clip.W - side), 0.0, Tolerance);
        Assert.InRange(Math.Abs(clip.X / clip.W), 0.0, Tolerance);
        Assert.InRange(Math.Abs(clip.W - 129.25), 0.0, 1e-3);
    }

    [Fact]
    public void TheMapSpreadsWithTheDepth()
    {
        // The rectangle the map covers grows in proportion to the distance from the virtual light: at twice the distance, a point
        // a half-width to the right of the axis is only at x = 0.5.
        Vector3 farther = Focus + LightDirection * 129.25f;
        Vector3 point = farther + Right() * (ViewWidth * 0.5f);

        Vector4 clip = Project(point, Build(Focus));

        Assert.InRange(Math.Abs(clip.W - 258.5), 0.0, 1e-3);
        Assert.InRange(Math.Abs(clip.X / clip.W - 0.5), 0.0, Tolerance);
    }

    [Fact]
    public void APointBehindTheLightHasANegativeW()
    {
        Vector3 behind = Focus - LightDirection * (LightDistance + 10.0f);

        Vector4 clip = Project(behind, Build(Focus));

        Assert.True(clip.W < 0.0f, $"w was {clip.W}");
        Assert.InRange(Math.Abs(clip.W - (-10.0)), 0.0, 1e-3);
    }

    [Fact]
    public void TheMatrixIsTheLookAtOfTheVirtualLightTimesThePerspectiveOfTheWrittenValues()
    {
        Vector3 position = Focus - LightDirection * 129.25f;
        Matrix view = Matrix.CreateLookAt(position, Focus, Vector3.Up);
        Matrix projection = Matrix.CreatePerspective(ViewWidth * 1.0f / 129.25f, ViewHeight * 1.0f / 129.25f, 1.0f, 218.75f);

        Matrix actual = Build(Focus);

        AssertEqual(view * projection, actual, 0.0);
    }

    [Fact]
    public void ALightDirectionAlignedOnTheUpAxisUsesTheForwardAxisAsTheUp()
    {
        Vector3 straightDown = new(0.0f, -1.0f, 0.0f);

        Matrix actual = ShadowPass.BuildPerspectiveShadowViewProjection(Focus, straightDown, LightDistance, ViewWidth, ViewHeight, NearPlane, FarPlane);
        Matrix expected = Matrix.CreateLookAt(Focus - straightDown * LightDistance, Focus, Vector3.Forward)
            * Matrix.CreatePerspective(ViewWidth / LightDistance, ViewHeight / LightDistance, NearPlane, FarPlane);

        AssertEqual(expected, actual, 0.0);
    }

    [Fact]
    public void AZeroLightDirectionFallsBackToTheDefaultDirectionOfTheOrthographicMap()
    {
        Vector3 fallback = Vector3.Normalize(new Vector3(-0.5f, -1.0f, -0.5f));

        Matrix actual = ShadowPass.BuildPerspectiveShadowViewProjection(Focus, Vector3.Zero, LightDistance, ViewWidth, ViewHeight, NearPlane, FarPlane);
        Matrix expected = ShadowPass.BuildPerspectiveShadowViewProjection(Focus, fallback, LightDistance, ViewWidth, ViewHeight, NearPlane, FarPlane);

        // The fallback is normalised by Vector3.Normalize in one path and by Normalize() in the other: equal to a few ulps.
        AssertEqual(expected, actual, 1e-3);
    }

    [Fact]
    public void TheMapIsNotMovedByWholeTexels()
    {
        // The aimed point moved by 0.001 along the right axis of the view still projects to the centre of the map: nothing
        // snaps the map to a texel grid (the orthographic matrix would keep its texel-aligned position instead).
        Vector3 moved = Focus + Right() * 0.001f;

        Vector4 clip = Project(moved, Build(moved));

        Assert.InRange(Math.Abs(clip.X / clip.W), 0.0, 1e-5);
        Assert.InRange(Math.Abs(clip.Y / clip.W), 0.0, 1e-5);
    }

    [Fact]
    public void ATranslationOfTheAimedPointTranslatesTheProjectionOfAFixedOffset()
    {
        // A point 20 to the right of the aimed point projects at the same x whatever the aimed point is.
        Vector3 offset = Right() * 20.0f;
        Vector3 other = Focus + new Vector3(37.0f, -4.0f, 12.0f);

        Vector4 first = Project(Focus + offset, Build(Focus));
        Vector4 second = Project(other + offset, Build(other));

        Assert.InRange(Math.Abs(first.X / first.W - second.X / second.W), 0.0, 1e-4);
        Assert.InRange(Math.Abs(first.W - second.W), 0.0, 1e-2);
    }

    [Theory]
    [InlineData(1.0f, 1.0f, 1.02f)]
    [InlineData(1.0f, 0.5f, 1.02f)]
    [InlineData(10.0f, 10.0f, 10.11f)]
    [InlineData(10.0f, 1.0f, 10.11f)]
    [InlineData(0.01f, 0.01f, 0.0201f)]
    public void AFarPlaneNotAboveTheNearPlaneIsRaisedToNearTimes101Plus001(float nearPlane, float farPlane, float expected)
    {
        float resolved = ShadowPass.ResolvePerspectiveFarPlane(nearPlane, farPlane);

        Assert.InRange(Math.Abs(resolved - expected), 0.0, 1e-5);
    }

    [Fact]
    public void AFarPlaneAboveTheRaisedLimitIsKept()
    {
        Assert.Equal(200.0f, ShadowPass.ResolvePerspectiveFarPlane(1.0f, 200.0f));
        Assert.Equal(2.02f, ShadowPass.ResolvePerspectiveFarPlane(1.0f, 2.02f));
    }

    public static IEnumerable<object[]> ExtremeSettings()
    {
        // light distance, view width, view height, near plane, far plane, focus
        var centre = new Vector3(123.4f, 5.6f, -78.9f);
        var corner = new Vector3(100000.0f, 100000.0f, 100000.0f);

        yield return new object[] { "all at their minimum", 1.0f, 1.0f, 1.0f, 0.01f, 1.0f, centre };
        yield return new object[] { "all at their maximum", 100000.0f, 100000.0f, 100000.0f, 100000.0f, 100000.0f, centre };
        yield return new object[] { "near at its maximum, far at its minimum", 100.0f, 100.0f, 100.0f, 100000.0f, 1.0f, centre };
        yield return new object[] { "width and height at their minimum, distance at its maximum", 100000.0f, 1.0f, 1.0f, 1.0f, 200.0f, centre };
        yield return new object[] { "distance at its minimum, width and height at their maximum", 1.0f, 100000.0f, 100000.0f, 1.0f, 200.0f, centre };
        yield return new object[] { "aimed point at (100000, 100000, 100000)", 100.0f, 100.0f, 100.0f, 1.0f, 200.0f, corner };
        yield return new object[] { "near plane set to 1e6, far plane 200 (bounded then resolved)", 100.0f, 100.0f, 100.0f, 1.0e6f, 200.0f, centre };
    }

    [Theory]
    [MemberData(nameof(ExtremeSettings))]
    public void ExtremeSettingsInTheirBoundsNeverThrowNorGiveANonFiniteValue(
        string name,
        float lightDistance,
        float viewWidth,
        float viewHeight,
        float nearPlane,
        float farPlane,
        Vector3 focus)
    {
        var settings = new ShadowSettings
        {
            Enabled = true,
            Projection = ShadowProjection.Perspective,
            LightDistance = lightDistance,
            ViewWidth = viewWidth,
            ViewHeight = viewHeight,
            NearPlane = nearPlane,
            FarPlane = farPlane,
        };

        ShadowLight light = default;
        Exception? thrown = Record.Exception(() => light = ShadowPass.CreateDirectionalShadowLight(settings, 0, focus, LightDirection, 1024));

        Assert.True(thrown is null, $"{name}: {thrown}");
        AssertFinite(light.LightViewProjection, name);
        Assert.True(float.IsFinite(light.LinearDepthScale) && light.LinearDepthScale > 0.0f, $"{name}: LinearDepthScale was {light.LinearDepthScale}");
        Assert.True(float.IsFinite(light.LinearDepthNear), $"{name}: LinearDepthNear was {light.LinearDepthNear}");
        Assert.Equal(settings.NearPlane, light.LinearDepthNear);
    }

    [Fact]
    public void TheLinearDepthOfThePerspectiveLightIsNearAndOneOverTheResolvedPlaneInterval()
    {
        var settings = new ShadowSettings
        {
            Projection = ShadowProjection.Perspective,
            LightDistance = LightDistance,
            ViewWidth = ViewWidth,
            ViewHeight = ViewHeight,
            NearPlane = NearPlane,
            FarPlane = FarPlane,
        };

        ShadowLight light = ShadowPass.CreateDirectionalShadowLight(settings, 2, Focus, LightDirection, 1024);

        Assert.Equal(ShadowLightType.Directional, light.Type);
        Assert.Equal(2, light.LightIndex);
        Assert.Equal(1.0f, light.LinearDepthNear);
        Assert.InRange(Math.Abs(light.LinearDepthScale - 1.0f / (218.75f - 1.0f)), 0.0, 1e-9);
        Assert.Equal(new Rectangle(0, 0, 1024, 1024), light.AtlasViewport);
        Assert.Equal(settings.DepthBias, light.DepthBias);
        Assert.Equal(settings.NormalBias, light.NormalBias);

        // A far plane not above the near plane: the scale uses the resolved far plane.
        settings.NearPlane = 10.0f;
        settings.FarPlane = 5.0f;
        light = ShadowPass.CreateDirectionalShadowLight(settings, 0, Focus, LightDirection, 1024);
        float resolvedFar = ShadowPass.ResolvePerspectiveFarPlane(10.0f, 5.0f);

        Assert.Equal(10.0f, light.LinearDepthNear);
        Assert.InRange(Math.Abs(light.LinearDepthScale - 1.0f / (resolvedFar - 10.0f)), 0.0, 1e-9);
    }

    [Fact]
    public void ThePerspectiveLightUsesTheFocusPositionOfTheSettingsElseTheCamera()
    {
        var settings = new ShadowSettings
        {
            Projection = ShadowProjection.Perspective,
            LightDistance = LightDistance,
            ViewWidth = ViewWidth,
            ViewHeight = ViewHeight,
            NearPlane = NearPlane,
            FarPlane = FarPlane,
        };
        Vector3 camera = new(-10.0f, 3.0f, 40.0f);

        ShadowLight fromCamera = ShadowPass.CreateDirectionalShadowLight(settings, 0, camera, LightDirection, 1024);
        AssertEqual(Build(camera), fromCamera.LightViewProjection, 0.0);

        settings.FocusPosition = Focus;
        ShadowLight fromFocus = ShadowPass.CreateDirectionalShadowLight(settings, 0, camera, LightDirection, 1024);
        AssertEqual(Build(Focus), fromFocus.LightViewProjection, 0.0);
    }

    [Fact]
    public void OrthographicWithoutAFocusPosition_IsTheBitIdenticalMatrixOfTheCameraAndHasNoLinearDepth()
    {
        var settings = new ShadowSettings { MaxDistance = 150.0f, DepthRange = 90.0f };
        Vector3 camera = new(123.4f, 5.6f, -78.9f);

        ShadowLight light = ShadowPass.CreateDirectionalShadowLight(settings, 0, camera, LightDirection, 4096);
        Matrix expected = ShadowPass.BuildDirectionalShadowViewProjection(camera, LightDirection, 150.0f, 90.0f, 4096);

        AssertEqual(expected, light.LightViewProjection, 0.0);
        Assert.Equal(0.0f, light.LinearDepthNear);
        Assert.Equal(0.0f, light.LinearDepthScale);
    }

    [Fact]
    public void OrthographicWithAFocusPosition_CentresTheMapOnItWithTheSameTexelSnapping()
    {
        var settings = new ShadowSettings { MaxDistance = 150.0f };
        Vector3 camera = new(500.0f, 5.6f, 500.0f);
        settings.FocusPosition = new Vector3(123.4f, 5.6f, -78.9f);

        ShadowLight light = ShadowPass.CreateDirectionalShadowLight(settings, 0, camera, LightDirection, 4096);
        Matrix expected = ShadowPass.BuildDirectionalShadowViewProjection(settings.FocusPosition.Value, LightDirection, 150.0f, 0.0f, 4096);

        AssertEqual(expected, light.LightViewProjection, 0.0);
        Assert.Equal(0.0f, light.LinearDepthNear);
        Assert.Equal(0.0f, light.LinearDepthScale);
    }

    private static void AssertEqual(Matrix expected, Matrix actual, double tolerance)
    {
        float[] e = Terms(expected);
        float[] a = Terms(actual);
        for (int i = 0; i < 16; i++)
        {
            Assert.True(Math.Abs((double)e[i] - a[i]) <= tolerance, $"term {i}: expected {e[i]}, was {a[i]}");
        }
    }

    private static void AssertFinite(Matrix matrix, string name)
    {
        float[] terms = Terms(matrix);
        for (int i = 0; i < 16; i++)
        {
            Assert.True(float.IsFinite(terms[i]), $"{name}: term {i} is {terms[i]}");
        }
    }

    private static float[] Terms(Matrix m) => new[]
    {
        m.M11, m.M12, m.M13, m.M14,
        m.M21, m.M22, m.M23, m.M24,
        m.M31, m.M32, m.M33, m.M34,
        m.M41, m.M42, m.M43, m.M44,
    };
}
