#nullable enable
using System;
using System.Globalization;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>
/// What a view tells during a gesture (D5): the text of the label, its place, and the marks drawn with the gizmo, in pixels of the
/// viewport. No graphics device. No allocation while the value shown does not change.
/// </summary>
internal sealed class GizmoReadout
{
    /// <summary>Steps marked on each side of the value.</summary>
    public const int TicksEachSide = 10;

    /// <summary>Steps closer than this on the screen, in pixels, are not marked.</summary>
    public const float MinTickSpacing = 6f;

    private const float TickHalfLength = 5f;
    private const float LabelOffset = 16f;
    private const float StartRadius = 5f;
    private const int SectorSegments = 64;

    private readonly Vector2[] _sector = new Vector2[SectorSegments + 2];
    private readonly Vector2[] _fullDisc = new Vector2[SectorSegments + 1];
    private readonly Vector2[] _ticks = new Vector2[3 * (2 * TicksEachSide + 1) * 2];

    private GizmoGesture? _gesture;
    private (long, long, long, long) _shown;
    private int _corner;
    private Vector3 _arm;
    private int _sectorCount;
    private int _fullDiscCount;
    private int _tickCount;
    private bool _precise;

    public string Text { get; private set; } = string.Empty;

    /// <summary>True for a move: a circle at the old place and a dashed line to the new one.</summary>
    public bool HasLine { get; private set; }

    public Vector2 LineStart { get; private set; }

    public Vector2 LineEnd { get; private set; }

    public float StartCircleRadius => StartRadius;

    /// <summary>The sector of a turn: the centre, then the arc. Empty for the other gestures.</summary>
    public ReadOnlySpan<Vector2> Sector => _sector.AsSpan(0, _sectorCount);

    /// <summary>The whole disc, from more than one turn.</summary>
    public ReadOnlySpan<Vector2> FullDisc => _fullDisc.AsSpan(0, _fullDiscCount);

    /// <summary>The marks of the steps, two points for each.</summary>
    public ReadOnlySpan<Vector2> Ticks => _ticks.AsSpan(0, _tickCount);

    /// <summary>Reads the value of the gesture in progress. A new gesture starts again from nothing.</summary>
    public void Update(TransformGizmo gizmo, in GizmoCamera camera, bool precise)
    {
        GizmoGesture? gesture = gizmo.Gesture;
        if (gesture == null)
        {
            Clear();
            return;
        }

        _precise = precise;
        bool isNew = !ReferenceEquals(gesture, _gesture);
        if (isNew)
        {
            _gesture = gesture;
            _corner = 0;
            _sectorCount = 0;
            _fullDiscCount = 0;
            _tickCount = 0;
            HasLine = false;
            if (gesture is GizmoRotation rotation)
            {
                _arm = PressArm(rotation, in camera, RingRadius(gizmo, rotation));
            }
        }

        switch (gesture)
        {
            case GizmoTranslation translation:
                WriteTranslation(translation, gizmo.Is2d, isNew);
                break;

            case GizmoRotation rotation:
                float degrees = MathHelper.ToDegrees(rotation.Angle);
                if (Changed(isNew, (Rounded(degrees, 10f), 0, 0, 0)))
                {
                    Text = Signed(degrees, "0.0") + "°";
                }

                break;

            case GizmoScaling scaling:
                WriteScale(scaling, gizmo.Is2d, isNew);
                break;
        }
    }

    public void Clear()
    {
        _gesture = null;
        _sectorCount = 0;
        _fullDiscCount = 0;
        _tickCount = 0;
        HasLine = false;
        Text = string.Empty;
    }

    /// <summary>The marks of the gesture for the camera of the frame.</summary>
    public void BuildMarks(TransformGizmo gizmo, in GizmoCamera camera)
    {
        _sectorCount = 0;
        _fullDiscCount = 0;
        _tickCount = 0;
        HasLine = false;
        GizmoGesture? gesture = gizmo.Gesture;
        if (gesture == null || !ReferenceEquals(gesture, _gesture))
        {
            return;
        }

        switch (gesture)
        {
            case GizmoTranslation translation:
                BuildLine(translation, in camera);
                break;

            case GizmoRotation rotation:
                BuildSector(gizmo, rotation, in camera);
                break;

            case GizmoScaling scaling:
                BuildScaleTicks(gizmo, scaling, in camera);
                break;
        }
    }

    /// <summary>
    /// The top left corner of the label: below and right of the pointer, or else the first other corner that fits in the view and
    /// covers neither the held handle nor the start mark. The corner is kept while it suits.
    /// </summary>
    /// <param name="layout">The gizmo as it was drawn, or null.</param>
    public Vector2 Place(Vector2 pointer, Vector2 size, Vector2 view, GizmoLayout? layout, GizmoHandle held)
    {
        if (!Suits(_corner, pointer, size, view, layout, held))
        {
            int found = -1;
            for (int corner = 0; corner < 4 && found < 0; corner++)
            {
                if (Suits(corner, pointer, size, view, layout, held))
                {
                    found = corner;
                }
            }

            for (int corner = 0; corner < 4 && found < 0; corner++)
            {
                if (Fits(Corner(corner, pointer, size), size, view))
                {
                    found = corner;
                }
            }

            _corner = Math.Max(found, 0);
        }

        Vector2 place = Corner(_corner, pointer, size);
        return new Vector2(
            MathF.Max(0f, MathF.Min(place.X, view.X - size.X)),
            MathF.Max(0f, MathF.Min(place.Y, view.Y - size.Y)));
    }

    private static Vector2 Corner(int corner, Vector2 pointer, Vector2 size) => new(
        corner is 1 or 3 ? pointer.X - LabelOffset - size.X : pointer.X + LabelOffset,
        corner >= 2 ? pointer.Y - LabelOffset - size.Y : pointer.Y + LabelOffset);

    private static bool Fits(Vector2 place, Vector2 size, Vector2 view)
        => place.X >= 0f && place.Y >= 0f && place.X + size.X <= view.X && place.Y + size.Y <= view.Y;

    private bool Suits(int corner, Vector2 pointer, Vector2 size, Vector2 view, GizmoLayout? layout, GizmoHandle held)
    {
        Vector2 place = Corner(corner, pointer, size);
        if (!Fits(place, size, view))
        {
            return false;
        }

        Vector2 far = place + size;
        if (HasLine && LineStart.X >= place.X - StartRadius && LineStart.X <= far.X + StartRadius
            && LineStart.Y >= place.Y - StartRadius && LineStart.Y <= far.Y + StartRadius)
        {
            return false;
        }

        if (layout == null || held == GizmoHandle.None)
        {
            return true;
        }

        ReadOnlySpan<GizmoShape> shapes = layout.Shapes;
        for (int index = 0; index < shapes.Length; index++)
        {
            ref readonly GizmoShape shape = ref shapes[index];
            if (shape.Handle != held)
            {
                continue;
            }

            ReadOnlySpan<Vector2> points = layout.Points.Slice(shape.First, shape.Count);
            for (int point = 0; point < points.Length; point++)
            {
                Vector2 from = points[point];
                Vector2 to = points[(point + 1) % points.Length];
                if (shape.Kind == GizmoShapeKind.Line && point == points.Length - 1)
                {
                    to = from;
                }

                if (Crosses(from, to, place, far))
                {
                    return false;
                }
            }
        }

        return true;
    }

    // Whether a segment goes through a rectangle.
    private static bool Crosses(Vector2 from, Vector2 to, Vector2 min, Vector2 max)
    {
        float enter = 0f;
        float leave = 1f;
        Vector2 way = to - from;
        return Clip(-way.X, from.X - min.X, ref enter, ref leave)
            && Clip(way.X, max.X - from.X, ref enter, ref leave)
            && Clip(-way.Y, from.Y - min.Y, ref enter, ref leave)
            && Clip(way.Y, max.Y - from.Y, ref enter, ref leave);
    }

    private static bool Clip(float direction, float room, ref float enter, ref float leave)
    {
        if (direction == 0f)
        {
            return room >= 0f;
        }

        float at = room / direction;
        if (direction < 0f)
        {
            enter = MathF.Max(enter, at);
        }
        else
        {
            leave = MathF.Min(leave, at);
        }

        return enter <= leave;
    }

    private static long Rounded(float value, float scale) => (long)MathF.Round(value * scale);

    private static string Signed(float value, string digits)
        => value.ToString("+" + digits + ";-" + digits + ";" + digits, CultureInfo.InvariantCulture);

    private static string Ratio(float value) => "x" + value.ToString("0.00", CultureInfo.InvariantCulture);

    private bool Changed(bool isNew, (long, long, long, long) values)
    {
        if (!isNew && values == _shown)
        {
            return false;
        }

        _shown = values;
        return true;
    }

    private void WriteTranslation(GizmoTranslation gesture, bool is2d, bool isNew)
    {
        Vector3 delta = gesture.Delta;
        float x = Vector3.Dot(delta, gesture.Axes.Right);
        float y = Vector3.Dot(delta, gesture.Axes.Up);
        float z = Vector3.Dot(delta, gesture.Axes.Backward);
        float distance = delta.Length();
        if (!Changed(isNew, (Rounded(x, 100f), Rounded(y, 100f), Rounded(z, 100f), Rounded(distance, 100f))))
        {
            return;
        }

        const string Digits = "0.00";
        string values = gesture.Handle switch
        {
            GizmoHandle.X => Signed(x, Digits),
            GizmoHandle.Y => Signed(y, Digits),
            GizmoHandle.Z => Signed(z, Digits),
            GizmoHandle.XY => $"X {Signed(x, Digits)}  Y {Signed(y, Digits)}",
            GizmoHandle.YZ => $"Y {Signed(y, Digits)}  Z {Signed(z, Digits)}",
            GizmoHandle.ZX => $"X {Signed(x, Digits)}  Z {Signed(z, Digits)}",

            // The plane of the camera: its move has a part on each axis of the gizmo.
            _ => is2d
                ? $"X {Signed(x, Digits)}  Y {Signed(y, Digits)}"
                : $"X {Signed(x, Digits)}  Y {Signed(y, Digits)}  Z {Signed(z, Digits)}",
        };

        Text = gesture.Handle is GizmoHandle.X or GizmoHandle.Y or GizmoHandle.Z
            ? values
            : values + "\n" + distance.ToString(Digits, CultureInfo.InvariantCulture);
    }

    private void WriteScale(GizmoScaling gesture, bool is2d, bool isNew)
    {
        Vector3 factors = gesture.Factors;
        if (!Changed(isNew, (Rounded(factors.X, 100f), Rounded(factors.Y, 100f), Rounded(factors.Z, 100f), 0)))
        {
            return;
        }

        if (gesture.IsUniform)
        {
            Text = Ratio(factors.X);
            return;
        }

        Text = gesture.Handle switch
        {
            GizmoHandle.X => Ratio(factors.X),
            GizmoHandle.Y => Ratio(factors.Y),
            GizmoHandle.Z => Ratio(factors.Z),
            GizmoHandle.XY => $"X {Ratio(factors.X)}  Y {Ratio(factors.Y)}",
            GizmoHandle.YZ => $"Y {Ratio(factors.Y)}  Z {Ratio(factors.Z)}",
            _ => $"X {Ratio(factors.X)}  Z {Ratio(factors.Z)}",
        };
    }

    private void BuildLine(GizmoTranslation gesture, in GizmoCamera camera)
    {
        if (!camera.TryProject(gesture.Pivot, out Vector2 start) || !camera.TryProject(gesture.Pivot + gesture.Delta, out Vector2 end))
        {
            return;
        }

        HasLine = true;
        LineStart = start;
        LineEnd = end;
        GizmoSnap snap = gesture.Snap;
        if (!snap.Enabled)
        {
            return;
        }

        bool onGrid = snap.Grid && gesture.Space == TransformSpace.World;
        float step = snap.TranslationStep * (_precise ? GizmoPrecision.Factor : 1f);
        GizmoHandle handle = gesture.Handle;
        if (handle is GizmoHandle.X or GizmoHandle.XY or GizmoHandle.ZX or GizmoHandle.Center)
        {
            AddLineTicks(gesture, in camera, gesture.Axes.Right, gesture.StepBase.X, step, onGrid);
        }

        if (handle is GizmoHandle.Y or GizmoHandle.XY or GizmoHandle.YZ or GizmoHandle.Center)
        {
            AddLineTicks(gesture, in camera, gesture.Axes.Up, gesture.StepBase.Y, step, onGrid);
        }

        if (handle is GizmoHandle.Z or GizmoHandle.YZ or GizmoHandle.ZX)
        {
            AddLineTicks(gesture, in camera, gesture.Axes.Backward, gesture.StepBase.Z, step, onGrid);
        }
    }

    // The steps along one axis through the old place, around the value reached. With the grid they are the lines of the grid.
    // Without it they are counted as the value is, from where Shift last left it.
    private void AddLineTicks(GizmoTranslation gesture, in GizmoCamera camera, Vector3 axis, float from, float step, bool onGrid)
    {
        if (step <= 0f)
        {
            return;
        }

        float origin = onGrid ? -Vector3.Dot(gesture.Pivot, axis) : from;
        float value = Vector3.Dot(gesture.Delta, axis);
        int nearest = (int)MathF.Round((value - origin) / step);
        if (!camera.TryProject(gesture.Pivot + axis * value, out Vector2 here)
            || !camera.TryProject(gesture.Pivot + axis * (value + step), out Vector2 next))
        {
            return;
        }

        Vector2 way = next - here;
        if (way.LengthSquared() < MinTickSpacing * MinTickSpacing)
        {
            return;
        }

        way.Normalize();
        var across = new Vector2(-way.Y, way.X) * TickHalfLength;
        for (int index = nearest - TicksEachSide; index <= nearest + TicksEachSide; index++)
        {
            if (camera.TryProject(gesture.Pivot + axis * (origin + index * step), out Vector2 pixel))
            {
                AddTick(pixel - across, pixel + across);
            }
        }
    }

    private void BuildScaleTicks(TransformGizmo gizmo, GizmoScaling gesture, in GizmoCamera camera)
    {
        GizmoSnap snap = gesture.Snap;
        Vector3 axis = gesture.Handle switch
        {
            GizmoHandle.X => gesture.Axes.Right,
            GizmoHandle.Y => gesture.Axes.Up,
            GizmoHandle.Z => gesture.Axes.Backward,
            _ => Vector3.Zero,
        };
        if (!snap.Enabled || axis == Vector3.Zero)
        {
            return;
        }

        float factor = gesture.Handle switch
        {
            GizmoHandle.X => gesture.Factors.X,
            GizmoHandle.Y => gesture.Factors.Y,
            _ => gesture.Factors.Z,
        };
        float step = snap.ScaleStepTaken(_precise);
        float from = gesture.Handle switch
        {
            GizmoHandle.X => gesture.StepBase.X,
            GizmoHandle.Y => gesture.StepBase.Y,
            _ => gesture.StepBase.Z,
        };
        float length = gizmo.PressAxisLength;
        if (step <= 0f || !camera.TryProject(gesture.Pivot + axis * (length * factor), out Vector2 here)
            || !camera.TryProject(gesture.Pivot + axis * (length * (factor + step)), out Vector2 next))
        {
            return;
        }

        Vector2 way = next - here;
        if (way.LengthSquared() < MinTickSpacing * MinTickSpacing)
        {
            return;
        }

        way.Normalize();
        var across = new Vector2(-way.Y, way.X) * TickHalfLength;
        int nearest = (int)MathF.Round((factor - 1f - from) / step);
        for (int index = nearest - TicksEachSide; index <= nearest + TicksEachSide; index++)
        {
            float at = 1f + from + index * step;
            if (at > 0f && camera.TryProject(gesture.Pivot + axis * (length * at), out Vector2 pixel))
            {
                AddTick(pixel - across, pixel + across);
            }
        }
    }

    private void BuildSector(TransformGizmo gizmo, GizmoRotation gesture, in GizmoCamera camera)
    {
        float radius = RingRadius(gizmo, gesture);
        if (!camera.TryProject(gesture.Pivot, out Vector2 centre))
        {
            return;
        }

        float angle = gesture.Angle;
        float rest = angle % MathHelper.TwoPi;
        if (MathF.Abs(angle) >= MathHelper.TwoPi)
        {
            for (int index = 0; index <= SectorSegments; index++)
            {
                if (!TryProjectRing(gesture, in camera, radius, index * MathHelper.TwoPi / SectorSegments, out _fullDisc[index]))
                {
                    return;
                }
            }

            _fullDiscCount = SectorSegments + 1;
        }

        _sector[0] = centre;
        for (int index = 0; index <= SectorSegments; index++)
        {
            if (!TryProjectRing(gesture, in camera, radius, rest * index / SectorSegments, out _sector[index + 1]))
            {
                // The disc is filled from the centre that the sector gives.
                _fullDiscCount = 0;
                return;
            }
        }

        _sectorCount = SectorSegments + 2;
        AddRingTicks(gesture, in camera, radius);
    }

    private void AddRingTicks(GizmoRotation gesture, in GizmoCamera camera, float radius)
    {
        GizmoSnap snap = gesture.Snap;
        float step = snap.RotationStep * (_precise ? GizmoPrecision.Factor : 1f);
        if (!snap.Enabled || step <= 0f
            || !TryProjectRing(gesture, in camera, radius, gesture.Angle, out Vector2 here)
            || !TryProjectRing(gesture, in camera, radius, gesture.Angle + step, out Vector2 next)
            || Vector2.DistanceSquared(here, next) < MinTickSpacing * MinTickSpacing
            || !camera.TryProject(gesture.Pivot, out Vector2 centre))
        {
            return;
        }

        float from = gesture.StepBase.X;
        int nearest = (int)MathF.Round((gesture.Angle - from) / step);
        int side = Math.Min(TicksEachSide, (int)(MathF.PI / step));
        for (int index = nearest - side; index <= nearest + side; index++)
        {
            if (TryProjectRing(gesture, in camera, radius, from + index * step, out Vector2 pixel))
            {
                Vector2 outward = pixel - centre;
                if (outward.LengthSquared() > 1e-6f)
                {
                    outward.Normalize();
                    AddTick(pixel - outward * TickHalfLength, pixel + outward * TickHalfLength);
                }
            }
        }
    }

    private void AddTick(Vector2 from, Vector2 to)
    {
        if (_tickCount + 2 <= _ticks.Length)
        {
            _ticks[_tickCount++] = from;
            _ticks[_tickCount++] = to;
        }
    }

    private static float RingRadius(TransformGizmo gizmo, GizmoRotation gesture)
        => gizmo.PressAxisLength * (gesture.Handle == GizmoHandle.ViewRing ? GizmoLayout.ViewRingRadius : 1f);

    private bool TryProjectRing(GizmoRotation gesture, in GizmoCamera camera, float radius, float angle, out Vector2 pixel)
    {
        Vector3 arm = Vector3.Transform(_arm, Quaternion.CreateFromAxisAngle(gesture.Axis, angle));
        return camera.TryProject(gesture.Pivot + arm * radius, out pixel);
    }

    // The direction of the press: the point of the ring seen nearest to the pointer of the press.
    private static Vector3 PressArm(GizmoRotation gesture, in GizmoCamera camera, float radius)
    {
        Vector3 axis = gesture.Axis;
        Vector3 first = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) < 0.9f ? Vector3.Up : Vector3.Right));
        Vector3 second = Vector3.Cross(axis, first);
        Vector3 best = first;
        float nearest = float.MaxValue;
        const int Samples = 360;
        for (int index = 0; index < Samples; index++)
        {
            (float sin, float cos) = MathF.SinCos(index * MathHelper.TwoPi / Samples);
            Vector3 arm = first * cos + second * sin;
            if (camera.TryProject(gesture.Pivot + arm * radius, out Vector2 pixel))
            {
                float distance = Vector2.DistanceSquared(pixel, gesture.PressPixel);
                if (distance < nearest)
                {
                    nearest = distance;
                    best = arm;
                }
            }
        }

        return best;
    }
}
