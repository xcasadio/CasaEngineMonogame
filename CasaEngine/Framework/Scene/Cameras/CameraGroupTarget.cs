using CasaEngine.Framework.Scene.Entities;

namespace CasaEngine.Framework.Scene.Cameras;

/// <summary>The saved form of a target of a group camera: the name of an entity of the world, and its radius in world units.</summary>
public readonly record struct CameraGroupTargetData(string EntityName, float Radius);

/// <summary>
/// A target of a <c>TargetGroupCameraComponent</c>: a named one, looked up in the world and saved, or an entity given by code,
/// which is not saved.
/// </summary>
public sealed class CameraGroupTarget
{
    internal CameraGroupTarget(string entityName, Entity entity, float radius)
    {
        EntityName = entityName;
        Entity = entity;
        Radius = radius;
    }

    /// <summary>The name the entity is looked up by; empty for an entity given by code.</summary>
    public string EntityName { get; }

    /// <summary>The entity, or null while no entity of the world bears the name.</summary>
    public Entity Entity { get; internal set; }

    /// <summary>Radius of the sphere framed around the entity, in world units.</summary>
    public float Radius { get; internal set; }

    internal bool IsNamed => EntityName.Length > 0;

    /// <summary>True once the name was found or reported missing: nothing is reported again.</summary>
    internal bool IsReported { get; set; }
}
