using CasaEngine.Framework.Scene.Entities;

namespace CasaEngine.EditorServices;

/// <summary>
/// The enabled and visible flags of an entity, saved when it leaves a world and given back after it has entered again
/// (ADR-0161).
/// </summary>
public readonly record struct EntityActivationFlags(bool IsEnabled, bool IsVisible)
{
    /// <summary>Enabled and visible, what <see cref="Entity.ReActivate"/> gives.</summary>
    public static EntityActivationFlags Active { get; } = new(true, true);

    /// <summary>The flags <paramref name="entity"/> has now.</summary>
    public static EntityActivationFlags Of(Entity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return new EntityActivationFlags(entity.IsEnabled, entity.IsVisible);
    }

    /// <summary>
    /// Sets the flags on <paramref name="entity"/>. The visible flag goes first, so a component told about the
    /// activation sees the final visibility. A flag that does not change tells nothing to the components.
    /// </summary>
    public void ApplyTo(Entity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        entity.IsVisible = IsVisible;
        entity.IsEnabled = IsEnabled;
    }
}
