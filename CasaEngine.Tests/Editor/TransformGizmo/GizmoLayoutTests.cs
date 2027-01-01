#nullable enable
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor.TransformGizmo;

/// <summary>The handles in pixels: what is drawn is what is grabbed (ADR-0597). The measures of the audit, replayed. No graphics device.</summary>
public sealed class GizmoLayoutTests
{
    private static readonly Viewport View = new(0, 0, 1920, 1080);

    private static GizmoCamera LookFrom(Vector3 toEye, Vector3 pivot = default, float fieldOfView = MathHelper.PiOver4, Viewport? view = null, float distance = 10f)
    {
        Viewport viewport = view ?? View;
        Vector3 direction = Vector3.Normalize(toEye);
        Vector3 up = MathF.Abs(direction.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY;
        return new GizmoCamera(
            Matrix.CreateLookAt(pivot + direction * distance, pivot, up),
            Matrix.CreatePerspectiveFieldOfView(fieldOfView, viewport.AspectRatio, 0.1f, float.PositiveInfinity),
            viewport);
    }

    private static GizmoCamera Flat(float worldHeight, Viewport? view = null)
    {
        Viewport viewport = view ?? View;
        return new GizmoCamera(
            Matrix.CreateLookAt(new Vector3(0f, 0f, 500f), Vector3.Zero, Vector3.Up),
            Matrix.CreateOrthographic(worldHeight * viewport.AspectRatio, worldHeight, 0.1f, 1000f),
            viewport);
    }

    private static GizmoLayout Build(in GizmoCamera camera, GizmoMode mode = GizmoMode.Translate, bool is2d = false, Vector3 pivot = default)
    {
        var layout = new GizmoLayout();
        layout.Build(camera, pivot, Quaternion.Identity, mode, is2d);
        return layout;
    }

    private static Vector2 Pixel(in GizmoCamera camera, Vector3 world)
    {
        Assert.True(camera.TryProject(world, out Vector2 pixel));
        return pixel;
    }

    private static IEnumerable<Vector3> Directions(int count)
    {
        for (int index = 0; index < count; index++)
        {
            float y = 1f - 2f * (index + 0.5f) / count;
            float radius = MathF.Sqrt(1f - y * y);
            (float sin, float cos) = MathF.SinCos(index * 2.39996323f);
            yield return new Vector3(cos * radius, y, sin * radius);
        }
    }

    private static bool IsNearAnotherHandle(GizmoLayout layout, GizmoHandle handle, Vector2 pointer)
    {
        if (Vector2.Distance(pointer, layout.Centre) <= GizmoLayout.CentreGrabRadius)
        {
            return true;
        }

        foreach (GizmoShape shape in layout.Shapes)
        {
            // The centre handle is its disc and what it draws, without a margin.
            if (shape.Handle != handle && shape.Handle != GizmoHandle.None
                && layout.DistanceTo(shape, pointer) <= (shape.Handle == GizmoHandle.Center ? 0f : 6f))
            {
                return true;
            }
        }

        return false;
    }

    [Theory]
    [InlineData(GizmoHandle.X, GizmoMode.Translate)]
    [InlineData(GizmoHandle.Y, GizmoMode.Translate)]
    [InlineData(GizmoHandle.Z, GizmoMode.Translate)]
    [InlineData(GizmoHandle.X, GizmoMode.NonUniformScale)]
    public void APointerOnADrawnAxis_TakesItFromEveryDirection(GizmoHandle handle, GizmoMode mode)
    {
        Vector3 axis = handle == GizmoHandle.X ? Vector3.UnitX : handle == GizmoHandle.Y ? Vector3.UnitY : Vector3.UnitZ;
        int tried = 0;
        var misses = new List<string>();
        foreach (Vector3 direction in Directions(600))
        {
            GizmoCamera camera = LookFrom(direction);
            GizmoLayout layout = Build(camera, mode);
            foreach (float part in new[] { 0.3f, 0.6f, 0.9f })
            {
                Vector2 pointer = Pixel(camera, axis * (layout.AxisLength * part));
                if (IsNearAnotherHandle(layout, handle, pointer))
                {
                    continue;
                }

                tried++;
                GizmoHandle picked = layout.Pick(pointer);
                if (picked != handle)
                {
                    misses.Add($"{direction} at {part}: {picked}");
                }
            }
        }

        Assert.True(tried > 1200, $"Only {tried} points tried.");
        Assert.True(misses.Count == 0, $"{misses.Count} of {tried}: {string.Join("; ", misses.Take(5))}");
    }

    [Theory]
    [InlineData(GizmoHandle.XY)]
    [InlineData(GizmoHandle.YZ)]
    [InlineData(GizmoHandle.ZX)]
    public void APointerOnAPlaneSquare_TakesItFromEverySide(GizmoHandle handle)
    {
        Vector3 u = handle == GizmoHandle.XY ? Vector3.UnitX : handle == GizmoHandle.YZ ? Vector3.UnitY : Vector3.UnitZ;
        Vector3 v = handle == GizmoHandle.XY ? Vector3.UnitY : handle == GizmoHandle.YZ ? Vector3.UnitZ : Vector3.UnitX;
        foreach (float x in new[] { -3f, 4f })
        {
            foreach (float y in new[] { -5f, 6f })
            {
                foreach (float z in new[] { -7f, 8f })
                {
                    GizmoCamera camera = LookFrom(new Vector3(x, y, z));
                    GizmoLayout layout = Build(camera);

                    Vector2 pointer = Pixel(camera, (u + v) * (layout.AxisLength * 0.32f));

                    Assert.Equal(handle, layout.Pick(pointer));
                }
            }
        }
    }

    [Theory]
    [InlineData(GizmoMode.Translate)]
    [InlineData(GizmoMode.Rotate)]
    [InlineData(GizmoMode.NonUniformScale)]
    [InlineData(GizmoMode.UniformScale)]
    public void AwayFromTheGizmo_NothingIsTaken(GizmoMode mode)
    {
        // The object of the audit, away from the origin of the world, which the old gizmo tested.
        var pivot = new Vector3(8f, 0f, 0f);
        GizmoCamera camera = LookFrom(new Vector3(3f, 4f, 5f), pivot, distance: 20f);
        GizmoLayout layout = Build(camera, mode, pivot: pivot);
        int taken = 0;
        for (int x = 0; x < View.Width; x += 5)
        {
            for (int y = 0; y < View.Height; y += 5)
            {
                var pointer = new Vector2(x, y);
                if (layout.Pick(pointer) != GizmoHandle.None)
                {
                    taken++;
                    Assert.True(Vector2.Distance(pointer, layout.Centre) <= 130f, $"A handle at {pointer}, the gizmo at {layout.Centre}.");
                }
            }
        }

        Assert.True(taken > 0);
    }

    private static float LengthOfX(in GizmoCamera camera)
    {
        GizmoLayout layout = Build(camera);
        return Vector2.Distance(layout.Centre, Pixel(camera, Vector3.UnitX * layout.AxisLength));
    }

    [Theory]
    [InlineData(300, 75f)]
    [InlineData(600, 100f)]
    [InlineData(1080, 100f)]
    [InlineData(2160, 100f)]
    public void TheSizeOnTheScreen_IsTheSetting_AndSmallerInALowView(int height, float expected)
    {
        var viewport = new Viewport(0, 0, height * 16 / 9, height);
        foreach (float fieldOfView in new[] { 0.3f, MathHelper.PiOver4, 1.9f })
        {
            foreach (float distance in new[] { 2f, 500f })
            {
                Assert.Equal(expected, LengthOfX(LookFrom(Vector3.UnitZ, default, fieldOfView, viewport, distance)), 1);
            }
        }

        foreach (float worldHeight in new[] { 1f, 37f, 400f, 10_000f })
        {
            Assert.Equal(expected, LengthOfX(Flat(worldHeight, viewport)), 1);
        }
    }

    // A view too low for the size shortens the axes; the lines, the centre and the heads keep the thickness they have at 100.
    [Theory]
    [InlineData(GizmoMode.Translate)]
    [InlineData(GizmoMode.NonUniformScale)]
    [InlineData(GizmoMode.Rotate)]
    public void InAViewTooLowForTheSize_OnlyTheLengthIsLess(GizmoMode mode)
    {
        var viewport = new Viewport(0, 0, 917, 516);
        GizmoCamera camera = LookFrom(Vector3.UnitZ, view: viewport);
        var usual = new GizmoLayout();
        var large = new GizmoLayout();

        usual.Build(camera, Vector3.Zero, Quaternion.Identity, mode, false, 100f);
        large.Build(camera, Vector3.Zero, Quaternion.Identity, mode, false, 200f);

        Assert.Equal(129f, large.AxisPixels);
        Assert.Equal(usual.Shapes.Length, large.Shapes.Length);
        for (int index = 0; index < usual.Shapes.Length; index++)
        {
            Assert.Equal(usual.Shapes[index].Radius, large.Shapes[index].Radius, 4);
        }

        // The width of an arrow and the side of a cube, seen from the front.
        Assert.Equal(HeadWidth(usual), HeadWidth(large), 1);
    }

    // Across the X axis, the widest polygon of its head.
    private static float HeadWidth(GizmoLayout layout)
    {
        float width = 0f;
        foreach (GizmoShape shape in layout.Shapes)
        {
            if (shape.Handle != GizmoHandle.X || shape.Kind != GizmoShapeKind.Polygon)
            {
                continue;
            }

            float low = float.MaxValue;
            float high = float.MinValue;
            foreach (Vector2 point in layout.Points.Slice(shape.First, shape.Count))
            {
                low = MathF.Min(low, point.Y);
                high = MathF.Max(high, point.Y);
            }

            width = MathF.Max(width, high - low);
        }

        return width;
    }

    [Fact]
    public void AtTheEdgeOfTheView_TheSizeIsTheSame()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        var pivot = new Vector3(6.8f, 3.8f, 0f);
        GizmoLayout layout = Build(camera, pivot: pivot);

        Assert.Equal(100f, Vector2.Distance(layout.Centre, Pixel(camera, pivot + Vector3.UnitX * layout.AxisLength)), 1);
    }

    [Theory]
    [InlineData(GizmoLayout.MinSize)]
    [InlineData(GizmoLayout.MaxSize)]
    public void AtTheSmallestAndTheLargestSize_TheAxesHaveThatLengthAndAreTaken(float size)
    {
        GizmoCamera camera = LookFrom(new Vector3(0f, 0f, 1f));
        foreach (GizmoMode mode in new[] { GizmoMode.Translate, GizmoMode.NonUniformScale, GizmoMode.Rotate })
        {
            var layout = new GizmoLayout();
            layout.Build(camera, Vector3.Zero, Quaternion.Identity, mode, false, size);

            Assert.Equal(size, layout.AxisPixels);
            Assert.Equal(size, Vector2.Distance(layout.Centre, Pixel(camera, Vector3.UnitX * layout.AxisLength)), 1);
            if (mode == GizmoMode.Rotate)
            {
                Assert.Equal(GizmoHandle.ViewRing, layout.Pick(layout.Centre + new Vector2(size * 1.18f + 5f, 0f)));
                Assert.Equal(GizmoHandle.None, layout.Pick(layout.Centre + new Vector2(size * 1.18f + 10f, 0f)));
                continue;
            }

            Assert.Equal(GizmoHandle.X, layout.Pick(Pixel(camera, Vector3.UnitX * (layout.AxisLength * 0.6f))));
            Assert.Equal(GizmoHandle.Y, layout.Pick(Pixel(camera, Vector3.UnitY * (layout.AxisLength * 0.6f))));
            Assert.Equal(GizmoHandle.XY, layout.Pick(Pixel(camera, new Vector3(1f, 1f, 0f) * (layout.AxisLength * 0.32f))));
            Assert.Equal(GizmoHandle.Center, layout.Pick(layout.Centre));
        }
    }

    [Fact]
    public void AtTheEdgeOfTheView_TheHandlesAreTakenWhereTheyAreDrawn()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        foreach (Vector3 pivot in new[] { new Vector3(6.8f, 3.2f, 0f), new Vector3(-7.2f, -3.9f, 0f) })
        {
            GizmoLayout layout = Build(camera, pivot: pivot);

            Assert.True(View.Bounds.Contains(layout.Centre.ToPoint()), $"The centre is at {layout.Centre}.");
            Assert.Equal(GizmoHandle.X, layout.Pick(Pixel(camera, pivot + Vector3.UnitX * (layout.AxisLength * 0.6f))));
            Assert.Equal(GizmoHandle.Y, layout.Pick(Pixel(camera, pivot + Vector3.UnitY * (layout.AxisLength * 0.6f))));
            Assert.Equal(GizmoHandle.XY, layout.Pick(Pixel(camera, pivot + new Vector3(1f, 1f, 0f) * (layout.AxisLength * 0.32f))));
        }
    }

    [Fact]
    public void AnAxisThatPointsToTheCamera_IsFadedAndTakenAroundTheCentre()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        GizmoLayout layout = Build(camera);
        var lowerLeft = new Vector2(-0.7071f, 0.7071f);

        Assert.Equal(GizmoHandle.Center, layout.Pick(layout.Centre + lowerLeft * 7f));
        Assert.Equal(GizmoHandle.Z, layout.Pick(layout.Centre + lowerLeft * 11f));
        Assert.Equal(GizmoHandle.None, layout.Pick(layout.Centre + lowerLeft * 16f));
        foreach (GizmoShape shape in layout.Shapes)
        {
            Assert.Equal(shape.Handle == GizmoHandle.Z ? 0.35f : 1f, shape.Opacity, 3);
        }
    }

    [Fact]
    public void APlaneSeenFromItsEdge_WinsOnItsLengthAndLeavesTheRestToTheAxis()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitY);
        GizmoLayout layout = Build(camera);

        Assert.Equal(GizmoHandle.XY, layout.Pick(Pixel(camera, Vector3.UnitX * (layout.AxisLength * 0.32f))));
        Assert.Equal(GizmoHandle.X, layout.Pick(Pixel(camera, Vector3.UnitX * (layout.AxisLength * 0.65f))));
    }

    [Fact]
    public void TheBackOfARingIsFaded_ARingSeenFromTheFrontIsWhole()
    {
        GizmoLayout tilted = Build(LookFrom(new Vector3(0f, 1f, 1f)), GizmoMode.Rotate);
        GizmoLayout facing = Build(LookFrom(Vector3.UnitY), GizmoMode.Rotate);

        Assert.Contains(tilted.Shapes.ToArray(), shape => shape.Handle == GizmoHandle.Y && shape.IsBack && shape.Opacity == 0.3f);
        Assert.DoesNotContain(facing.Shapes.ToArray(), shape => shape.Handle == GizmoHandle.Y && shape.IsBack);
    }

    [Fact]
    public void WhereTheBackOfARingCrossesTheFrontOfAnother_TheFrontIsTaken()
    {
        GizmoCamera camera = LookFrom(new Vector3(3f, 4f, 5f));
        GizmoLayout layout = Build(camera, GizmoMode.Rotate);
        GizmoShape[] shapes = layout.Shapes.ToArray();
        int crossings = 0;
        foreach (GizmoShape back in shapes.Where(shape => shape.IsBack))
        {
            for (int index = back.First; index < back.First + back.Count; index++)
            {
                Vector2 point = layout.Points[index];
                GizmoShape[] fronts = shapes.Where(shape => shape.IsRing && !shape.IsBack && shape.Handle != back.Handle).ToArray();
                if (!fronts.Any(front => layout.DistanceTo(front, point) <= 6f))
                {
                    continue;
                }

                crossings++;
                GizmoHandle picked = layout.Pick(point);
                Assert.Contains(fronts, front => front.Handle == picked);
            }
        }

        Assert.True(crossings > 0);
    }

    [Fact]
    public void TheOuterRing_IsTakenOutsideTheOthers()
    {
        GizmoCamera camera = LookFrom(new Vector3(3f, 4f, 5f));
        GizmoLayout layout = Build(camera, GizmoMode.Rotate);

        Assert.Equal(GizmoHandle.ViewRing, layout.Pick(layout.Centre + new Vector2(118f, 0f)));
    }

    [Theory]
    [InlineData(GizmoMode.Translate)]
    [InlineData(GizmoMode.UniformScale)]
    public void TheCentre_GoesBeforeEverything(GizmoMode mode)
    {
        GizmoCamera camera = LookFrom(new Vector3(3f, 4f, 5f));
        GizmoLayout layout = Build(camera, mode);

        Assert.Equal(GizmoHandle.Center, layout.Pick(layout.Centre + new Vector2(5f, 5f)));
    }

    [Theory]
    [InlineData(GizmoMode.Translate)]
    [InlineData(GizmoMode.NonUniformScale)]
    [InlineData(GizmoMode.UniformScale)]
    public void TheCentreIsTaken_WhereItIsDrawnAndInItsDisc_NowhereElse(GizmoMode mode)
    {
        var wrong = new List<string>();
        foreach (Vector3 direction in Directions(100))
        {
            GizmoLayout layout = Build(LookFrom(direction), mode);
            GizmoShape[] centre = layout.Shapes.ToArray().Where(shape => shape.Handle == GizmoHandle.Center).ToArray();
            for (float x = -15f; x <= 15f; x += 0.75f)
            {
                for (float y = -15f; y <= 15f; y += 0.75f)
                {
                    Vector2 pointer = layout.Centre + new Vector2(x, y);
                    bool expected = x * x + y * y <= GizmoLayout.CentreGrabRadius * GizmoLayout.CentreGrabRadius
                        || centre.Any(shape => layout.DistanceTo(shape, pointer) <= 0f);
                    if (expected != (layout.Pick(pointer) == GizmoHandle.Center))
                    {
                        wrong.Add($"{direction} at ({x}, {y})");
                    }
                }
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} points: {string.Join("; ", wrong.Take(5))}");
    }

    [Fact]
    public void BehindTheCamera_ThereIsNoGizmo()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        var behind = new Vector3(0f, 0f, 30f);
        GizmoLayout layout = Build(camera, pivot: behind);

        Assert.False(layout.IsVisible);
        Assert.Equal(0, layout.Shapes.Length);
        Assert.Equal(GizmoHandle.None, layout.Pick(new Vector2(960f, 540f)));
    }

    [Fact]
    public void BehindAnOrthographicCamera_ThereIsNoGizmoEither()
    {
        GizmoCamera camera = Flat(20f);
        GizmoLayout layout = Build(camera, pivot: new Vector3(0f, 0f, 525f));

        Assert.False(layout.IsVisible);
        Assert.Equal(GizmoHandle.None, layout.Pick(new Vector2(960f, 540f)));
    }

    [Fact]
    public void ACameraWithAnIdentityView_IsValid()
    {
        var camera = new GizmoCamera(
            Matrix.Identity,
            Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, View.AspectRatio, 0.1f, 1000f),
            View);

        GizmoLayout layout = Build(camera, pivot: new Vector3(0f, 0f, -5f));

        Assert.True(layout.IsVisible);
        Assert.Equal(GizmoHandle.Center, layout.Pick(layout.Centre));
    }

    [Theory]
    [InlineData(GizmoMode.Translate, new[] { GizmoHandle.X, GizmoHandle.Y, GizmoHandle.XY, GizmoHandle.Center })]
    [InlineData(GizmoMode.NonUniformScale, new[] { GizmoHandle.X, GizmoHandle.Y, GizmoHandle.XY, GizmoHandle.Center })]
    [InlineData(GizmoMode.Rotate, new[] { GizmoHandle.Z, GizmoHandle.None })]
    public void TheView2D_HasItsOwnHandles(GizmoMode mode, GizmoHandle[] expected)
    {
        GizmoLayout layout = Build(Flat(20f), mode, is2d: true);

        GizmoHandle[] handles = layout.Shapes.ToArray().Select(shape => shape.Handle).Distinct().ToArray();

        Assert.Equal(expected.OrderBy(handle => handle), handles.OrderBy(handle => handle));
    }

    [Theory]
    [InlineData(GizmoMode.Translate)]
    [InlineData(GizmoMode.Rotate)]
    [InlineData(GizmoMode.NonUniformScale)]
    public void BuildingAndPicking_AllocateNothing(GizmoMode mode)
    {
        GizmoCamera camera = LookFrom(new Vector3(3f, 4f, 5f));
        var layout = new GizmoLayout();
        for (int frame = 0; frame < 50; frame++)
        {
            layout.Build(camera, Vector3.Zero, Quaternion.Identity, mode, false);
            layout.Pick(new Vector2(900f + frame * 3f, 500f));
        }

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 50; frame++)
        {
            layout.Build(camera, Vector3.Zero, Quaternion.Identity, mode, false);
            layout.Pick(new Vector2(900f + frame * 3f, 500f));
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
