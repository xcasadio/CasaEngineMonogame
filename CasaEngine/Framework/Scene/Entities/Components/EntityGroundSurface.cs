using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// The surface tag of the ground under an entity (ADR-0419): the tag of the ground of its
/// <see cref="CharacterControllerComponent"/> when it has one (none when that controller is not grounded), otherwise the tag
/// of the <see cref="GroundSample"/> the collision field of its world gives under its root. Allocation-free.
/// </summary>
internal static class EntityGroundSurface
{
    /// <summary>Height above the root the field is sampled from, so that a root exactly on its ground is not lost to rounding.</summary>
    internal const float ProbeMargin = 1e-3f;

    /// <summary>How far below the root, plus <see cref="ProbeMargin"/>, the ground of the field is still found.</summary>
    internal const float MaxDropDistance = 0.5f;

    /// <summary>The surface tag of the ground under <paramref name="entity"/>, or null when there is none.</summary>
    internal static string GetSurfaceTag(Entity entity)
    {
        var controller = entity?.GetComponent<CharacterControllerComponent>();
        if (controller != null)
        {
            // The controller owns its ground: its current triangle, or the footprint corner of the field path.
            var contact = controller.LastContact;
            return contact.IsGrounded ? contact.GroundSurfaceTag : null;
        }

        var world = entity?.World;
        var field = world?.CollisionField;
        var root = entity?.RootComponent;
        if (field == null || root == null)
        {
            return null;
        }

        var up = field switch
        {
            TriangleMeshCollisionField triangleField => triangleField.Up,
            HeightGridCollisionField heightGrid => heightGrid.Up,
            _ => world.PhysicsWorld?.SpacePolicy?.Up ?? Vector3.Up,
        };
        var origin = root.WorldMatrixNoScale.Translation + (up * ProbeMargin);
        return field.TrySampleGround(origin, MaxDropDistance + ProbeMargin, out var sample) ? sample.SurfaceTag : null;
    }
}
