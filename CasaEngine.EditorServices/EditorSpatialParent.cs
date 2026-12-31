using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices;

/// <summary>What places a component, for the editor, which does not see the internals of the engine.</summary>
internal static class EditorSpatialParent
{
    /// <summary>
    /// The parent component, else the bone attachment the entity names, else the root of the parent entity (ADR-0432); null when
    /// nothing places the component.
    /// </summary>
    public static SceneComponent Of(SceneComponent component) => component.SpatialParent;
}
