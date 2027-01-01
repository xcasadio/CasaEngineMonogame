#nullable enable
using System;
using System.Globalization;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Framework.Scene.Transform;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Gizmo = CasaEngine.Editor.Runtime.TransformGizmos.TransformGizmo;

namespace CasaEngine.Tests.Editor.TransformGizmo;

/// <summary>What a gesture shows (D5): the text, the marks and the place of the label. No graphics device.</summary>
public sealed class GizmoReadoutTests
{
    private static readonly Viewport View = new(0, 0, 1920, 1080);
    private static readonly Vector2 Screen = new(1920f, 1080f);
    private static readonly Vector2 Label = new(80f, 30f);

    private static readonly GizmoCamera Camera = new(
        Matrix.CreateLookAt(new Vector3(0f, 0f, 20f), Vector3.Zero, Vector3.Up),
        Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, View.AspectRatio, 0.1f, 1000f),
        View);

    private sealed class Item : ITransformableObject
    {
        public Vector3 Position { get; set; }
        public Vector3 Scale { get; set; } = Vector3.One;
        public Quaternion Orientation { get; set; } = Quaternion.Identity;
        public Vector3 Forward => Vector3.Transform(Vector3.Forward, Orientation);
        public Vector3 Up => Vector3.Transform(Vector3.Up, Orientation);
        public BoundingBox BoundingBox => new(Position - Vector3.One, Position + Vector3.One);
    }

    private static Vector2 Pixel(Vector3 world)
    {
        Assert.True(Camera.TryProject(world, out Vector2 pixel));
        return pixel;
    }

    private static Gizmo NewGizmo(GizmoMode mode, params Item[] items)
    {
        var gizmo = new Gizmo { Mode = mode };
        foreach (Item item in items.Length == 0 ? [new Item()] : items)
        {
            gizmo.Add(item);
        }

        return gizmo;
    }

    private static float AxisLength(Gizmo gizmo)
    {
        var layout = new GizmoLayout();
        gizmo.Build(layout, in Camera);
        return layout.AxisLength;
    }

    // Presses the handle at the point of the world, and gives the readout of the press.
    private static GizmoReadout Press(Gizmo gizmo, Vector3 on, GizmoHandle expected)
    {
        Assert.True(gizmo.TryBeginGesture(in Camera, Pixel(on)));
        Assert.Equal(expected, gizmo.Gesture!.Handle);
        return new GizmoReadout();
    }

    private static void Move(Gizmo gizmo, GizmoReadout readout, Vector2 pointer)
    {
        gizmo.UpdateGesture(in Camera, pointer, false);
        readout.Update(gizmo, in Camera, false);
        readout.BuildMarks(gizmo, in Camera);
    }

    [Fact]
    public void AnAxis_ShowsItsSignedDistance_WhateverTheCulture()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        try
        {
            var gizmo = NewGizmo(GizmoMode.Translate);
            Vector3 on = Vector3.UnitX * (AxisLength(gizmo) * 0.6f);
            var readout = Press(gizmo, on, GizmoHandle.X);

            Move(gizmo, readout, Pixel(on + Vector3.UnitX * 2.5f));

            Assert.Equal("+2.50", readout.Text);
            Assert.True(readout.HasLine);
            Assert.True(Vector2.Distance(Pixel(Vector3.Zero), readout.LineStart) < 1f);
            Assert.True(Vector2.Distance(Pixel(Vector3.UnitX * 2.5f), readout.LineEnd) < 1f);
            Assert.Empty(readout.Ticks.ToArray());

            Move(gizmo, readout, Pixel(on + Vector3.UnitX * 0.001f));
            Assert.Equal("0.00", readout.Text);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void APlane_ShowsItsTwoParts_ThenTheDistance_ForAllTheObjects()
    {
        var other = new Item { Position = new Vector3(0f, 3f, 0f) };
        var gizmo = NewGizmo(GizmoMode.Translate, new Item(), other);
        gizmo.Pivot = PivotType.ObjectCenter;
        Vector3 on = new Vector3(1f, 1f, 0f) * (AxisLength(gizmo) * 0.32f);
        var readout = Press(gizmo, on, GizmoHandle.XY);

        Move(gizmo, readout, Pixel(on + new Vector3(2f, -0.5f, 0f)));

        Assert.Equal("X +2.00  Y -0.50\n2.06", readout.Text);
        Assert.True(Vector3.Distance(other.Position, new Vector3(2f, 2.5f, 0f)) < 0.01f);
    }

    // After Shift, the steps are counted from the fine value: the marks go through the value the label says.
    [Theory]
    [InlineData(GizmoMode.Translate)]
    [InlineData(GizmoMode.Rotate)]
    [InlineData(GizmoMode.NonUniformScale)]
    public void AfterShift_AMarkStandsAtTheValueWritten(GizmoMode mode)
    {
        var gizmo = NewGizmo(mode);
        gizmo.SnapEnabled = true;
        gizmo.TranslationStep = 1f;
        gizmo.RotationStep = 30f;
        gizmo.ScaleStep = 0.5f;
        float length = AxisLength(gizmo);
        const float Start = MathHelper.PiOver4;
        Vector3 On(float value) => mode switch
        {
            GizmoMode.Rotate => new Vector3(MathF.Cos(Start + value), MathF.Sin(Start + value), 0f) * length,
            _ => Vector3.UnitX * (length * 0.6f + value),
        };
        var readout = Press(gizmo, On(0f), mode == GizmoMode.Rotate ? GizmoHandle.Z : GizmoHandle.X);
        float far = mode switch
        {
            GizmoMode.Translate => 3f,
            GizmoMode.Rotate => MathHelper.ToRadians(60f),
            _ => length,
        };
        float nudge = far * 1.3f;

        // A fine move with Shift, then Shift released: the value keeps its fine part, and the steps go on from it.
        Move(gizmo, readout, Pixel(On(0f)));
        gizmo.UpdateGesture(in Camera, Pixel(On(0f)), true);
        gizmo.UpdateGesture(in Camera, Pixel(On(nudge)), true);
        gizmo.UpdateGesture(in Camera, Pixel(On(nudge)), false);
        gizmo.UpdateGesture(in Camera, Pixel(On(nudge + far)), false);
        readout.Update(gizmo, in Camera, false);
        readout.BuildMarks(gizmo, in Camera);

        Vector2 value = gizmo.Gesture switch
        {
            GizmoTranslation move => Pixel(move.Pivot + move.Delta),
            GizmoRotation turn => Pixel(On(turn.Angle)),
            GizmoScaling scale => Pixel(Vector3.UnitX * (length * scale.Factors.X)),
            _ => throw new InvalidOperationException(),
        };
        ReadOnlySpan<Vector2> ticks = readout.Ticks;
        float nearest = float.MaxValue;
        for (int index = 0; index + 1 < ticks.Length; index += 2)
        {
            nearest = MathF.Min(nearest, Vector2.Distance((ticks[index] + ticks[index + 1]) * 0.5f, value));
        }

        Assert.True(nearest < 2f, $"{readout.Text}: the nearest mark is {nearest} pixels from the value.");
    }

    [Fact]
    public void ASectorThatCannotBeDrawn_LeavesNoWholeDisc()
    {
        var gizmo = NewGizmo(GizmoMode.Rotate);
        float length = AxisLength(gizmo);
        Vector3 At(float angle) => new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0f) * length;
        const float Start = MathHelper.PiOver4;
        var readout = Press(gizmo, At(Start), GizmoHandle.Z);
        for (int step = 1; step <= 20; step++)
        {
            Move(gizmo, readout, Pixel(At(Start + MathHelper.ToRadians(410f) * step / 20f)));
        }

        // A camera that the ring passes just behind, halfway between two points of the whole disc: the disc projects, and the
        // sector of the rest, whose points are closer together, does not.
        Vector3 out14 = Vector3.Normalize(At(Start + MathHelper.ToRadians(14.0625f)));
        Vector3 eye = out14 * length * 0.9994f;
        var grazing = new GizmoCamera(
            Matrix.CreateLookAt(eye, eye - out14, Vector3.UnitZ),
            Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, View.AspectRatio, 0.01f, 100f),
            View);
        readout.BuildMarks(gizmo, in grazing);

        Assert.Empty(readout.Sector.ToArray());
        Assert.Empty(readout.FullDisc.ToArray());
    }

    [Theory]
    [InlineData(410f, "+410.0°", 50f)]
    [InlineData(-725f, "-725.0°", -5f)]
    public void ATurnOfMoreThanOne_ShowsTheWholeAngle_TheWholeDiscAndTheRest(float degrees, string text, float rest)
    {
        var gizmo = NewGizmo(GizmoMode.Rotate);
        float length = AxisLength(gizmo);
        Vector3 At(float angle) => new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0f) * length;
        const float Start = MathHelper.PiOver4;
        var readout = Press(gizmo, At(Start), GizmoHandle.Z);

        for (int step = 1; step <= 20; step++)
        {
            Move(gizmo, readout, Pixel(At(Start + MathHelper.ToRadians(degrees) * step / 20f)));
        }

        Assert.Equal(text, readout.Text);
        Assert.NotEmpty(readout.FullDisc.ToArray());
        Vector2 end = readout.Sector[^1];
        Assert.True(Vector2.Distance(Pixel(At(Start + MathHelper.ToRadians(rest))), end) < 2f);
    }

    [Fact]
    public void ASnappedValue_IsTheAppliedOne_WithItsSteps_UnlessTheyAreTooClose()
    {
        var gizmo = NewGizmo(GizmoMode.Translate);
        gizmo.SnapEnabled = true;
        gizmo.TranslationStep = 1f;
        Vector3 on = Vector3.UnitX * (AxisLength(gizmo) * 0.6f);
        var readout = Press(gizmo, on, GizmoHandle.X);

        Move(gizmo, readout, Pixel(on + Vector3.UnitX * 2.4f));

        Assert.Equal("+2.00", readout.Text);
        Assert.Equal((2 * GizmoReadout.TicksEachSide + 1) * 2, readout.Ticks.Length);

        gizmo.EndGesture();
        gizmo.Clear();
        gizmo.Add(new Item());
        gizmo.TranslationStep = 0.01f;
        readout = Press(gizmo, on, GizmoHandle.X);
        Move(gizmo, readout, Pixel(on + Vector3.UnitX * 2f));
        Assert.Empty(readout.Ticks.ToArray());
    }

    [Fact]
    public void AScale_ShowsItsFactor_AndTheHandleFollowsIt()
    {
        var gizmo = NewGizmo(GizmoMode.NonUniformScale);
        float length = AxisLength(gizmo);
        Vector3 on = Vector3.UnitX * (length * 0.6f);
        var readout = Press(gizmo, on, GizmoHandle.X);

        Move(gizmo, readout, Pixel(on + Vector3.UnitX * (length * 0.25f)));

        Assert.Equal("x1.25", readout.Text);
        var layout = new GizmoLayout();
        gizmo.Build(layout, in Camera);
        Assert.Equal(GizmoHandle.X, layout.Pick(Pixel(Vector3.UnitX * (length * 1.2f))));
    }

    [Fact]
    public void AScaleOnAPlane_ShowsTwoFactors_AndOneInUniformMode()
    {
        foreach ((GizmoMode mode, string text) in new[]
        {
            (GizmoMode.NonUniformScale, "X x1.50  Y x1.25"),
            (GizmoMode.UniformScale, "x1.38"),
        })
        {
            var gizmo = NewGizmo(mode);
            float length = AxisLength(gizmo);
            Vector3 on = new Vector3(1f, 1f, 0f) * (length * 0.32f);
            var readout = Press(gizmo, on, GizmoHandle.XY);

            Move(gizmo, readout, Pixel(on + new Vector3(0.5f, 0.25f, 0f) * length));

            Assert.Equal(text, readout.Text);
        }
    }

    [Theory]
    [InlineData(500f, 500f, 516f, 516f)]
    [InlineData(1900f, 500f, 1804f, 516f)]
    [InlineData(500f, 1070f, 516f, 1024f)]
    [InlineData(1900f, 1070f, 1804f, 1024f)]
    public void TheLabel_TakesTheFirstCornerThatFits(float x, float y, float expectedX, float expectedY)
        => Assert.Equal(new Vector2(expectedX, expectedY), new GizmoReadout().Place(new Vector2(x, y), Label, Screen, null, GizmoHandle.None));

    [Fact]
    public void InAViewTooSmall_TheLabelStaysInside()
        => Assert.Equal(Vector2.Zero, new GizmoReadout().Place(new Vector2(20f, 10f), Label, new Vector2(60f, 20f), null, GizmoHandle.None));

    [Fact]
    public void TheLabel_LeavesTheHeldHandleUncovered()
    {
        var gizmo = NewGizmo(GizmoMode.Translate);
        var layout = new GizmoLayout();
        gizmo.Build(layout, in Camera);
        Vector2 pointer = Pixel(Vector3.UnitX * (layout.AxisLength * 0.5f)) + new Vector2(0f, -20f);

        Vector2 place = new GizmoReadout().Place(pointer, Label, Screen, layout, GizmoHandle.X);

        Assert.True(place.Y < pointer.Y, "below the pointer the label covers the axis");
    }

    [Fact]
    public void AValueThatDoesNotChange_AllocatesNothing()
    {
        var gizmo = NewGizmo(GizmoMode.Translate);
        gizmo.SnapEnabled = true;
        Vector3 on = Vector3.UnitX * (AxisLength(gizmo) * 0.6f);
        var readout = Press(gizmo, on, GizmoHandle.X);
        Vector2 pointer = Pixel(on + Vector3.UnitX * 6f);
        Move(gizmo, readout, pointer);
        Move(gizmo, readout, pointer);

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 100; frame++)
        {
            Move(gizmo, readout, pointer);
            readout.Place(pointer, Label, Screen, null, GizmoHandle.None);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
