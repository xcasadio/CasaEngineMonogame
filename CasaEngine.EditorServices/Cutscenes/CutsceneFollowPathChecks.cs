#nullable enable

using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>What the engine would refuse of a <c>FollowPath</c> at its start, as the preview world tells it beforehand.</summary>
public static class CutsceneFollowPathChecks
{
    /// <summary>
    /// The reason the engine gives when it cannot orient the entity along the path, or null: no <c>orient: Path</c>, no world,
    /// no such entity in it, or an entity that can be turned.
    /// </summary>
    public static string? GetOrientationRefusal(World? world, CutscenePreviewBinding binding, FollowPathCutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (world == null || action.Orient != FollowPathOrientation.Path)
        {
            return null;
        }

        Entity? entity = CutsceneJointChoices.ResolveEntity(world, binding, action.EntityName);
        return entity?.RootComponent == null
            ? null
            : CutsceneActionCoroutineFactory.GetPathOrientationRefusal(world, entity, action.EntityName);
    }
}
