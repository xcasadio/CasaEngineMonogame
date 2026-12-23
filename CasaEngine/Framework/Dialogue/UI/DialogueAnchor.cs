using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Dialogue.UI;

/// <summary>
/// The world point a <see cref="DialogueScreen"/> follows (ADR-0347): an entity plus an offset in world units, or a fixed
/// world point. The box puts its pivot on the projection of that point every update.
/// </summary>
public sealed class DialogueAnchor
{
    private DialogueAnchor(Entity entity, Vector3 offsetOrPoint, CameraComponent camera)
    {
        Entity = entity;
        Offset = offsetOrPoint;
        Camera = camera;
    }

    /// <summary>The entity followed, or null for a fixed point.</summary>
    public Entity Entity { get; }

    /// <summary>The offset added to the position of <see cref="Entity"/>, or the fixed world point when there is no entity.</summary>
    public Vector3 Offset { get; }

    /// <summary>The camera that projects the point, or null for the camera of the view that shows the box (<see cref="CasaEngine.Framework.UI.UIRoot.View"/>).</summary>
    public CameraComponent Camera { get; }

    /// <summary>Follows <paramref name="entity"/>, <paramref name="offset"/> world units from the origin of its root component.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="entity"/> is null.</exception>
    public static DialogueAnchor OnEntity(Entity entity, Vector3 offset, CameraComponent camera = null)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return new DialogueAnchor(entity, offset, camera);
    }

    /// <summary>Stays on <paramref name="worldPoint"/>.</summary>
    public static DialogueAnchor AtPoint(Vector3 worldPoint, CameraComponent camera = null)
        => new(null, worldPoint, camera);

    /// <summary>The world point followed now; false when the entity has no root component.</summary>
    public bool TryGetWorldPoint(out Vector3 worldPoint)
    {
        if (Entity == null)
        {
            worldPoint = Offset;
            return true;
        }

        SceneComponent root = Entity.RootComponent;
        if (root == null)
        {
            worldPoint = Vector3.Zero;
            return false;
        }

        worldPoint = root.WorldMatrixNoScale.Translation + Offset;
        return true;
    }
}
