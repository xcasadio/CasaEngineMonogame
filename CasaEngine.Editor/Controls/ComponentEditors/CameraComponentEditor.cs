using System;
using System.Collections.Generic;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

public sealed class CameraComponentEditor : TransformComponentEditor
{
    private static readonly HashSet<string> CameraExcludedPropertyNames = new(TransformExcludedPropertyNames, StringComparer.OrdinalIgnoreCase)
    {
        nameof(CameraComponent.NearPlane),
        nameof(CameraComponent.FarPlane),
        nameof(PerspectiveCameraComponent.FieldOfView),
        nameof(CameraComponent.ViewDistance),
        nameof(CameraComponent.Viewport),
    };

    private CameraComponent CameraComponent => (CameraComponent)Component;

    public CameraComponentEditor(MGWindow window, CameraComponent component)
        : base(window, component)
    {
    }

    protected override void AddAdditionalSections(InspectorBuilder builder)
    {
        AddCameraSection(builder);
        AddGenericSection(builder, CameraComponent, "Properties", CameraExcludedPropertyNames);
    }

    private void AddCameraSection(InspectorBuilder builder)
    {
        // The field of view keeps its declared range (InspectorRange); near and far planes keep the minimums of the former fields.
        AddGenericSection(builder, CameraComponent, "Camera", includeProperty: property => property.Name == nameof(PerspectiveCameraComponent.FieldOfView));

        var camera = builder.Category("Camera");
        camera.Property(
            nameof(CameraComponent.NearPlane),
            CreateProperty("Near Plane", () => CameraComponent.NearPlane, value => CameraComponent.NearPlane = value,
                    accept: value => AcceptRange(value, CameraComponent.FarPlane))
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.001, Step = 0.1 }),
            "Near Plane");
        camera.Property(
            nameof(CameraComponent.FarPlane),
            CreateProperty("Far Plane", () => CameraComponent.FarPlane, value => CameraComponent.FarPlane = value,
                    accept: value => AcceptRange(CameraComponent.NearPlane, value))
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.01, Step = 1 }),
            "Far Plane");
    }

    private static bool AcceptRange(float near, float far)
    {
        if (near < far)
        {
            return true;
        }

        Logs.WriteWarning($"Camera: the near plane ({near}) must be closer than the far plane ({far}). The value is not applied.");
        return false;
    }
}
