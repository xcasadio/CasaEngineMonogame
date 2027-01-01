#nullable enable
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>
/// Stands for the selected handle in the gizmo (ADR-0398). The gizmo adds small steps to <see cref="Position"/>; the edit session
/// receives the total from the start of the gesture. A handle only moves: its orientation is the one of its component, for the
/// local space, and its scale is one. Never put in the list of what a click can pick.
/// </summary>
internal sealed class ViewportHandleTransformable : ITransformableObject
{
    private Quaternion _orientation = Quaternion.Identity;

    public Vector3 Position { get; set; }

    public Vector3 Scale
    {
        get => Vector3.One;
        set { }
    }

    public Quaternion Orientation
    {
        get => _orientation;
        set { }
    }

    public Vector3 Forward { get; private set; } = Vector3.Forward;

    public Vector3 Up { get; private set; } = Vector3.Up;

    /// <summary>A point: the gizmo only reads it to notice a move.</summary>
    public BoundingBox BoundingBox => new(Position, Position);

    /// <summary>Follows a handle, outside a gesture of the mouse.</summary>
    public void Follow(IViewportHandleContent target, in ViewportHandle handle)
    {
        Position = handle.WorldPosition;
        Forward = Vector3.Forward;
        Up = Vector3.Up;
        _orientation = Quaternion.Identity;
        if (target is IViewportHandleTarget { Component: SceneComponent component })
        {
            Forward = component.Forward;
            Up = component.Up;
            _orientation = component.Orientation;
        }
    }
}
