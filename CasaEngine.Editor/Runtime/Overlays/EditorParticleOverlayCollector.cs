using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.Overlays;

public sealed class EditorParticleOverlayCollector : EditorEntityOverlayCollector<EditorParticleOverlayItem>
{
    private protected override void CollectComponent(
        Entity entity,
        SceneComponent component,
        bool isSelectedEntity,
        EntityComponent selectedComponent)
    {
        if (component is not ParticleSystemComponent particleSystemComponent)
        {
            return;
        }

        bool isSelectedParticle = ReferenceEquals(particleSystemComponent, selectedComponent);
        bool isSelected = isSelectedParticle || (selectedComponent == null && isSelectedEntity);
        if (!isSelected || particleSystemComponent.ParticleEffectAsset == null)
        {
            return;
        }

        BoundingBox bounds = particleSystemComponent.GetBoundingBox();
        bool hasBounds = bounds.Valid();
        Add(new EditorParticleOverlayItem(
            entity,
            particleSystemComponent,
            particleSystemComponent.ParticleEffectAsset,
            particleSystemComponent.WorldMatrixWithScale,
            bounds,
            hasBounds,
            isSelected));
    }
}
