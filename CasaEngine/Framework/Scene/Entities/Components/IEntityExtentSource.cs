using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// An entity component, with no transform of its own, that has a place in the render space of its world
/// (ADR-0274): a walk mesh, for instance. <see cref="Entity.GetBoundingBox"/> counts the extent in the bounds of the entity.
/// </summary>
public interface IEntityExtentSource
{
    /// <summary>
    /// The box of the component in render space, kept in a cache by the component: no computation and no allocation per call.
    /// False when the component has no extent, for example because it is not installed in a world.
    /// </summary>
    bool TryGetRenderExtent(out BoundingBox extent);
}
