using System;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// The sprite of the preview of a directional animation: an <see cref="AnimatedSpriteComponent"/> that faces the camera and plays
/// the set, seen from the angle chosen by the user. The camera of the preview does not move (it looks along -Z): the entity turns
/// under it, so the engine itself chooses the direction. The preview worlds do not advance their animated sprites, so
/// <see cref="Advance"/> drives the time.
/// </summary>
internal sealed class DirectionalAnimation2dPreview
{
    private AnimatedSpriteComponent _component;
    private float _durationSeconds;
    private bool _isLooping;
    private float _angleDegrees;

    public Entity Entity { get; private set; }

    public bool IsPlaying { get; private set; } = true;

    public float TimeSeconds { get; private set; }

    public bool CanPlay => _component != null && _durationSeconds > 0f;

    /// <summary>
    /// The angle the set is seen from, as the angles of its directions: from the forward of the entity to the camera. Changing it
    /// only turns the entity: the animation goes on.
    /// </summary>
    public float AngleDegrees
    {
        get => _angleDegrees;
        set
        {
            _angleDegrees = value;
            ApplyAngle();
        }
    }

    /// <summary>Puts the set in a preview world. The angle, the time and the play state are kept, so an edit does not restart the preview.</summary>
    public void Attach(World world, DirectionalAnimation2d animation)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(animation);

        var component = new AnimatedSpriteComponent
        {
            CreatePhysicsForEachFrame = false,
            OrientationMode = SpriteOrientationMode.FaceCamera,
        };
        var entity = new Entity
        {
            Name = "Directional Animation Preview",
            RootComponent = component,
        };
        world.AddEntity(entity);
        Bind(entity, component, animation);
    }

    /// <summary>Plays the set on a component that is already in its world.</summary>
    internal void Bind(Entity entity, AnimatedSpriteComponent component, DirectionalAnimation2d animation)
    {
        component.AddDirectionalAnimation(animation);
        component.SetCurrentAnimation(animation, true);
        component.IsPlaybackPaused = true;

        Entity = entity;
        _component = component;
        _durationSeconds = component.CurrentAnimation.Animation2dData.GetDurationSeconds();
        _isLooping = component.CurrentAnimation.Animation2dData.AnimationType == AnimationType.Loop;
        ApplyAngle();
        Seek(TimeSeconds);
    }

    /// <summary>Forgets the sprite; the angle, the time and the play state are kept for the next one.</summary>
    public void Detach()
    {
        Entity = null;
        _component = null;
        _durationSeconds = 0f;
    }

    /// <summary>Plays from the current time, or from the start when the animation is at its end.</summary>
    public void Play()
    {
        if (!_isLooping && TimeSeconds >= _durationSeconds)
        {
            Seek(0f);
        }

        IsPlaying = true;
    }

    public void Pause() => IsPlaying = false;

    public void Stop()
    {
        IsPlaying = false;
        Seek(0f);
    }

    public void Advance(float elapsedSeconds)
    {
        // The component goes back to its start when its world loads it, after Attach.
        if (_component != null && _component.CurrentAnimationTimeSeconds != TimeSeconds)
        {
            Seek(TimeSeconds);
        }

        if (!IsPlaying || !CanPlay)
        {
            return;
        }

        var time = TimeSeconds + Math.Max(0f, elapsedSeconds);
        if (time >= _durationSeconds)
        {
            if (_isLooping)
            {
                time %= _durationSeconds;
            }
            else
            {
                time = _durationSeconds;
                IsPlaying = false;
            }
        }

        Seek(time);
    }

    private void Seek(float timeSeconds)
    {
        if (_component == null)
        {
            TimeSeconds = 0f;
            return;
        }

        TimeSeconds = Math.Clamp(timeSeconds, 0f, Math.Max(0f, _durationSeconds));
        _component.SeekCurrentAnimation(TimeSeconds);
    }

    // Without a rotation, the entity looks along -Z like the camera, which sees its back: 180 degrees.
    private void ApplyAngle()
    {
        if (_component != null)
        {
            _component.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(180f - _angleDegrees));
        }
    }
}
