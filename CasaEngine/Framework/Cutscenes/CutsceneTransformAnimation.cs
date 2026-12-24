using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// An <c>AnimateTransform</c> in progress (ADR-0405): the start pose of the entity and the tracks that move it from there. Built once
/// when the action starts; posing allocates nothing. The director keeps the ones that give their pose back, for the end of a play
/// that does not reach the last key (D5).
/// </summary>
internal sealed class CutsceneTransformAnimation
{
    private readonly EffectTrack _position;
    private readonly EffectTrack _rotation;
    private readonly EffectTrack _scale;
    private readonly float _positionMultiplier;
    private readonly float _rotationMultiplier;
    private readonly float _scaleMultiplier;
    private readonly bool _offsetInEntityAxes;
    private readonly Vector3 _startPosition;
    private readonly Quaternion _startOrientation;
    private readonly Vector3 _startScale;

    // What Restore gives back: the start pose, or the one handed over by an earlier animation that ended first (see Restore).
    private Vector3 _restoredPosition;
    private Quaternion _restoredOrientation;
    private Vector3 _restoredScale;
    private readonly World _world;
    private readonly Entity _entity;
    private bool _isOver;

    private CutsceneTransformAnimation(AnimateTransformCutsceneActionData action, World world, Entity entity, CutsceneDirector owner)
    {
        _world = world;
        _entity = entity;
        Root = entity.RootComponent;
        _position = action.FindTrack(VisualEffectProperty.Position);
        _rotation = action.FindTrack(VisualEffectProperty.Rotation);
        _scale = action.FindTrack(VisualEffectProperty.Scale);
        _positionMultiplier = GetMultiplier(_position, owner);
        _rotationMultiplier = GetMultiplier(_rotation, owner);
        _scaleMultiplier = GetMultiplier(_scale, owner);
        _offsetInEntityAxes = action.Axes == TransformOffsetAxes.Entity;
        _startPosition = Root.LocalPosition;
        _startOrientation = Root.LocalOrientation;
        _startScale = Root.LocalScale;
        _restoredPosition = _startPosition;
        _restoredOrientation = _startOrientation;
        _restoredScale = _startScale;
    }

    /// <summary>The root component the animation writes.</summary>
    public SceneComponent Root { get; }

    /// <summary>
    /// Reads the start pose and the play parameters. Nothing is written, so a refusal leaves the pose as it is: the
    /// <paramref name="failure"/> then says why. The caller has checked the entity, its root and its driver.
    /// </summary>
    public static bool TryCreate(AnimateTransformCutsceneActionData action, World world, Entity entity, CutsceneDirector owner, out CutsceneTransformAnimation animation, out string failure)
    {
        animation = new CutsceneTransformAnimation(action, world, entity, owner);

        // Every curve stays between the values of its two keys, so keys above zero keep the whole track above zero.
        if (animation._scale is { } scale)
        {
            for (int index = 0; index < scale.KeyCount; index++)
            {
                Vector3 factor = ReadScale(scale, scale.Evaluate(scale.Keys[index].Time, animation._scaleMultiplier));
                if (!(factor.X > 0f && factor.Y > 0f && factor.Z > 0f))
                {
                    failure = $"AnimateTransform: the scale of entity '{action.EntityName}' must stay above zero, but the play parameter '{scale.ScaleByParameter}' ({animation._scaleMultiplier}) gives a factor of ({factor.X}, {factor.Y}, {factor.Z}) at {scale.Keys[index].Time} s.";
                    animation = null;
                    return false;
                }
            }
        }

        failure = null;
        return true;
    }

    /// <summary>Poses the entity at a time of the action, in seconds.</summary>
    public void PoseAt(double seconds)
    {
        if (!_isOver)
        {
            Write(
                _position?.Evaluate(seconds, _positionMultiplier) ?? default,
                _rotation?.Evaluate(seconds, _rotationMultiplier) ?? default,
                _scale?.Evaluate(seconds, _scaleMultiplier) ?? default);
        }
    }

    /// <summary>Poses the entity at a whole step of a game-driven clock: a key written at step / rate is reached exactly there.</summary>
    public void PoseAtStep(int step, int stepsPerSecond)
    {
        if (!_isOver)
        {
            Write(
                _position?.EvaluateAtStep(step, stepsPerSecond, _positionMultiplier) ?? default,
                _rotation?.EvaluateAtStep(step, stepsPerSecond, _rotationMultiplier) ?? default,
                _scale?.EvaluateAtStep(step, stepsPerSecond, _scaleMultiplier) ?? default);
        }
    }

    /// <summary>Poses the exact values of the last keys.</summary>
    public void PoseLastKeys() => PoseAt(double.MaxValue);

    /// <summary>
    /// Gives back the start pose of the animated properties; the animation writes nothing more. An entity that left the world is not
    /// touched. False when nothing was written.
    /// <para/>
    /// A property that another animation of <paramref name="running"/> still moves is left to it: the first one that started after
    /// this one takes over the pose to give back, since it found this animation halfway. So the last one to end gives back the pose
    /// the first one found, whatever the order of the ends.
    /// </summary>
    /// <param name="running">The animations that give their pose back and are not over, in the order of their starts, without this one.</param>
    /// <param name="startedAfter">Index in <paramref name="running"/> of the first animation that started after this one.</param>
    public bool Restore(List<CutsceneTransformAnimation> running, int startedAfter)
    {
        if (_isOver)
        {
            return false;
        }

        _isOver = true;
        if (!ReferenceEquals(_entity.World, _world) || !ReferenceEquals(_entity.RootComponent, Root))
        {
            return false;
        }

        bool isWritten = false;
        if (_position != null)
        {
            if (!IsMovedByAnother(VisualEffectProperty.Position, running, startedAfter, out CutsceneTransformAnimation next))
            {
                Root.LocalPosition = _restoredPosition;
                isWritten = true;
            }
            else if (next != null)
            {
                next._restoredPosition = _restoredPosition;
            }
        }

        if (_rotation != null)
        {
            if (!IsMovedByAnother(VisualEffectProperty.Rotation, running, startedAfter, out CutsceneTransformAnimation next))
            {
                Root.LocalOrientation = _restoredOrientation;
                isWritten = true;
            }
            else if (next != null)
            {
                next._restoredOrientation = _restoredOrientation;
            }
        }

        if (_scale != null)
        {
            if (!IsMovedByAnother(VisualEffectProperty.Scale, running, startedAfter, out CutsceneTransformAnimation next))
            {
                Root.LocalScale = _restoredScale;
                isWritten = true;
            }
            else if (next != null)
            {
                next._restoredScale = _restoredScale;
            }
        }

        return isWritten;
    }

    /// <summary>
    /// Whether another running animation moves this property of the same root; <paramref name="next"/> is the first one of them that
    /// started after this animation, null when they all started before.
    /// </summary>
    private bool IsMovedByAnother(VisualEffectProperty property, List<CutsceneTransformAnimation> running, int startedAfter, out CutsceneTransformAnimation next)
    {
        bool isMoved = false;
        for (int index = 0; index < running.Count; index++)
        {
            CutsceneTransformAnimation other = running[index];
            if (ReferenceEquals(other.Root, Root) && other.HasTrack(property))
            {
                isMoved = true;
                if (index >= startedAfter)
                {
                    next = other;
                    return true;
                }
            }
        }

        next = null;
        return isMoved;
    }

    private bool HasTrack(VisualEffectProperty property) => property switch
    {
        VisualEffectProperty.Position => _position != null,
        VisualEffectProperty.Rotation => _rotation != null,
        VisualEffectProperty.Scale => _scale != null,
        _ => false,
    };

    private void Write(Vector4 position, Vector4 rotation, Vector4 scale)
    {
        if (_position != null)
        {
            var offset = new Vector3(position.X, position.Y, position.Z);
            Root.LocalPosition = _startPosition + (_offsetInEntityAxes ? Vector3.Transform(offset, _startOrientation) : offset);
        }

        if (_rotation != null)
        {
            // In the axes of the entity: the angles first, then its start orientation. No angle gives that orientation back exactly.
            var angles = new Vector3(rotation.X, rotation.Y, rotation.Z);
            Root.LocalOrientation = angles == Vector3.Zero
                ? _startOrientation
                : Quaternion.Normalize(Quaternion.Concatenate(VisualEffectRuntime.ComposeRotation(angles), _startOrientation));
        }

        if (_scale != null)
        {
            Root.LocalScale = _startScale * ReadScale(_scale, scale);
        }
    }

    private static Vector3 ReadScale(EffectTrack track, Vector4 value)
        => track.Kind == EffectTrackKind.Vector3 ? new Vector3(value.X, value.Y, value.Z) : new Vector3(value.X);

    // A play that does not give a parameter an action names is invalid, so the value is there.
    private static float GetMultiplier(EffectTrack track, CutsceneDirector owner)
        => track?.ScaleByParameter is { } name && owner.TryGetPlayParameter(name, out float value) ? value : 1f;
}
