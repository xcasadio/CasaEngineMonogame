#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// ADR-0433: a drag of the gizmo stays finite, continuous and in proportion to the screen when the axis points at the camera or
/// the plane is seen from its edge. No graphics device: the gizmo is moved, never drawn.
/// </summary>
public sealed class GizmoGrazingAngleTests
{
    private const float EyeDistance = 10f;
    private const float FieldOfView = MathHelper.PiOver4;

    /// <summary>1 / sin(10 degrees) is 5.76; the rest is the perspective over the pixels of the move.</summary>
    private const float MaxGain = 6.5f;

    private static readonly Viewport View = new(0, 0, 1920, 1080);
    private static readonly Vector2 Centre = new(960f, 540f);
    private static readonly float PixelSize = 2f * EyeDistance * MathF.Tan(FieldOfView / 2f) / View.Height;
    private static readonly float[] Angles = [90f, 60f, 45f, 30f, 20f, 12f, 9f, 5f, 2f, 1f, 0.5f, 0.1f, 0.01f, 0f];
    private static readonly float[] Turns = [0f, 37f, 90f, 200f];

    private readonly ITestOutputHelper _output;

    public GizmoGrazingAngleTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private sealed class Item : ITransformable
    {
        public Vector3 Position { get; set; }

        public Vector3 Scale { get; set; } = Vector3.One;

        public Quaternion Orientation { get; set; } = Quaternion.Identity;

        public Vector3 Forward => Vector3.Transform(Vector3.Forward, Orientation);

        public Vector3 Up => Vector3.Transform(Vector3.Up, Orientation);

        public BoundingBox BoundingBox => new(Position - Vector3.One, Position + Vector3.One);
    }

    /// <summary>A gizmo on one object, with a camera that looks at it and a simulated mouse.</summary>
    private sealed class Scene
    {
        private readonly Gizmo _gizmo;
        private readonly ITransformable _item;

        public Scene(ITransformable item, GizmoMode mode = GizmoMode.Translate, TransformSpace space = TransformSpace.World)
        {
            _item = item;
            // The constructor needs the effects of a graphics device; a drag does not.
            _gizmo = (Gizmo)RuntimeHelpers.GetUninitializedObject(typeof(Gizmo));
            SetField("_selection", new List<ITransformable>());
            SetField("_rotationMatrix", Matrix.Identity);
            SetField("_rotationDelta", Matrix.Identity);
            SetField("_isActive", true);
            typeof(Gizmo).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_gizmo, null);
            _gizmo.SceneWorld = Matrix.Identity;
            _gizmo.ActiveViewport = View;
            _gizmo.ActivePivot = PivotType.SelectionCenter;
            _gizmo.ActiveMode = mode;
            _gizmo.ActiveSpace = space;
            _gizmo.TranslateEvent += (target, e) => target.Position += (Vector3)e.Value;
            _gizmo.ScaleEvent += (target, e) => target.Scale += (Vector3)e.Value;
            _gizmo.AddToSelection(item);
        }

        public Gizmo Gizmo => _gizmo;

        /// <summary>The camera is at <paramref name="toEye"/> (a direction) from the object, which is at the centre of the view.</summary>
        public void LookFrom(Vector3 toEye, bool isOrthographic = false)
        {
            Vector3 eye = _item.Position + Vector3.Normalize(toEye) * EyeDistance;
            Vector3 up = MathF.Abs(Vector3.Normalize(toEye).Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY;
            float height = PixelSize * View.Height;
            _gizmo.UpdateCameraProperties(
                Matrix.CreateLookAt(eye, _item.Position, up),
                isOrthographic
                    ? Matrix.CreateOrthographic(height * View.AspectRatio, height, 0.1f, 1000f)
                    : Matrix.CreatePerspectiveFieldOfView(FieldOfView, View.AspectRatio, 0.1f, float.PositiveInfinity),
                eye);
            _gizmo.RefreshPresentation();
        }

        public void Press(GizmoAxis axis, Vector2 pointer)
        {
            Update(pointer, ButtonState.Released);
            _gizmo.ActiveAxis = axis;
            _gizmo.StartDrag(pointer);
            Update(pointer, ButtonState.Pressed);
        }

        public void MoveTo(Vector2 pointer) => Update(pointer, ButtonState.Pressed);

        public void Update(Vector2 pointer, ButtonState left)
            => _gizmo.Update(
                FrameTime,
                default,
                new MouseState((int)pointer.X, (int)pointer.Y, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released));

        private static readonly GameTime FrameTime = new(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 60.0));

        private void SetField(string name, object value)
            => typeof(Gizmo).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_gizmo, value);
    }

    private static bool IsPlane(GizmoAxis axis) => axis is GizmoAxis.XY or GizmoAxis.YZ or GizmoAxis.ZX;

    /// <summary>The axis itself, or the normal of the plane.</summary>
    private static Vector3 DirectionOf(GizmoAxis axis) => axis switch
    {
        GizmoAxis.X or GizmoAxis.YZ => Vector3.UnitX,
        GizmoAxis.Y or GizmoAxis.ZX => Vector3.UnitY,
        _ => Vector3.UnitZ,
    };

    /// <summary>The direction to the eye at <paramref name="degrees"/> from the axis, or above the plane.</summary>
    private static Vector3 ToEye(GizmoAxis axis, float degrees, float turnDegrees)
    {
        Vector3 direction = DirectionOf(axis);
        var side = new Vector3(direction.Z, direction.X, direction.Y);
        side = Vector3.Transform(side, Quaternion.CreateFromAxisAngle(direction, MathHelper.ToRadians(turnDegrees)));
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(degrees));
        return IsPlane(axis) ? direction * sin + side * cos : direction * cos + side * sin;
    }

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    /// <summary>The move of the object for a move of the pointer, in pixels of the distance of the object, at worst over eight directions.</summary>
    private static float WorstGain(GizmoAxis axis, GizmoMode mode, TransformSpace space, bool isOrthographic, float degrees, float turn, int pixels)
    {
        float worst = 0f;
        for (int direction = 0; direction < 8; direction++)
        {
            Quaternion orientation = space == TransformSpace.Local ? Quaternion.CreateFromYawPitchRoll(0.7f, 0.2f, -0.4f) : Quaternion.Identity;
            var item = new Item { Position = new Vector3(3f, 2f, -4f), Orientation = orientation };
            Vector3 start = item.Position;
            var scene = new Scene(item, mode, space);
            scene.LookFrom(Vector3.Transform(ToEye(axis, degrees, turn), orientation), isOrthographic);
            scene.Press(axis, Centre);

            (float sin, float cos) = MathF.SinCos(direction * MathHelper.PiOver4);
            var move = new Vector2(MathF.Round(cos * pixels), MathF.Round(sin * pixels));
            scene.MoveTo(Centre + move);

            Vector3 change = mode == GizmoMode.Translate ? item.Position - start : item.Scale - Vector3.One;
            float gain = change.Length() / (move.Length() * PixelSize);
            worst = IsFinite(change) ? MathF.Max(worst, gain) : float.PositiveInfinity;
        }

        return worst;
    }

    [Theory]
    [CombinatorialGizmo]
    public void AMoveOfAFewPixels_StaysInProportionAtEveryAngle(GizmoAxis axis, GizmoMode mode, TransformSpace space, bool isOrthographic)
    {
        float worst = 0f;
        foreach (float degrees in Angles)
        {
            float worstAtAngle = 0f;
            foreach (float turn in Turns)
            {
                worstAtAngle = MathF.Max(worstAtAngle, WorstGain(axis, mode, space, isOrthographic, degrees, turn, 3));
                worstAtAngle = MathF.Max(worstAtAngle, WorstGain(axis, mode, space, isOrthographic, degrees, turn, 10));
            }

            _output.WriteLine($"{axis} {mode} {space} {(isOrthographic ? "ortho" : "persp")} {degrees,6} deg: x{worstAtAngle:0.##}");
            worst = MathF.Max(worst, worstAtAngle);
        }

        Assert.True(worst < MaxGain, $"The object moved {worst} times the pointer.");
    }

    /// <summary>The axes and planes in both projections and both spaces, for a translation and a scale.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    private sealed class CombinatorialGizmoAttribute : Xunit.Sdk.DataAttribute
    {
        public override IEnumerable<object[]> GetData(MethodInfo testMethod)
        {
            foreach (GizmoAxis axis in new[] { GizmoAxis.X, GizmoAxis.Y, GizmoAxis.Z, GizmoAxis.XY, GizmoAxis.YZ, GizmoAxis.ZX })
            {
                foreach (bool isOrthographic in new[] { false, true })
                {
                    yield return [axis, GizmoMode.Translate, TransformSpace.World, isOrthographic];
                    yield return [axis, GizmoMode.Translate, TransformSpace.Local, isOrthographic];
                    yield return [axis, GizmoMode.NonUniformScale, TransformSpace.World, isOrthographic];
                }
            }
        }
    }

    [Theory]
    [InlineData(GizmoAxis.X, 0f, 1f, 0f)]
    [InlineData(GizmoAxis.Y, 0f, 0f, 1f)]
    [InlineData(GizmoAxis.Z, 0f, 1f, 0f)]
    public void AnAxisAcrossTheView_FollowsThePointerWhenItsUsualPlaneIsSeenFromTheEdge(GizmoAxis axis, float x, float y, float z)
    {
        var item = new Item();
        var scene = new Scene(item);
        scene.LookFrom(new Vector3(x, y, z));
        Vector3 along = View.Project(DirectionOf(axis), ProjectionOf(scene), ViewOf(scene), Matrix.Identity);
        Vector2 step = Vector2.Normalize(new Vector2(along.X, along.Y) - Centre) * 50f;
        scene.Press(axis, Centre);

        scene.MoveTo(Centre + step);

        Assert.True(Vector3.Distance(DirectionOf(axis) * 50f * PixelSize, item.Position) < 1e-3f, $"Moved {item.Position}.");
    }

    [Theory]
    [InlineData(GizmoAxis.X, 45f)]
    [InlineData(GizmoAxis.Y, 45f)]
    [InlineData(GizmoAxis.Z, 45f)]
    [InlineData(GizmoAxis.XY, 30f)]
    [InlineData(GizmoAxis.YZ, 30f)]
    [InlineData(GizmoAxis.ZX, 30f)]
    [InlineData(GizmoAxis.ZX, 11f)]
    [InlineData(GizmoAxis.ZX, 5f)]
    [InlineData(GizmoAxis.X, 5f)]
    [InlineData(GizmoAxis.X, 0f)]
    public void ADragAcrossTheWholeView_IsContinuousBoundedAndReversible(GizmoAxis axis, float degrees)
    {
        var item = new Item();
        var scene = new Scene(item);
        scene.LookFrom(ToEye(axis, degrees, 37f));
        scene.Press(axis, Centre);

        Vector3 eye = Matrix.Invert(ViewOf(scene)).Translation;
        float widestStep = 0f;
        float farthest = 0f;
        Vector3 previous = item.Position;
        foreach (Vector2 corner in new[] { new Vector2(960f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1079f), new Vector2(1919f, 1079f), new Vector2(1919f, 0f), Centre })
        {
            foreach (Vector2 pointer in PixelsTo(corner))
            {
                scene.MoveTo(pointer);
                Assert.True(IsFinite(item.Position));
                // A step in pixels of the place the object has reached.
                float reached = MathF.Max(EyeDistance, Vector3.Distance(eye, previous));
                widestStep = MathF.Max(widestStep, Vector3.Distance(previous, item.Position) / (PixelSize * reached / EyeDistance));
                farthest = MathF.Max(farthest, item.Position.Length());
                previous = item.Position;
            }
        }

        _output.WriteLine($"{axis} {degrees} deg: widest step x{widestStep:0.##}, farthest {farthest:0.##}");
        // 1 / sin(5 degrees) is 11.5, at the distance of the object and across a diagonal step.
        Assert.True(widestStep < 13f, $"A step of one pixel moved the object {widestStep} pixels.");
        Assert.True(farthest < 12.5f * EyeDistance, $"The object went {farthest} away.");
        Assert.True(item.Position.Length() < 0.01f, $"Back at the start, the object is at {item.Position}.");
    }

    private Vector2 _pointer = Centre;

    private IEnumerable<Vector2> PixelsTo(Vector2 end)
    {
        Vector2 start = _pointer;
        int steps = (int)MathF.Max(MathF.Abs(end.X - start.X), MathF.Abs(end.Y - start.Y));
        for (int step = 1; step <= steps; step++)
        {
            _pointer = Vector2.Lerp(start, end, step / (float)steps);
            _pointer = new Vector2(MathF.Round(_pointer.X), MathF.Round(_pointer.Y));
            yield return _pointer;
        }
    }

    [Theory]
    [InlineData(GizmoAxis.X, 2)]
    [InlineData(GizmoAxis.Y, 0)]
    [InlineData(GizmoAxis.Z, 0)]
    [InlineData(GizmoAxis.XY, 2)]
    [InlineData(GizmoAxis.YZ, 0)]
    [InlineData(GizmoAxis.ZX, 1)]
    public void AtOrdinaryAngles_TheDragStaysOnTheUsualPlane(GizmoAxis axis, int normal)
    {
        foreach (Vector3 toEye in new[] { new Vector3(5f, 6f, 7f), new Vector3(-4f, 3f, 6f), new Vector3(2f, 2f, -8f) })
        {
            var start = new Vector3(3f, 2f, -4f);
            var item = new Item { Position = start };
            var scene = new Scene(item);
            scene.LookFrom(toEye);
            scene.Press(axis, Centre);
            Vector2 pointer = Centre + new Vector2(70f, -45f);
            scene.MoveTo(pointer);

            Ray ray = GizmoRay.FromScreen(pointer, View, ViewOf(scene), ProjectionOf(scene));
            float distance = normal switch
            {
                0 => (start.X - ray.Position.X) / ray.Direction.X,
                1 => (start.Y - ray.Position.Y) / ray.Direction.Y,
                _ => (start.Z - ray.Position.Z) / ray.Direction.Z,
            };
            Vector3 hit = ray.Position + ray.Direction * distance - start;
            Vector3 expected = axis switch
            {
                GizmoAxis.X => new Vector3(hit.X, 0f, 0f),
                GizmoAxis.Y => new Vector3(0f, hit.Y, 0f),
                GizmoAxis.Z => new Vector3(0f, 0f, hit.Z),
                GizmoAxis.XY => new Vector3(hit.X, hit.Y, 0f),
                GizmoAxis.YZ => new Vector3(0f, hit.Y, hit.Z),
                _ => new Vector3(hit.X, 0f, hit.Z),
            };
            Assert.True(Vector3.Distance(expected, item.Position - start) < 1e-4f, $"Expected {expected}, got {item.Position - start}.");
        }
    }

    [Fact]
    public void ChangingTheSpaceDuringADrag_MovesNothing()
    {
        var item = new Item { Position = new Vector3(3f, 2f, -4f), Orientation = Quaternion.CreateFromYawPitchRoll(0.7f, 0.2f, -0.4f) };
        var scene = new Scene(item);
        scene.LookFrom(new Vector3(5f, 6f, 7f));
        scene.Press(GizmoAxis.X, Centre);
        Vector2 pointer = Centre + new Vector2(40f, 0f);
        scene.MoveTo(pointer);
        Vector3 reached = item.Position;

        scene.Gizmo.ActiveSpace = TransformSpace.Local;
        scene.MoveTo(pointer);
        scene.MoveTo(pointer);

        Assert.Equal(reached, item.Position);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0f)]
    public void AChildEntityOnAnAxisSeenFromItsEnd_StaysInProportion(float degrees)
    {
        var parent = new Entity { RootComponent = new TransformComponent { LocalPosition = new Vector3(20f, 0f, 5f) } };
        var child = new Entity { RootComponent = new TransformComponent { LocalPosition = new Vector3(1f, 2f, 3f) } };
        parent.AddChild(child);
        var item = new GizmoTransformableAdapter(child.RootComponent!);
        Vector3 start = item.Position;
        var scene = new Scene(item);
        scene.LookFrom(ToEye(GizmoAxis.X, degrees, 37f));
        scene.Press(GizmoAxis.X, Centre);

        scene.MoveTo(Centre + new Vector2(3f, 3f));

        Assert.True(Vector3.Distance(start, item.Position) < MaxGain * 4.3f * PixelSize, $"Moved {item.Position - start}.");
        Assert.Equal(new Vector3(20f, 0f, 5f), parent.RootComponent!.Position);
    }

    [Theory]
    [InlineData(45f)]
    [InlineData(1f)]
    public void AFrameOfADrag_AllocatesNothing(float degrees)
    {
        var scene = new Scene(new Item());
        // A step that is never reached: the event of a move, which allocates its arguments, is not raised.
        scene.Gizmo.SnapEnabled = true;
        scene.Gizmo.TranslationSnapValue = 1e6f;
        scene.LookFrom(ToEye(GizmoAxis.ZX, degrees, 37f));
        scene.Press(GizmoAxis.ZX, Centre);
        for (int frame = 0; frame < 50; frame++)
        {
            scene.MoveTo(Centre + new Vector2(frame, -frame * 5f));
        }

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 50; frame++)
        {
            scene.MoveTo(Centre + new Vector2(frame, -frame * 5f));
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static Matrix ViewOf(Scene scene) => (Matrix)FieldOf(scene, "_view");

    private static Matrix ProjectionOf(Scene scene) => (Matrix)FieldOf(scene, "_projection");

    private static object FieldOf(Scene scene, string name)
        => typeof(Gizmo).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(scene.Gizmo)!;
}
