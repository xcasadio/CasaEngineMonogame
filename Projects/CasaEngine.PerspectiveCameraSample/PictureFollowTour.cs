using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scripting;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.PerspectiveCameraSample;

/// <summary>
/// Shows what a game asks of a <see cref="PictureFollowCameraComponent"/>: the follow itself needs no code. Until a key is pressed, a
/// tour walks the hero around the backdrop and changes the target, with and without a blend, then plays a camera shot. The arrow keys
/// walk the hero; 1 and 2 frame the hero and the friend at once, 3 and 4 in a second and a half; C plays the shot; T starts the tour again.
/// </summary>
public class PictureFollowTour : GameplayProxy
{
    public const string HeroName = "hero", FriendName = "friend";

    /// <summary>Speed of the hero, in world units per second.</summary>
    public const float Speed = 100f;

    public const float BlendSeconds = 1.5f;

    /// <summary>Two laps of the walk, so that the tour starts again without a jump.</summary>
    public const float TourSeconds = 24f;

    /// <summary>Half the width and height of the rectangle the hero walks along: close enough to the edges of the backdrop to stop the picture.</summary>
    public static readonly Vector2 WalkExtent = new(240f, 60f);

    private World _world;
    private PictureFollowCameraComponent _follow;
    private Entity _hero;
    private Entity _friend;
    private KeyboardState _previousKeys;
    private bool _isTouring = true;
    private float _time;

    protected override void InitializePrivate()
    {
        base.InitializePrivate();

        _follow = Owner.GetComponent<PictureFollowCameraComponent>();
    }

    public override void InitializeWithWorld(World world)
    {
        _world = world;
    }

    public override void Update(float elapsedTime)
    {
        _hero ??= FindEntity(HeroName);
        _friend ??= FindEntity(FriendName);
        if (_follow == null || _hero == null || _friend == null)
        {
            return;
        }

        float before = _time;
        _time += elapsedTime;
        ReadKeys(elapsedTime);
        if (_isTouring)
        {
            Tour(before, _time);
            _time %= TourSeconds;
        }
    }

    private void Tour(float from, float to)
    {
        Vector3 position = _hero.RootComponent.LocalPosition;
        Vector2 place = PlaceOnWalk(to * Speed);
        _hero.RootComponent.LocalPosition = new Vector3(place, position.Z);

        if (Passes(7f))
        {
            _follow.Follow(_friend, Vector3.Zero, BlendSeconds);
        }
        else if (Passes(14f))
        {
            _follow.Follow(_hero, Vector3.Zero, BlendSeconds);
        }
        else if (Passes(18f))
        {
            _follow.Target = _friend;
        }
        else if (Passes(19.5f))
        {
            _follow.Target = _hero;
        }
        else if (Passes(21f))
        {
            PlayShot();
        }

        bool Passes(float seconds) => from < seconds && to >= seconds;
    }

    private void ReadKeys(float elapsedTime)
    {
        if (_world?.Game?.InputComponent is not { } input)
        {
            return;
        }

        KeyboardState keys = input.KeyboardManager.State;
        var direction = new Vector2(
            (keys.IsKeyDown(Keys.Right) ? 1f : 0f) - (keys.IsKeyDown(Keys.Left) ? 1f : 0f),
            (keys.IsKeyDown(Keys.Up) ? 1f : 0f) - (keys.IsKeyDown(Keys.Down) ? 1f : 0f));
        if (direction != Vector2.Zero)
        {
            _isTouring = false;
            Vector3 position = _hero.RootComponent.LocalPosition;
            Vector2 place = new Vector2(position.X, position.Y) + Vector2.Normalize(direction) * Speed * elapsedTime;
            _hero.RootComponent.LocalPosition = new Vector3(Vector2.Clamp(place, -WalkExtent, WalkExtent), position.Z);
        }

        if (IsPressed(Keys.D1))
        {
            Choose(_hero, 0f);
        }
        else if (IsPressed(Keys.D2))
        {
            Choose(_friend, 0f);
        }
        else if (IsPressed(Keys.D3))
        {
            Choose(_hero, BlendSeconds);
        }
        else if (IsPressed(Keys.D4))
        {
            Choose(_friend, BlendSeconds);
        }
        else if (IsPressed(Keys.C))
        {
            _isTouring = false;
            PlayShot();
        }
        else if (IsPressed(Keys.T))
        {
            _isTouring = true;
            _time = 0f;
            _follow.Target = _hero;
        }

        _previousKeys = keys;

        bool IsPressed(Keys key) => keys.IsKeyDown(key) && !_previousKeys.IsKeyDown(key);
    }

    private void Choose(Entity target, float seconds)
    {
        _isTouring = false;
        _follow.Follow(target, Vector3.Zero, seconds);
    }

    /// <summary>A shot on the friend: the cutscene frames the picture alone, then the camera and the follow are given back.</summary>
    private void PlayShot()
    {
        CutsceneDirector director = _world.RuntimeSystems.CutsceneDirector;
        if (director.IsPlaying)
        {
            return;
        }

        var shot = new CameraShotCutsceneActionData
        {
            EntityName = Owner.Name,
            Eye = new CameraShotPointData { Target = FriendName, Offset = new Vector3(-50f, 20f, 90f) },
            Focus = new CameraShotPointData { Target = FriendName },
        };
        var scene = new SequenceCutsceneActionData();
        scene.Actions.Add(shot);
        scene.Actions.Add(new WaitCutsceneActionData { Seconds = 2f });
        director.Play(new CutsceneAsset { Name = "shot-on-the-friend", RootAction = scene });
    }

    /// <summary>The point of the rectangle <paramref name="distance"/> units after its bottom left corner, turning by the bottom right one.</summary>
    public static Vector2 PlaceOnWalk(float distance)
    {
        Vector2 size = WalkExtent * 2f;
        distance %= 2f * (size.X + size.Y);
        if (distance < size.X)
        {
            return new Vector2(-WalkExtent.X + distance, -WalkExtent.Y);
        }

        distance -= size.X;
        if (distance < size.Y)
        {
            return new Vector2(WalkExtent.X, -WalkExtent.Y + distance);
        }

        distance -= size.Y;
        return distance < size.X
            ? new Vector2(WalkExtent.X - distance, WalkExtent.Y)
            : new Vector2(-WalkExtent.X, WalkExtent.Y - (distance - size.X));
    }

    private Entity FindEntity(string name)
    {
        foreach (Entity entity in _world.Entities)
        {
            if (entity.Name == name)
            {
                return entity;
            }
        }

        return null;
    }

    public override void Draw()
    {
    }

    public override void OnHit(Collision collision)
    {
    }

    public override void OnHitEnded(Collision collision)
    {
    }

    public override void OnBeginPlay(World world)
    {
    }

    public override void OnEndPlay(World world)
    {
    }

    public override IGameplayProxy Clone()
    {
        return new PictureFollowTour();
    }
}
