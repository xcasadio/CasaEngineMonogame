using System;
using System.Collections.Generic;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.WalkMeshes;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scripting;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.WalkMeshSample;

/// <summary>
/// The script of the world of the walk mesh sample. The engine does the walking (the walk mesh, the steps, the walls, the solids,
/// the segment events, the moves); this script only gives the intentions: the keyboard of the player, the two scripted
/// characters, the lock of the gate, the jump over the pit and the ladder. It reads its places from the data: the points of the
/// walk mesh (waypoints, ends of the ladder) and the flag of the gate triangles. The walk of the startup cutscene (a FollowPath,
/// ADR-0401) raises a step event on its points, which the script answers with the step sound; <c>P</c> plays the walk again and <c>C</c> the curved path of the guide.
/// </summary>
public sealed class WalkMeshSampleScript : GameplayProxy
{
    /// <summary>The flag of the triangles of the gate in the collision mesh asset.</summary>
    public const uint GateFlag = 1;

    public const string PlayerName = "player";
    public const string FollowerName = "follower";
    public const string PatrolName = "patrol";

    /// <summary>Distance covered by a jump, in the heading of the player, in metres.</summary>
    public const float JumpDistance = 4f;

    public const float JumpHeight = 1.2f;
    /// <summary>Time a jump lasts, in seconds: 20 steps of 1/60 s.</summary>
    public const float JumpDuration = 20f / 60f;
    public const float LadderSpeed = 1.5f;

    /// <summary>The player takes the ladder when one of its ends is nearer than this, in metres.</summary>
    public const float LadderReach = 1.0f;

    public const float InteractionRange = 1.2f;
    public const float InteractionHalfAngle = MathF.PI / 4f;
    public const float InteractionVerticalGap = 1f;

    /// <summary>The follower sets out again when the player is farther than this, in metres.</summary>
    public const float FollowDistance = 2.2f;

    /// <summary>A scripted walk to a waypoint gives up after this time, in seconds.</summary>
    public const float WalkTimeout = 12f;

    private const float PushedLogInterval = 1f;

    /// <summary>The event the points of the walk raise, and the catalogue name of the sound that answers it.</summary>
    public const string StepEventName = "step";

    public const string StepSoundName = "step-sound";

    /// <summary>The cutscene of the curved path of the guide (ADR-0638).</summary>
    public const string StrollCutsceneName = "stroll-cutscene";

    private World _world;
    private TriangleMeshCollisionField _field;
    private bool _setUp;
    private bool _gateLocked;
    private double _time;
    private double _lastPushedLog = double.NegativeInfinity;
    private int _lastPlayerTriangle = -1;
    private KeyboardState _previousKeyboard;
    private InputComponent _input;

    private Entity _player;
    private CharacterControllerComponent _playerController;
    private Entity _follower;
    private Entity _patrol;
    private ICharacterMotionHandle _followerWalk;
    private ICharacterMotionHandle _patrolWalk;
    private int _patrolIndex = -1;
    private readonly List<Vector3> _waypoints = [];
    private Vector3 _ladderBottom;
    private Vector3 _ladderTop;
    private bool _hasLadder;
    private readonly List<SolidCylinderComponent> _solids = [];

    public override void InitializeWithWorld(World world)
    {
        _world = world;
        _input = world.Game?.InputComponent;
    }

    public override void OnBeginPlay(World world)
    {
    }

    public override void OnEndPlay(World world)
    {
        if (!_setUp)
        {
            return;
        }

        _world.SegmentTriggers.EventRaised -= OnSegmentEvent;
        _world.CutsceneDirector.EventRaised -= OnCutsceneEvent;
        foreach (var solid in _solids)
        {
            solid.Pushed -= OnPushed;
        }

        _solids.Clear();
        _world.CharacterMotion.CancelOwner(this);
        _setUp = false;
    }

    public override void Update(float elapsedTime)
    {
        if (_world == null)
        {
            return;
        }

        if (!_setUp && !TrySetUp())
        {
            return;
        }

        _time += elapsedTime;
        var keyboard = _input != null ? _input.KeyboardManager.State : default;
        UpdatePlayer(keyboard);
        UpdatePatrol();
        UpdateFollower();
        _previousKeyboard = keyboard;
    }

    private bool TrySetUp()
    {
        _field = _world.CollisionField as TriangleMeshCollisionField;
        _player = FindEntity(PlayerName);
        _follower = FindEntity(FollowerName);
        _patrol = FindEntity(PatrolName);
        _playerController = _player?.GetComponent<CharacterControllerComponent>();
        if (_field == null || _playerController == null || _follower == null || _patrol == null)
        {
            return false;
        }

        var points = _world.SegmentTriggers.Points;
        for (var index = 0; index < points.Count; index++)
        {
            var point = points[index];
            switch (point.Kind)
            {
                case "waypoint":
                    _waypoints.Add(point.Position);
                    break;
                case "ladder-bottom":
                    _ladderBottom = point.Position;
                    _hasLadder = true;
                    break;
                case "ladder-top":
                    _ladderTop = point.Position;
                    break;
            }
        }

        SetGateLocked(true);
        _world.SegmentTriggers.EventRaised += OnSegmentEvent;
        _world.CutsceneDirector.EventRaised += OnCutsceneEvent;
        for (var index = 0; index < _world.Entities.Count; index++)
        {
            var solid = _world.Entities[index].GetComponent<SolidCylinderComponent>();
            if (solid != null)
            {
                solid.Pushed += OnPushed;
                _solids.Add(solid);
            }
        }

        Logs.WriteInfo($"WalkMeshSample: {_field.Mesh.TriangleCount} triangles, {_waypoints.Count} waypoints, gate locked. " +
            "Arrows or WASD walk, Space jumps four metres ahead, E climbs the ladder or talks, L locks or unlocks the gate, P plays the walk again.");
        _setUp = true;
        return true;
    }

    // ---- The player ----

    private void UpdatePlayer(KeyboardState keyboard)
    {
        var up = keyboard.IsKeyDown(Keys.Up) || keyboard.IsKeyDown(Keys.W);
        var down = keyboard.IsKeyDown(Keys.Down) || keyboard.IsKeyDown(Keys.S);
        var left = keyboard.IsKeyDown(Keys.Left) || keyboard.IsKeyDown(Keys.A);
        var right = keyboard.IsKeyDown(Keys.Right) || keyboard.IsKeyDown(Keys.D);

        if (Pressed(keyboard, Keys.L))
        {
            SetGateLocked(!_gateLocked);
        }

        if (Pressed(keyboard, Keys.P))
        {
            PlayWalk();
        }

        if (Pressed(keyboard, Keys.C))
        {
            PlayStroll();
        }

        // The walk of the cutscene holds the controller in Disabled while it moves the player (ADR-0401): the keys wait for it.
        if (_playerController.ControlMode == CharacterControlMode.Disabled)
        {
            return;
        }

        var move = _playerController.ExternalMove;
        if (move is LadderMove)
        {
            // On the ladder, up and down are along the ladder: positive intent goes to the top.
            _playerController.SetMoveIntent(new Vector2(0f, (up ? 1f : 0f) - (down ? 1f : 0f)), MoveIntentSource.Player);
            return;
        }

        if (move != null)
        {
            _playerController.SetMoveIntent(Vector2.Zero, MoveIntentSource.Player);
            return;
        }

        // The intent (x, y) walks along x and minus y of the surface: the camera looks towards +y, so up is minus y.
        var intent = new Vector2((right ? 1f : 0f) - (left ? 1f : 0f), (down ? 1f : 0f) - (up ? 1f : 0f));
        _playerController.SetMoveIntent(intent, MoveIntentSource.Player);

        if (Pressed(keyboard, Keys.Space))
        {
            TryJump();
        }
        else if (Pressed(keyboard, Keys.E) && !TryClimb())
        {
            TryTalk();
        }

        var triangle = _playerController.CurrentTriangleId;
        if (triangle != _lastPlayerTriangle)
        {
            _lastPlayerTriangle = triangle;
            Logs.WriteInfo($"WalkMeshSample: the player is on triangle {triangle}.");
        }
    }

    // ---- The walk of the cutscene ----

    private void PlayWalk()
    {
        var director = _world.CutsceneDirector;
        if (director.IsPlaying || _world.StartupCutsceneAssetId == Guid.Empty || _world.Game == null)
        {
            return;
        }

        // ADR-0037: a cutscene is read as a copy that the play owns. The walk starts at its first point, where the player is put.
        director.Play(_world.Game.AssetContentManager.LoadCopy<CutsceneAsset>(_world.StartupCutsceneAssetId));
        Logs.WriteInfo("WalkMeshSample: the walk plays again from its first point.");
    }

    private void PlayStroll()
    {
        var director = _world.CutsceneDirector;
        var stroll = AssetCatalog.Get(StrollCutsceneName);
        if (director.IsPlaying || stroll == null || _world.Game == null)
        {
            return;
        }

        director.Play(_world.Game.AssetContentManager.LoadCopy<CutsceneAsset>(stroll.Id));
        Logs.WriteInfo("WalkMeshSample: the guide follows its curved path.");
    }

    private void OnCutsceneEvent(in CutsceneEventNotification notification)
    {
        if (notification.Action.Name != StepEventName)
        {
            return;
        }

        var audio = _world.Game?.AudioSystemComponent?.Service;
        var sound = AssetCatalog.Get(StepSoundName);
        if (audio == null || sound == null)
        {
            return;
        }

        using var handle = _world.Game.AssetContentManager.Acquire<SoundAsset>(sound.Id);
        audio.PlaySound(handle.Asset);
        Logs.WriteInfo($"WalkMeshSample: step ({notification.Action.Payload}) at {notification.ElapsedSeconds:0.00} s.");
    }

    private bool Pressed(KeyboardState keyboard, Keys key) => keyboard.IsKeyDown(key) && !_previousKeyboard.IsKeyDown(key);

    private void SetGateLocked(bool locked)
    {
        _gateLocked = locked;
        var mesh = _field.Mesh;
        for (var index = 0; index < mesh.TriangleCount; index++)
        {
            if ((mesh.GetTriangle(index).Flags & GateFlag) != 0)
            {
                _field.Locator.SetEntryLocked(index, locked);
            }
        }

        Logs.WriteInfo($"WalkMeshSample: the gate is {(locked ? "locked" : "open")}.");
    }

    private void TryJump()
    {
        var root = _player.RootComponent.Position;
        var heading = _playerController.CurrentHeading;
        var axisA = Axis(_field.HeadingAxisA);
        var axisB = Axis(_field.HeadingAxisB);
        _field.GetHeadingDirection(heading, out var headingA, out var headingB);
        var target = root + (axisA * headingA + axisB * headingB) * JumpDistance;

        // The jump lands on the triangle under the target, at the height of its plane: nothing to land on, no jump.
        var probe = target + Axis(_field.UpAxis) * 0.5f;
        if (!_field.TrySampleGround(probe, 3f, out var ground))
        {
            Logs.WriteInfo("WalkMeshSample: nothing to land on four metres ahead.");
            return;
        }

        target = SetUp(target, ground.GroundHeight + _playerController.Settings.GroundOffset);
        _playerController.BeginExternalMove(JumpMove.WithDuration(root, target, ground.TriangleId, JumpDuration, JumpHeight));
        Logs.WriteInfo($"WalkMeshSample: the player jumps to triangle {ground.TriangleId}.");
    }

    private bool TryClimb()
    {
        if (!_hasLadder)
        {
            return false;
        }

        var offset = Axis(_field.UpAxis) * _playerController.Settings.GroundOffset;
        var bottom = _ladderBottom + offset;
        var top = _ladderTop + offset;
        var root = _player.RootComponent.Position;
        if (Vector3.Distance(root, bottom) > LadderReach && Vector3.Distance(root, top) > LadderReach)
        {
            return false;
        }

        if (!_field.TrySampleGround(_ladderBottom + Axis(_field.UpAxis) * 0.5f, 1f, out var bottomGround)
            || !_field.TrySampleGround(_ladderTop + Axis(_field.UpAxis) * 0.5f, 1f, out var topGround))
        {
            return false;
        }

        _playerController.BeginExternalMove(new LadderMove(bottom, bottomGround.TriangleId, top, topGround.TriangleId, LadderIntentAxis.ForwardBackward, LadderSpeed));
        Logs.WriteInfo("WalkMeshSample: the player takes the ladder (up and down keys).");
        return true;
    }

    private void TryTalk()
    {
        if (_world.Solids.TryFindInteractionTarget(_player, InteractionRange, InteractionHalfAngle, InteractionVerticalGap, out var target))
        {
            Logs.WriteInfo($"WalkMeshSample: the player talks to '{target.Name}'.");
        }
        else
        {
            Logs.WriteInfo("WalkMeshSample: nobody to talk to.");
        }
    }

    // ---- The scripted characters ----

    private void UpdatePatrol()
    {
        if (_waypoints.Count == 0 || (_patrolWalk != null && _patrolWalk.IsActive))
        {
            return;
        }

        _patrolIndex = (_patrolIndex + 1) % _waypoints.Count;
        var options = CharacterMoveToOptions.Default;
        options.StoppingDistance = 0.15f;
        options.TimeoutSeconds = WalkTimeout;
        _patrolWalk = _world.CharacterMotion.MoveTo(_patrol, _waypoints[_patrolIndex], options, this);
    }

    private void UpdateFollower()
    {
        if (_followerWalk != null && _followerWalk.IsActive)
        {
            return;
        }

        var offset = _player.RootComponent.Position - _follower.RootComponent.Position;
        var up = Axis(_field.UpAxis);
        offset -= up * Vector3.Dot(offset, up);
        if (offset.Length() <= FollowDistance)
        {
            return;
        }

        var options = CharacterMoveToOptions.Default;
        options.ArrivalRadius = 1f;
        options.TimeoutSeconds = WalkTimeout;
        _followerWalk = _world.CharacterMotion.MoveTo(_follower, _player, options, this);
    }

    // ---- The events of the engine ----

    private void OnSegmentEvent(SegmentEvent segmentEvent)
    {
        if (segmentEvent.Kind is SegmentEventKind.Touching or SegmentEventKind.Facing)
        {
            return;
        }

        Logs.WriteInfo($"WalkMeshSample: {segmentEvent.Kind} segment {segmentEvent.Segment.Id} ({segmentEvent.Segment.Kind}) by '{segmentEvent.Entity.Name}'.");
    }

    private void OnPushed(SolidCylinderComponent solid, Entity pusher)
    {
        if (_time - _lastPushedLog < PushedLogInterval)
        {
            return;
        }

        _lastPushedLog = _time;
        Logs.WriteInfo($"WalkMeshSample: '{pusher.Name}' pushes '{solid.Owner?.Name}'.");
    }

    // ---- Helpers ----

    private Entity FindEntity(string name)
    {
        for (var index = 0; index < _world.Entities.Count; index++)
        {
            if (_world.Entities[index].Name == name)
            {
                return _world.Entities[index];
            }
        }

        return null;
    }

    private static Vector3 Axis(int axis) => axis switch
    {
        0 => Vector3.UnitX,
        1 => Vector3.UnitY,
        _ => Vector3.UnitZ,
    };

    private Vector3 SetUp(Vector3 position, float height)
    {
        var up = Axis(_field.UpAxis);
        return position - up * Vector3.Dot(position, up) + up * height;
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

    public override IGameplayProxy Clone()
    {
        return new WalkMeshSampleScript();
    }
}
