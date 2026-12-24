using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Transform;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Answers the timeline with the length of a clip, for the PlayClip bar (ADR-0303, P7) and the
/// PlaySpriteAnimation bar (ADR-0477): given an entity name and a clip or animation name, or for the PlayTransformTrack bar
/// (ADR-0478) the key of a track (<see cref="CutsceneClipDurations.ToTransformTrackKey"/>),
/// the duration in seconds, or null when the timeline cannot tell. It stands for the preview world.
/// </summary>
public delegate double? CutsceneClipDurationLookup(string entityName, string clipName);

/// <summary>The clip lengths the preview world knows (ADR-0303, P7).</summary>
public static class CutsceneClipDurations
{
    // The last length read from each track file, so that a layout does not read a long track again.
    private static readonly Dictionary<string, (DateTime Written, double Seconds)> TrackSeconds = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The name that asks a <see cref="CutsceneClipDurationLookup"/> for a transform track: no clip has this extension.</summary>
    public static string ToTransformTrackKey(string? track)
        => string.IsNullOrEmpty(track) ? string.Empty : track + Constants.FileNameExtensions.TransformTrack;

    /// <summary>
    /// The duration of a clip in seconds (<see cref="AnimationClip.DurationSeconds"/>, at speed 1), found the way PlayClip
    /// finds it: the entity with that exact name among the entities of the world, its root skinned mesh or else the first one
    /// among its components, then the clip of that name. An entity without such a clip gives the length of one turn of the animation
    /// of that name of its animated sprite, found the way PlaySpriteAnimation finds it. Null when the world is null, the entity, the skinned mesh or the clip is
    /// missing, or the clip has no usable length. The action's <c>$role</c> values are not entity names: they are not resolved.
    /// </summary>
    public static double? Find(World? world, string? entityName, string? clipName)
    {
        if (world != null && clipName?.EndsWith(Constants.FileNameExtensions.TransformTrack, StringComparison.Ordinal) == true)
        {
            return FindTransformTrack(world, clipName[..^Constants.FileNameExtensions.TransformTrack.Length]);
        }

        if (world == null || string.IsNullOrEmpty(entityName) || string.IsNullOrEmpty(clipName) || CutsceneRoles.IsRoleReference(entityName))
        {
            return null;
        }

        var entity = FindEntity(world, entityName);
        double seconds;
        if (PreviewClipLookup.FindClip(entity, clipName) is { } clip)
        {
            seconds = clip.DurationSeconds;
        }
        else if (CutsceneActionCoroutineFactory.FindAnimatedSprite(entity)?.TryGetAssetPlayback(clipName, out _, out float spriteSeconds) == true)
        {
            seconds = spriteSeconds;
        }
        else
        {
            return null;
        }

        return double.IsFinite(seconds) && seconds >= 0 ? seconds : null;
    }

    // A track that is missing or invalid has no length here: the validation of the play says why.
    private static double? FindTransformTrack(World world, string track)
    {
        var assetInfo = Guid.TryParse(track, out var assetId) ? AssetCatalog.Get(assetId) : AssetCatalog.Get(track);
        var assets = world.Game?.AssetContentManager;
        if (assets == null || assetInfo == null || string.IsNullOrEmpty(assetInfo.FileName))
        {
            return null;
        }

        string path = assets.ResolveAssetFullPath(assetInfo.FileName);
        var written = File.GetLastWriteTimeUtc(path);
        if (TrackSeconds.TryGetValue(path, out var known) && known.Written == written)
        {
            return known.Seconds;
        }

        try
        {
            double seconds = TransformTrackAsset.Load(path).DurationSeconds;
            TrackSeconds[path] = (written, seconds);
            return seconds;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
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
