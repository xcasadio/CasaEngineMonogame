using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Answers the timeline with the length of a clip, for the PlayClip bar (ADR-0303, P7): given an entity name and a clip name,
/// the duration in seconds, or null when the timeline cannot tell. It stands for the preview world.
/// </summary>
public delegate double? CutsceneClipDurationLookup(string entityName, string clipName);

/// <summary>The clip lengths the preview world knows (ADR-0303, P7).</summary>
public static class CutsceneClipDurations
{
    /// <summary>
    /// The duration of a clip in seconds (<see cref="AnimationClip.DurationSeconds"/>, at speed 1), found the way PlayClip
    /// finds it: the entity with that exact name among the entities of the world, its root skinned mesh or else the first one
    /// among its components, then the clip of that name. Null when the world is null, the entity, the skinned mesh or the clip is
    /// missing, or the clip has no usable length. The action's <c>$role</c> values are not entity names: they are not resolved.
    /// </summary>
    public static double? Find(World? world, string? entityName, string? clipName)
    {
        if (world == null || string.IsNullOrEmpty(entityName) || string.IsNullOrEmpty(clipName) || CutsceneRoles.IsRoleReference(entityName))
        {
            return null;
        }

        var entity = FindEntity(world, entityName);
        var mesh = entity?.RootComponent as SkinnedMeshComponent ?? entity?.GetComponent<SkinnedMeshComponent>();
        if (mesh == null)
        {
            return null;
        }

        var clips = mesh.AnimationClips;
        for (int index = 0; index < clips.Count; index++)
        {
            if (string.Equals(clips[index].Name, clipName, StringComparison.Ordinal))
            {
                double seconds = clips[index].DurationSeconds;
                return double.IsFinite(seconds) && seconds >= 0 ? seconds : null;
            }
        }

        return null;
    }

    private static Entity? FindEntity(World world, string entityName)
    {
        for (int index = 0; index < world.Entities.Count; index++)
        {
            if (string.Equals(world.Entities[index].Name, entityName, StringComparison.Ordinal))
            {
                return world.Entities[index];
            }
        }

        return null;
    }
}
