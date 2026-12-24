using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// What an element of a screen is attached to (ADR-0399): a fixed point of the world, an entity, or a bone of an entity. An
/// entity followed is read when the view is drawn, at the pose it is drawn with; its world is its own
/// (<see cref="CasaEngine.Framework.Scene.Entities.Entity.World"/>).
/// </summary>
public readonly struct UIWorldAnchor
{
    private UIWorldAnchor(Entity entity, string boneName, Vector3 offset)
    {
        Entity = entity;
        BoneName = boneName;
        Offset = offset;
    }

    /// <summary>The entity followed, or null for a fixed point.</summary>
    public Entity Entity { get; }

    /// <summary>The bone followed, or null when the root of <see cref="Entity"/> is.</summary>
    public string BoneName { get; }

    /// <summary>The fixed point, or what is added to the position followed, along the axes of the world.</summary>
    public Vector3 Offset { get; }

    /// <summary>A fixed point of the world.</summary>
    public static UIWorldAnchor AtPoint(Vector3 position) => new(null, null, position);

    /// <summary>The root component of <paramref name="entity"/>, plus <paramref name="offset"/> along the axes of the world.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="entity"/> is null.</exception>
    public static UIWorldAnchor Follow(Entity entity, Vector3 offset = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return new UIWorldAnchor(entity, null, offset);
    }

    /// <summary>
    /// A bone of the skinned mesh of <paramref name="entity"/>, plus <paramref name="offset"/> along the axes of the world, not
    /// along those of the bone.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="entity"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="boneName"/> is null or empty.</exception>
    public static UIWorldAnchor FollowBone(Entity entity, string boneName, Vector3 offset = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentException.ThrowIfNullOrEmpty(boneName);
        return new UIWorldAnchor(entity, boneName, offset);
    }
}
