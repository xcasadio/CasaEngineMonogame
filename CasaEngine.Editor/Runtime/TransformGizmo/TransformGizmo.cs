#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>
/// The state of the gizmo of one view, in one place: mode, space, pivot, snap, the objects it holds, the handle under the pointer
/// and the gesture in progress. It chooses no object and records nothing: its host does. No graphics device; no allocation after
/// the press of a gesture.
/// </summary>
internal sealed class TransformGizmo
{
    private readonly List<ITransformableObject> _selection = [];
    private readonly GizmoLayout _layout = new();

    // Of the gesture in progress: the objects it moves and their pose at the press.
    private readonly List<ITransformableObject> _held = [];
    private readonly List<(Vector3 Position, Quaternion Orientation, Vector3 Scale)> _heldLocals = [];

    // For each of them, the mirror of its parents as a reflection, or null when they mirror nothing.
    private readonly List<Matrix?> _heldMirrors = [];

    /// <summary>The mode the user chose.</summary>
    public GizmoMode Mode { get; set; } = GizmoMode.Translate;

    /// <summary>True while the gizmo holds something that only moves: a handle of a component.</summary>
    public bool IsMoveOnly { get; set; }

    public GizmoMode EffectiveMode => IsMoveOnly ? GizmoMode.Translate : Mode;

    public TransformSpace Space { get; set; } = TransformSpace.World;

    public PivotType Pivot { get; set; } = PivotType.SelectionCenter;

    public bool SnapEnabled { get; set; }

    public bool SnapToGrid { get; set; }

    public float TranslationStep { get; set; } = 5f;

    /// <summary>In degrees.</summary>
    public float RotationStep { get; set; } = 30f;

    public float ScaleStep { get; set; } = 0.5f;

    /// <summary>The length of an axis on the screen, in pixels.</summary>
    public float Size { get; set; } = GizmoLayout.DefaultSize;

    /// <summary>The 2D view: X, Y, XY and one ring around Z.</summary>
    public bool Is2d { get; set; }

    /// <summary>The objects the gizmo works on, the first being the primary one.</summary>
    public IReadOnlyList<ITransformableObject> Selection => _selection;

    /// <summary>The handle under the pointer, <see cref="GizmoHandle.None"/> while a gesture is in progress.</summary>
    public GizmoHandle Hovered { get; set; }

    public GizmoGesture? Gesture { get; private set; }

    /// <summary>The length of an axis in the world at the press of the gesture.</summary>
    public float PressAxisLength { get; private set; }

    public bool Contains(ITransformableObject item)
    {
        for (int index = 0; index < _selection.Count; index++)
        {
            if (ReferenceEquals(_selection[index], item))
            {
                return true;
            }
        }

        return false;
    }

    public void Add(ITransformableObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!Contains(item))
        {
            _selection.Add(item);
        }
    }

    public void Remove(ITransformableObject item) => _selection.Remove(item);

    public void Clear() => _selection.Clear();

    /// <summary>The position of the gizmo. Meaningless with an empty selection.</summary>
    public Vector3 PivotPosition
    {
        get
        {
            if (_selection.Count == 0 || Pivot == PivotType.WorldOrigin)
            {
                return Vector3.Zero;
            }

            if (Pivot == PivotType.ObjectCenter)
            {
                return _selection[0].Position;
            }

            Vector3 sum = Vector3.Zero;
            for (int index = 0; index < _selection.Count; index++)
            {
                sum += _selection[index].Position;
            }

            return sum / _selection.Count;
        }
    }

    /// <summary>
    /// The rotation of the axes of the gizmo: those of the world, or of the first object in local space and for a scale, as it is
    /// drawn under a mirrored parent. In a 2D view, only its turn around Z: a tilted object does not leave its plane.
    /// </summary>
    public Quaternion Axes
    {
        get
        {
            bool isScale = EffectiveMode is GizmoMode.NonUniformScale or GizmoMode.UniformScale;
            if (_selection.Count == 0 || !isScale && Space == TransformSpace.World)
            {
                return Quaternion.Identity;
            }

            ITransformableObject first = _selection[0];
            Quaternion orientation = first.Orientation;
            if (first is SceneComponent component && ParentMirror(component) is { } mirror)
            {
                orientation = DrawnOrientation(component, mirror, orientation);
            }

            if (!Is2d)
            {
                return orientation;
            }

            Vector3 right = Vector3.Transform(Vector3.Right, orientation);
            return right.X * right.X + right.Y * right.Y < 1e-6f
                ? Quaternion.Identity
                : Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(right.Y, right.X));
        }
    }

    /// <summary>The handle under a pointer of the view of the camera, as the gizmo is now.</summary>
    public GizmoHandle Pick(in GizmoCamera camera, Vector2 pointer)
    {
        if (_selection.Count == 0)
        {
            return GizmoHandle.None;
        }

        Build(_layout, in camera);
        return _layout.Pick(pointer);
    }

    /// <summary>The picture of the gizmo for a camera. The selection is not empty.</summary>
    public void Build(GizmoLayout layout, in GizmoCamera camera)
        => layout.Build(
            in camera, PivotPosition, Axes, EffectiveMode, Is2d, Size, Gesture is GizmoScaling scaling ? scaling.Factors : Vector3.One);

    /// <summary>Starts a gesture on the handle under the pointer. False when there is none.</summary>
    public bool TryBeginGesture(in GizmoCamera camera, Vector2 pointer)
    {
        GizmoHandle handle = Pick(in camera, pointer);
        if (handle == GizmoHandle.None)
        {
            return false;
        }

        _held.Clear();
        _heldLocals.Clear();
        _heldMirrors.Clear();
        var poses = new List<GizmoPose>(_selection.Count);
        for (int index = 0; index < _selection.Count; index++)
        {
            ITransformableObject item = _selection[index];
            if (FollowsASelectedAncestor(item))
            {
                continue;
            }

            _held.Add(item);
            poses.Add(GizmoPose.From(item));
            _heldLocals.Add(item is SceneComponent component
                ? (component.LocalPosition, component.LocalOrientation, component.LocalScale)
                : default);
            _heldMirrors.Add(item is SceneComponent placed ? ParentMirror(placed) : null);
        }

        PressAxisLength = _layout.AxisLength;
        Vector3 pivot = PivotPosition;
        Quaternion axes = Axes;
        var snap = new GizmoSnap(SnapEnabled, SnapToGrid, TranslationStep, MathHelper.ToRadians(RotationStep), ScaleStep);
        bool aroundEachOrigin = Pivot == PivotType.ObjectCenter;
        ReadOnlySpan<GizmoPose> start = poses.ToArray();
        Gesture = EffectiveMode switch
        {
            GizmoMode.Translate => new GizmoTranslation(handle, in camera, pointer, pivot, axes, Space, start, snap),
            GizmoMode.Rotate => new GizmoRotation(
                handle, in camera, pointer, pivot, axes, start,
                _layout.AxisLength * (handle == GizmoHandle.ViewRing ? GizmoLayout.ViewRingRadius : 1f), aroundEachOrigin, snap),
            _ => new GizmoScaling(
                handle, in camera, pointer, pivot, axes, start, _layout.AxisLength, _layout.AxisPixels, aroundEachOrigin,
                EffectiveMode == GizmoMode.UniformScale, Is2d, snap),
        };
        Hovered = GizmoHandle.None;
        return true;
    }

    /// <summary>Gives the held objects the poses of the pointer.</summary>
    public void UpdateGesture(in GizmoCamera camera, Vector2 pointer, bool precise)
    {
        if (Gesture == null)
        {
            return;
        }

        Gesture.Update(in camera, pointer, precise);
        for (int index = 0; index < _held.Count; index++)
        {
            Apply(index, Gesture.Start[index], Gesture.Poses[index]);
        }
    }

    /// <summary>Ends the gesture, leaving the objects where they are.</summary>
    public void EndGesture()
    {
        Gesture = null;
        _held.Clear();
    }

    // A value the gesture did not change is given back as it was in the frame of the parent: a round trip through the world
    // would not give the same bits.
    private void Apply(int index, in GizmoPose start, in GizmoPose pose)
    {
        ITransformableObject item = _held[index];
        if (item is SceneComponent component)
        {
            (Vector3 position, Quaternion orientation, Vector3 scale) = _heldLocals[index];
            if (pose.Position == start.Position)
            {
                component.LocalPosition = position;
            }
            else
            {
                component.Position = pose.Position;
            }

            if (pose.Orientation == start.Orientation)
            {
                component.LocalOrientation = orientation;
            }
            else if (_heldMirrors[index] is { } mirror)
            {
                // The turn asked is the one of the object as drawn: seen from the frame of its parents it is mirrored.
                Quaternion turn = pose.Orientation * Quaternion.Inverse(start.Orientation);
                Matrix local = Matrix.CreateFromQuaternion(orientation) * mirror * Matrix.CreateFromQuaternion(turn) * Matrix.Transpose(mirror);
                component.LocalOrientation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(local));
            }
            else
            {
                component.Orientation = pose.Orientation;
            }

            if (pose.Scale == start.Scale)
            {
                component.LocalScale = scale;
            }
            else
            {
                component.Scale = pose.Scale;
            }

            return;
        }

        item.Position = pose.Position;
        item.Orientation = pose.Orientation;
        item.Scale = pose.Scale;
    }

    // The reflection of parents that mirror without stretching unevenly (an odd number of minus signs, the same size on the three
    // axes), read from what is drawn so that a followed bone counts. Null otherwise: SceneComponent.Orientation then writes.
    // Parents stretched unevenly have no exact answer.
    private static Matrix? ParentMirror(SceneComponent component)
    {
        Vector3 scale = component.LocalScale;
        if (scale.X == 0f || scale.Y == 0f || scale.Z == 0f)
        {
            return null;
        }

        Matrix frame = Matrix.Transpose(Matrix.CreateFromQuaternion(component.LocalOrientation))
            * Matrix.CreateScale(Vector3.One / scale)
            * component.WorldMatrixWithScale;
        Vector3 x = frame.Right, y = frame.Up, z = frame.Backward;
        float size = x.Length();
        float tolerance = size * 1e-3f;
        bool isEven = size > 1e-6f
            && MathF.Abs(y.Length() - size) <= tolerance && MathF.Abs(z.Length() - size) <= tolerance
            && MathF.Abs(Vector3.Dot(x, y)) <= size * tolerance && MathF.Abs(Vector3.Dot(y, z)) <= size * tolerance
            && MathF.Abs(Vector3.Dot(z, x)) <= size * tolerance;
        if (!isEven || Vector3.Dot(Vector3.Cross(x, y), z) >= 0f)
        {
            return null;
        }

        x /= size;
        y /= size;
        z /= size;
        return new Matrix(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f);
    }

    // The axes of the object as drawn under a mirror. The three of them make no rotation, so one is turned over, which keeps
    // its line: the one that points the farthest from the orientation of the object.
    private static Quaternion DrawnOrientation(SceneComponent component, in Matrix mirror, Quaternion orientation)
    {
        Matrix drawn = Matrix.CreateFromQuaternion(component.LocalOrientation) * mirror;
        Matrix own = Matrix.CreateFromQuaternion(orientation);
        float x = Vector3.Dot(drawn.Right, own.Right);
        float y = Vector3.Dot(drawn.Up, own.Up);
        float z = Vector3.Dot(drawn.Backward, own.Backward);
        if (x <= y && x <= z)
        {
            drawn.Right = -drawn.Right;
        }
        else if (y <= z)
        {
            drawn.Up = -drawn.Up;
        }
        else
        {
            drawn.Backward = -drawn.Backward;
        }

        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(drawn));
    }

    // A component placed under another selected one already follows it: transforming it too would apply the gesture twice.
    private bool FollowsASelectedAncestor(ITransformableObject item)
    {
        var ancestor = item as SceneComponent;
        while (ancestor != null)
        {
            ancestor = EditorSpatialParent.Of(ancestor);
            if (ancestor != null && Contains(ancestor))
            {
                return true;
            }
        }

        return false;
    }
}
