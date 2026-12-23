using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>Pins the pure placement of an element attached to the world (ADR-0399): projection, bounds, pivot, scale, rounding.</summary>
public sealed class UIWorldAttachmentPlacementTests
{
    private static readonly Rectangle Surface = new(0, 0, 960, 720);
    private static readonly UIWorldAttachmentWindow FillAtScale1 = new(Vector2.Zero, new Vector2(960, 720), 1f);
    private static readonly UIWorldAttachmentWindow FillAtScale3 = new(Vector2.Zero, new Vector2(320, 240), 3f);

    private static readonly Matrix PerspectiveView = Matrix.CreateLookAt(new Vector3(0, 0, 10), Vector3.Zero, Vector3.Up);

    private static readonly Matrix Perspective =
        PerspectiveView * Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, 4f / 3f, 1f, 100f);

    private static readonly Matrix Orthographic = PerspectiveView * Matrix.CreateOrthographic(40f, 30f, 1f, 100f);

    // ---- Projection ----

    [Fact]
    public void TryProject_APointOnTheAxisOfTheCamera_IsTheMiddleOfTheView()
    {
        Assert.True(UIWorldAttachmentPlacement.TryProject(in Perspective, Vector3.Zero, out var perspective));
        Assert.True(UIWorldAttachmentPlacement.TryProject(in Orthographic, Vector3.Zero, out var orthographic));

        AssertClose(new Vector2(0.5f), perspective);
        AssertClose(new Vector2(0.5f), orthographic);
    }

    [Fact]
    public void TryProject_UpInTheWorld_IsUpInTheView_AtTheEdges()
    {
        // 90 degrees of vertical field at 10 units: the top edge is 10 units up, the left one 10 * 4 / 3 units to the left.
        Assert.True(UIWorldAttachmentPlacement.TryProject(in Perspective, new Vector3(-10f * 4f / 3f, 10f, 0f), out var perspective));
        Assert.True(UIWorldAttachmentPlacement.TryProject(in Orthographic, new Vector3(20f, -15f, 0f), out var orthographic));

        AssertClose(Vector2.Zero, perspective);
        AssertClose(Vector2.One, orthographic);
    }

    [Fact]
    public void TryProject_BesideTheView_IsOutOfTheUnitRange()
    {
        Assert.True(UIWorldAttachmentPlacement.TryProject(in Perspective, new Vector3(20f * 4f / 3f, 0f, 0f), out var point));

        AssertClose(new Vector2(1.5f, 0.5f), point);
    }

    [Theory]
    [InlineData(20f)] // behind the camera
    [InlineData(10f)] // on the camera
    [InlineData(9.5f)] // in front of the near plane
    [InlineData(-95f)] // beyond the far plane
    public void TryProject_BehindOrOutOfTheDepthRange_IsRefused(float z)
    {
        Assert.False(UIWorldAttachmentPlacement.TryProject(in Perspective, new Vector3(0, 0, z), out _));
        Assert.False(UIWorldAttachmentPlacement.TryProject(in Orthographic, new Vector3(0, 0, z), out _));
    }

    [Fact]
    public void TryProject_ANotANumberPoint_IsRefused()
    {
        Assert.False(UIWorldAttachmentPlacement.TryProject(in Perspective, new Vector3(float.NaN), out _));
    }

    // ---- Pivot, offset, scale ----

    [Fact]
    public void TryPlace_PutsThePivotOnThePoint_WhereverTheLayoutPutTheElement()
    {
        var settings = UIWorldAttachmentSettings.Default with { Pivot = new Vector2(0.5f, 1f) };
        var element = new Rectangle(30, 40, 100, 20);

        Assert.True(UIWorldAttachmentPlacement.TryPlace(new Vector2(0.5f), Surface, in FillAtScale1, element, in settings, out var translation));

        // The bottom middle of the element is at (480, 360).
        Assert.Equal(new Vector2(480 - 50 - 30, 360 - 20 - 40), translation);
    }

    [Fact]
    public void TryPlace_AtScale3_CountsTheOffsetInDesignPixels()
    {
        var settings = UIWorldAttachmentSettings.Default with { Pivot = new Vector2(0.5f, 1f), Offset = new Vector2(0, -4) };
        var element = new Rectangle(0, 0, 40, 10);

        Assert.True(UIWorldAttachmentPlacement.TryPlace(new Vector2(0.5f), Surface, in FillAtScale3, element, in settings, out var translation));

        // 12 surface pixels above the middle of the view: (480, 348).
        AssertClose(new Vector2(480, 348), PivotOnSurface(translation, element, FillAtScale3, settings.Pivot));
    }

    [Fact]
    public void TryPlace_AnOddWidth_RoundsTheCornerAndLeavesThePivotWithinHalfAPixel()
    {
        var settings = UIWorldAttachmentSettings.Default;
        var element = new Rectangle(0, 0, 41, 11);

        Assert.True(UIWorldAttachmentPlacement.TryPlace(new Vector2(0.5f), Surface, in FillAtScale1, element, in settings, out var translation));

        // The corner would be at (459.5, 354.5).
        Assert.Equal(new Vector2(460, 355), translation);
        AssertClose(new Vector2(480, 360), PivotOnSurface(translation, element, FillAtScale1, settings.Pivot), 0.5f);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(3f)]
    public void TryPlace_RoundsTheCornerToASurfacePixel_NotToADesignPixel(float scale)
    {
        var window = new UIWorldAttachmentWindow(Vector2.Zero, new Vector2(960, 720) / scale, scale);
        var settings = UIWorldAttachmentSettings.Default with { Pivot = Vector2.Zero };
        var element = new Rectangle(7, 9, 33, 13);

        for (int step = 0; step < 50; step++)
        {
            var point = new Vector2((300.3f + step * 0.37f) / 960f, 200f / 720f);
            Assert.True(UIWorldAttachmentPlacement.TryPlace(point, Surface, in window, element, in settings, out var translation));

            float corner = (element.X + translation.X) * scale;
            Assert.Equal(MathF.Round(corner), corner, 3);
            Assert.InRange(corner - point.X * 960f, -0.501f, 0.501f);
        }
    }

    [Fact]
    public void TryPlace_AWindowAwayFromTheCornerOfTheSurface_ScalesFromItsOwnOrigin()
    {
        // As MGWindow.Scale does: the layout keeps the origin of the window in surface pixels.
        var window = new UIWorldAttachmentWindow(new Vector2(30, 60), new Vector2(200, 100), 3f);
        var settings = UIWorldAttachmentSettings.Default with { Pivot = Vector2.Zero };
        var element = new Rectangle(30 + 5, 60 + 5, 20, 10);

        Assert.True(UIWorldAttachmentPlacement.TryPlace(new Vector2(0.25f), Surface, in window, element, in settings, out var translation));

        AssertClose(new Vector2(240, 180), PivotOnSurface(translation, element, window, Vector2.Zero));
    }

    // ---- Bounds ----

    [Fact]
    public void TryPlace_WithoutBounds_FollowsAPointOutOfTheWindow()
    {
        var settings = UIWorldAttachmentSettings.Default with { Pivot = Vector2.Zero };

        Assert.True(UIWorldAttachmentPlacement.TryPlace(new Vector2(2f, -1f), Surface, in FillAtScale1, new Rectangle(0, 0, 10, 10), in settings, out var translation));

        Assert.Equal(new Vector2(1920, -720), translation);
    }

    [Theory]
    [InlineData(-1f, -1f, 8f, 9f)]
    [InlineData(2f, 2f, 310f, 229f)]
    [InlineData(0.5f, 0.5f, 160f, 120f)]
    public void TryPlace_Clamp_HoldsThePointInsideTheMargins(float x, float y, float expectedX, float expectedY)
    {
        var settings = UIWorldAttachmentSettings.Default with
        {
            BoundsMode = UIWorldAttachmentBoundsMode.Clamp,
            Margins = new UIWorldAttachmentMargins(8, 9, 10, 11),
        };
        var element = new Rectangle(0, 0, 40, 10);

        Assert.True(UIWorldAttachmentPlacement.TryPlace(new Vector2(x, y), Surface, in FillAtScale3, element, in settings, out var translation));

        AssertClose(new Vector2(expectedX, expectedY) * 3f, PivotOnSurface(translation, element, FillAtScale3, settings.Pivot));
    }

    [Fact]
    public void TryPlace_Clamp_IsAppliedAfterTheOffset()
    {
        var settings = UIWorldAttachmentSettings.Default with
        {
            Pivot = Vector2.Zero,
            Offset = new Vector2(0, -50),
            BoundsMode = UIWorldAttachmentBoundsMode.Clamp,
        };

        Assert.True(UIWorldAttachmentPlacement.TryPlace(new Vector2(0.5f, 0.01f), Surface, in FillAtScale1, new Rectangle(0, 0, 10, 10), in settings, out var translation));

        Assert.Equal(new Vector2(480, 0), translation);
    }

    [Theory]
    [InlineData(0.5f, 0.5f, true)]
    [InlineData(8f / 320f, 0.5f, true)]
    [InlineData(7.9f / 320f, 0.5f, false)]
    [InlineData(0.5f, 239f / 240f, false)]
    public void TryPlace_Hide_HidesAPointOutOfTheMargins(float x, float y, bool isVisible)
    {
        var settings = UIWorldAttachmentSettings.Default with
        {
            BoundsMode = UIWorldAttachmentBoundsMode.Hide,
            Margins = new UIWorldAttachmentMargins(8, 8, 8, 8),
        };

        Assert.Equal(isVisible, UIWorldAttachmentPlacement.TryPlace(new Vector2(x, y), Surface, in FillAtScale3, new Rectangle(0, 0, 10, 10), in settings, out _));
    }

    [Fact]
    public void TryPlace_MarginsThatLeaveNoRoom_TakeTheMiddleOrHide()
    {
        var clamp = UIWorldAttachmentSettings.Default with
        {
            BoundsMode = UIWorldAttachmentBoundsMode.Clamp,
            Margins = new UIWorldAttachmentMargins(200, 0, 200, 0),
        };
        var hide = clamp with { BoundsMode = UIWorldAttachmentBoundsMode.Hide };
        var element = new Rectangle(0, 0, 40, 10);

        Assert.True(UIWorldAttachmentPlacement.TryPlace(new Vector2(0.1f, 0.25f), Surface, in FillAtScale3, element, in clamp, out var translation));
        AssertClose(new Vector2(480, 180), PivotOnSurface(translation, element, FillAtScale3, clamp.Pivot));
        Assert.False(UIWorldAttachmentPlacement.TryPlace(new Vector2(0.5f), Surface, in FillAtScale3, element, in hide, out _));
    }

    [Fact]
    public void ProjectingAndPlacing_AllocatesNothing()
    {
        var settings = UIWorldAttachmentSettings.Default with { BoundsMode = UIWorldAttachmentBoundsMode.Clamp };
        Place(settings, 1);

        long before = AllocationWindow.Start();
        Place(settings, 1000);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static void Place(UIWorldAttachmentSettings settings, int count)
    {
        for (int i = 0; i < count; i++)
        {
            UIWorldAttachmentPlacement.TryProject(in Perspective, new Vector3(i * 0.01f, 0, 0), out var point);
            UIWorldAttachmentPlacement.TryPlace(point, Surface, in FillAtScale3, new Rectangle(0, 0, 40, 10), in settings, out _);
        }
    }

    /// <summary>Where the pivot of the element is drawn, in surface pixels, once the window has scaled it from its origin.</summary>
    private static Vector2 PivotOnSurface(Vector2 translation, Rectangle element, in UIWorldAttachmentWindow window, Vector2 pivot)
    {
        var unscaled = element.Location.ToVector2() + translation + pivot * element.Size.ToVector2();
        return window.Origin + (unscaled - window.Origin) * window.Scale;
    }

    private static void AssertClose(Vector2 expected, Vector2 actual, float tolerance = 0.001f)
    {
        Assert.InRange(actual.X, expected.X - tolerance, expected.X + tolerance);
        Assert.InRange(actual.Y, expected.Y - tolerance, expected.Y + tolerance);
    }
}
