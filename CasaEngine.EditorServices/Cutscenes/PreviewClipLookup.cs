#nullable enable

using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Finds the skinned mesh and the clips of an entity the way a PlayClip action finds them (ADR-0303): the root skinned mesh of
/// the entity, or else the first one among its components, then the clip with that exact name. Shared by the editor previews
/// (the PlayClip bar of the cutscene timeline, the stand-in clip of the visual effect preview, ADR-0377).
/// </summary>
public static class PreviewClipLookup
{
    /// <summary>The skinned mesh a PlayClip action on <paramref name="entity"/> would play, or null.</summary>
    public static SkinnedMeshComponent? FindSkinnedMesh(Entity? entity)
        => entity?.RootComponent as SkinnedMeshComponent ?? entity?.GetComponent<SkinnedMeshComponent>();

    /// <summary>The clip named <paramref name="clipName"/> (ordinal) of the skinned mesh of <paramref name="entity"/>, or null.</summary>
    public static AnimationClip? FindClip(Entity? entity, string? clipName)
    {
        var mesh = FindSkinnedMesh(entity);
        if (mesh == null || string.IsNullOrEmpty(clipName))
        {
            return null;
        }

        var clips = mesh.AnimationClips;
        for (int index = 0; index < clips.Count; index++)
        {
            if (string.Equals(clips[index].Name, clipName, StringComparison.Ordinal))
            {
                return clips[index];
            }
        }

        return null;
    }

    /// <summary>Adds the names of the clips of the skinned mesh of <paramref name="entity"/> to <paramref name="names"/>, in their order.</summary>
    public static void CollectClipNames(Entity? entity, List<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        var mesh = FindSkinnedMesh(entity);
        if (mesh == null)
        {
            return;
        }

        var clips = mesh.AnimationClips;
        for (int index = 0; index < clips.Count; index++)
        {
            if (!string.IsNullOrEmpty(clips[index].Name))
            {
                names.Add(clips[index].Name);
            }
        }
    }
}
