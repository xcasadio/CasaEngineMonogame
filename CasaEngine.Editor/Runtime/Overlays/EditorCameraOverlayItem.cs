using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>A camera of the world the editor marks in the viewport (ai-agent/tasks/editor-camera-gizmo-tasks.md, P1).</summary>
public readonly record struct EditorCameraOverlayItem(
    Entity Owner,
    CameraComponent Camera,
    Vector3 Position,
    bool IsSelected);
