using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Where the entity of a movement action was when the action started (ADR-0638): what the file does not say and the preview
/// needs to draw an <c>AnimateTransform</c>. <see cref="PositionMultiplier"/> is the value of the <c>scale_by</c> parameter of
/// the position track, 1 without one.
/// </summary>
public readonly record struct CutsceneStartPose(
    string EntityName, Vector3 WorldPosition, Vector3 LocalPosition, Quaternion LocalOrientation, float PositionMultiplier);

/// <summary>
/// The start poses a preview measured, by action of the edited cutscene. Only the first start of an action is kept, as the
/// timeline shows the first round of a <c>Repeat</c>. They are forgotten when the document changes.
/// </summary>
public sealed class CutsceneStartPoses
{
    private readonly Dictionary<CutsceneActionData, CutsceneStartPose> _poses = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<CutsceneActionData, string> _refusals = new(ReferenceEqualityComparer.Instance);

    /// <summary>Changes when a pose is added or the poses are forgotten.</summary>
    public int Version { get; private set; }

    /// <summary>
    /// Reads the pose of the entity of a movement action that is starting, before the action writes anything; other actions
    /// and entities that are not found give nothing.
    /// </summary>
    /// <param name="original">The action of the edited cutscene.</param>
    /// <param name="played">Its copy, which the director is about to run.</param>
    public void Record(CutsceneActionData original, CutsceneActionData played, World world, CutsceneDirector director)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(director);

        string? entityName = played switch
        {
            FollowPathCutsceneActionData path => path.EntityName,
            AnimateTransformCutsceneActionData animate => animate.EntityName,
            _ => null,
        };
        if (entityName == null || _poses.ContainsKey(original)
            || CutsceneActionCoroutineFactory.ResolveEntity(world, director, entityName) is not { RootComponent: { } root } entity)
        {
            return;
        }

        // The director announces the start before it refuses the action: no path is drawn for a movement it will not make.
        if (played is AnimateTransformCutsceneActionData
            && CutsceneActionCoroutineFactory.GetTransformDriverReason(entity) is { } reason)
        {
            _refusals[original] = $"AnimateTransform: entity '{entityName}' cannot be moved, {reason}.";
            Version++;
            return;
        }

        float multiplier = 1f;
        if (played is AnimateTransformCutsceneActionData tracked
            && tracked.FindTrack(VisualEffectProperty.Position)?.ScaleByParameter is { } parameter
            && director.TryGetPlayParameter(parameter, out float value))
        {
            multiplier = value;
        }

        Add(original, new CutsceneStartPose(
            entity.Name, root.WorldMatrixWithScale.Translation, root.LocalPosition, root.LocalOrientation, multiplier));
    }

    public void Add(CutsceneActionData original, CutsceneStartPose pose)
    {
        ArgumentNullException.ThrowIfNull(original);
        _poses[original] = pose;
        Version++;
    }

    public bool TryGet(CutsceneActionData original, out CutsceneStartPose pose) => _poses.TryGetValue(original, out pose);

    /// <summary>Why the engine refused the movement action when a preview started it, or null.</summary>
    public string? GetRefusal(CutsceneActionData original) => _refusals.GetValueOrDefault(original);

    public void Clear()
    {
        if (_poses.Count > 0 || _refusals.Count > 0)
        {
            _poses.Clear();
            _refusals.Clear();
            Version++;
        }
    }

    /// <summary>
    /// The transform the root of the entity of that name is placed in now: that of its parent, identity without one or
    /// without such an entity. Allocates nothing.
    /// </summary>
    public static Matrix GetParentWorld(World world, string entityName)
    {
        ArgumentNullException.ThrowIfNull(world);
        return CutsceneActionCoroutineFactory.ResolveEntity(world, null!, entityName)?.ParentSpaceComponent?.WorldMatrixWithScale
            ?? Matrix.Identity;
    }
}
