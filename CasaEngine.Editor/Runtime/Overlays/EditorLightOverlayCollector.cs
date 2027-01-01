using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.Overlays;

public sealed class EditorLightOverlayCollector : EditorEntityOverlayCollector<EditorLightOverlayItem>
{
    private protected override void CollectComponent(
        Entity entity,
        SceneComponent component,
        bool isSelectedEntity,
        EntityComponent selectedComponent)
    {
        if (component is not LightComponent lightComponent)
        {
            return;
        }

        bool isSelectedLight = ReferenceEquals(lightComponent, selectedComponent);
        bool isSelected = isSelectedLight || (selectedComponent == null && isSelectedEntity);

        Add(new EditorLightOverlayItem(
            entity,
            lightComponent,
            lightComponent.Type,
            lightComponent.Position,
            NormalizeDirection(lightComponent.Direction),
            lightComponent.Range,
            lightComponent.InnerConeAngleRadians,
            lightComponent.OuterConeAngleRadians,
            lightComponent.Color,
            isSelected));
    }

    private static Vector3 NormalizeDirection(Vector3 direction)
    {
        if (!float.IsFinite(direction.X)
            || !float.IsFinite(direction.Y)
            || !float.IsFinite(direction.Z)
            || direction.LengthSquared() < 0.000001f)
        {
            return Vector3.Forward;
        }

        direction.Normalize();
        return direction;
    }
}
