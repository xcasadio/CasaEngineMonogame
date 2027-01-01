using System;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// The preview of the selected camera in a corner of the main world viewport (docs/tasks/editor-camera-gizmo-tasks.md,
/// P4): which camera it shows, when it is shown and how large it is. Pure rules, free of any GPU object.
/// </summary>
internal static class EditorCameraPreviewRules
{
    /// <summary>The width of the preview, as a share of the width of the view.</summary>
    public const float WidthShare = 0.25f;

    /// <summary>The smallest width of the preview, in pixels.</summary>
    public const int MinWidth = 160;

    /// <summary>The largest width of the preview, in pixels.</summary>
    public const int MaxWidth = 480;

    /// <summary>The space between the preview and the bottom and right edges of the view, in pixels.</summary>
    public const int Margin = 8;

    /// <summary>
    /// True when the view shows the preview: the main world viewport (the view with the toolbar), in edit mode, with a
    /// perspective camera selected and the "Camera preview" button on.
    /// </summary>
    public static bool ShouldShowPreview(
        bool showGizmoToolbar,
        bool isPlayModeActive,
        bool hasSelectedPerspectiveCamera,
        bool buttonActive)
    {
        return showGizmoToolbar && !isPlayModeActive && hasSelectedPerspectiveCamera && buttonActive;
    }

    /// <summary>
    /// The perspective camera the selection designates in <paramref name="world"/>, or null: the selected camera component
    /// (see <see cref="CameraOf"/>), or, when only an entity is selected, the first perspective camera of that entity. A camera of an entity that is
    /// removed or that is not in <paramref name="world"/>, or without a valid depth range (never entered in a world), is not
    /// retained.
    /// </summary>
    public static PerspectiveCameraComponent FindSelectedPerspectiveCamera(
        Entity selectedEntity,
        EntityComponent selectedComponent,
        World world)
    {
        if (world == null)
        {
            return null;
        }

        PerspectiveCameraComponent camera = selectedComponent != null
            ? CameraOf(selectedComponent) as PerspectiveCameraComponent
            : selectedEntity?.GetComponent<PerspectiveCameraComponent>();

        Entity owner = camera?.Owner;
        if (owner == null || owner.ToBeRemoved || !ReferenceEquals(owner.World, world))
        {
            return null;
        }

        return CameraComponent.IsValidDepthRange(camera.NearPlane, camera.FarPlane) ? camera : null;
    }

    /// <summary>
    /// The component to mark for a selected one: a picture follow stands for the camera it shifts the picture of, whose picture
    /// and bounds are what its settings change (ADR-0609 D8); any other component stands for itself.
    /// </summary>
    public static EntityComponent CameraOf(EntityComponent selectedComponent)
        => selectedComponent is PictureFollowCameraComponent follow
            ? follow.Owner?.GetComponent<PerspectiveCameraComponent>() ?? selectedComponent
            : selectedComponent;

    /// <summary>
    /// The aspect (width over height) of a camera viewport. False when it is not defined: a width or a height of zero.
    /// </summary>
    public static bool TryGetAspect(Viewport viewport, out float aspect)
    {
        if (viewport.Width <= 0 || viewport.Height <= 0)
        {
            aspect = 0f;
            return false;
        }

        aspect = viewport.Width / (float)viewport.Height;
        return true;
    }

    /// <summary>
    /// The size of the preview: <see cref="WidthShare"/> of the width of the view, kept between <see cref="MinWidth"/> and
    /// <see cref="MaxWidth"/>, and the height that gives <paramref name="aspect"/>. False when the aspect is not defined (not
    /// a finite number above zero): there is no preview then.
    /// </summary>
    public static bool TryComputeSize(int viewWidth, float aspect, out int width, out int height)
    {
        if (!float.IsFinite(aspect) || aspect <= 0f)
        {
            width = 0;
            height = 0;
            return false;
        }

        width = Math.Clamp((int)MathF.Round(Math.Max(0, viewWidth) * WidthShare), MinWidth, MaxWidth);
        height = Math.Max(1, (int)MathF.Round(width / aspect));
        return true;
    }
}
