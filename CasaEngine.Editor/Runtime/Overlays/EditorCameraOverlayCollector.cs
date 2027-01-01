using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// Collects the cameras of the world (perspective and 2D) the editor marks with an icon (docs/tasks/editor-camera-gizmo-tasks.md,
/// P1). Same filters and same walk as <see cref="EditorLightOverlayCollector"/>.
/// </summary>
public sealed class EditorCameraOverlayCollector : EditorEntityOverlayCollector<EditorCameraOverlayItem>
{
    /// <summary>
    /// A camera the collector leaves out: the one the view looks through (P6): its icon and its frustum are not drawn from
    /// its own point of view. Null (the default) leaves none out.
    /// </summary>
    public CameraComponent ExcludedCamera { get; set; }

    private protected override EntityComponent SelectionOf(EntityComponent selectedComponent)
        => EditorCameraPreviewRules.CameraOf(selectedComponent);

    private protected override void CollectComponent(
        Entity entity,
        SceneComponent component,
        bool isSelectedEntity,
        EntityComponent selectedComponent)
    {
        if (component is not CameraComponent cameraComponent || ReferenceEquals(cameraComponent, ExcludedCamera))
        {
            return;
        }

        bool isSelectedCamera = ReferenceEquals(cameraComponent, selectedComponent);
        bool isSelected = isSelectedCamera || (selectedComponent == null && isSelectedEntity);

        Add(new EditorCameraOverlayItem(
            entity,
            cameraComponent,
            cameraComponent.WorldMatrixNoScale.Translation,
            isSelected));
    }
}
