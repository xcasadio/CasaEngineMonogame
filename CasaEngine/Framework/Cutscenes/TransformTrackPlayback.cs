using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// A transform track an entity follows (ADR-0424), started by a PlayTransformTrack action and posed by its director. It holds
/// the asset until it ends, whatever ends it. Posing allocates nothing.
/// </summary>
internal sealed class TransformTrackPlayback
{
    private readonly TransformTrackAsset _track;
    private readonly string _trackName;
    private readonly string _entityName;
    private readonly Entity _reference;
    private readonly string _referenceName;
    private readonly bool _isAwaited;
    private AssetHandle<TransformTrackAsset> _handle;
    private TransformTrackCursor _cursor;
    private Vector3 _shift;

    public TransformTrackPlayback(PlayTransformTrackCutsceneActionData action, Entity entity, Entity reference, AssetHandle<TransformTrackAsset> handle)
    {
        Entity = entity;
        _reference = reference;
        _handle = handle;
        _track = handle.Asset;
        _trackName = action.TrackName;
        _entityName = action.EntityName;
        _referenceName = action.RelativeToName;
        _isAwaited = action.Wait == PlayClipWait.End;
    }

    public Entity Entity { get; }

    /// <summary>The play clock when the track started. Set by the director.</summary>
    public double StartSeconds { get; set; }

    /// <summary>The step count of the play when the track started, for a game-driven clock. Set by the director.</summary>
    public long StartFrame { get; set; }

    public bool IsEnded { get; private set; }

    /// <summary>Why the track ended before its last key, when its entity or its reference left the world; else null.</summary>
    public string Failure { get; private set; }

    /// <summary>Whether the last key is reached at this time of the track.</summary>
    public bool IsOver(double elapsed) => elapsed >= _track.DurationSeconds - TransformTrackAsset.KeyTolerance;

    /// <summary>
    /// Writes the pose of the track at <paramref name="elapsed"/> seconds, and ends the track once its last key is written or when
    /// its entity or its reference is no longer in the world. Returns true when the pose is a cut: a step key ended.
    /// </summary>
    public bool Pose(World world, double elapsed)
    {
        SceneComponent root = Entity.RootComponent;
        if (root == null || !CutsceneActionCoroutineFactory.IsEntityInWorld(world, Entity))
        {
            Fail(_entityName);
            return false;
        }

        if (_reference != null && (_reference.RootComponent == null || !CutsceneActionCoroutineFactory.IsEntityInWorld(world, _reference)))
        {
            Fail(_referenceName);
            return false;
        }

        TransformTrackSample sample = _track.Sample(elapsed, ref _cursor);
        Vector3 position = sample.Position;
        Quaternion rotation = sample.Rotation;
        if (_reference == null)
        {
            position += _shift;
        }
        else
        {
            ToWorldPose(ref position, ref rotation);
        }

        if (_track.HasPosition)
        {
            root.LocalPosition = position;
        }

        if (_track.HasRotation)
        {
            root.LocalOrientation = rotation;
        }

        if (_track.HasScale)
        {
            root.LocalScale = sample.Scale;
        }

        if (IsOver(elapsed))
        {
            End();
        }

        return sample.HasJumped;
    }

    /// <summary>
    /// The root of the entity was translated with its group (<c>World.ShiftEntities</c>, ADR-0323). A track with a reference reads
    /// the place of the reference again; one without adds the translation to its positions.
    /// </summary>
    public void OnRootShifted(Vector3 offset) => _shift += offset;

    /// <summary>Ends the track and gives its asset back. The entity keeps its pose.</summary>
    public void End()
    {
        IsEnded = true;
        _handle?.Dispose();
        _handle = null;
    }

    private void Fail(string missing)
    {
        Failure = $"PlayTransformTrack: entity '{missing}' left the world while '{_entityName}' was following track '{_trackName}'.";
        End();
        if (!_isAwaited)
        {
            Logs.WriteWarning(Failure);
        }
    }

    // From the frame of the reference to the world. An entity a cutscene targets is in the list of the world, so it has no parent:
    // its local pose is its pose in the world.
    private void ToWorldPose(ref Vector3 position, ref Quaternion rotation)
    {
        Matrix frame = _reference.RootComponent.WorldMatrixNoScale;
        position = Vector3.Transform(position, frame);
        rotation = Quaternion.Concatenate(rotation, Quaternion.CreateFromRotationMatrix(frame));
        rotation.Normalize();
    }
}
