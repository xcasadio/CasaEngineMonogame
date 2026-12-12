using System;
using System.Collections.Generic;

using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls.ComponentEditors;

public class TransformComponentEditor : ComponentEditorBase
{
    protected static readonly HashSet<string> TransformExcludedPropertyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(SceneComponent.Position),
        nameof(SceneComponent.Scale),
        nameof(SceneComponent.Orientation),
        nameof(SceneComponent.LocalPosition),
        nameof(SceneComponent.LocalScale),
        nameof(SceneComponent.LocalOrientation),
    };

    protected SceneComponent SceneComponent => (SceneComponent)Component;

    public TransformComponentEditor(MGWindow window, SceneComponent component, Action refreshRequested = null)
        : base(window, component, refreshRequested)
    {
    }

    protected override void BuildInspector(InspectorBuilder builder)
    {
        AddTransformSection(builder);
        AddAdditionalSections(builder);
    }

    protected virtual void AddAdditionalSections(InspectorBuilder builder)
    {
        AddGenericSection(builder, SceneComponent, "Properties", TransformExcludedPropertyNames);
    }

    /// <summary>Position, rotation (yaw, pitch, roll in radians) and scale of the local transform.</summary>
    protected void AddTransformSection(InspectorBuilder builder)
    {
        var transform = builder.Category("Transform");
        transform.Property("Position", CreateProperty(
            "Position",
            () => SceneComponent.LocalTransform.Position,
            value => SceneComponent.LocalTransform.Position = value).WithDefaultValue(Vector3.Zero));
        InspectorProperty<Quaternion> orientation = CreateProperty(
            "Rotation",
            () => SceneComponent.LocalTransform.Orientation,
            value => SceneComponent.LocalTransform.Orientation = value);
        transform.Property("Rotation", new InspectorProperty<Vector3>(
            () => SceneComponent.LocalTransform.Orientation.GetYawPitchRoll(),
            // No default value: GetYawPitchRoll does not read the identity back as zero (O13), the reset button would never leave.
            value => orientation.TrySetValue(Quaternion.CreateFromYawPitchRoll(value.X, value.Y, value.Z))));
        transform.Property("Scale", CreateProperty(
            "Scale",
            () => SceneComponent.LocalTransform.Scale,
            value => SceneComponent.LocalTransform.Scale = value).WithDefaultValue(Vector3.One));
    }
}
