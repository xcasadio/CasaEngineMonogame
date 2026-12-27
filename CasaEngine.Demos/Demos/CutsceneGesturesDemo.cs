using System;
using System.Collections.Generic;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A generic attack played as one cutscene asset on two pairs of skinned actors, "attacker" and "target", at the same time.
/// The asset declares the roles <c>attacker</c> and <c>target</c> and the play parameter <c>reach</c>, and its actions are the
/// entity gestures: <c>FaceEntity</c>, <c>MoveRelative</c>, <c>PlayClip</c>, <c>Event</c>, <c>PlaySound</c> on a bone of an entity, following it (ADR-0317),
/// <c>MoveBy</c> and <c>RestoreTransform</c>. Each pair is played by its own director (the world one, and one from
/// <see cref="WorldRuntimeSystems.CreateCutsceneDirector"/>), with its own roles and its own <c>reach</c>.
/// <para/>
/// The actions do not know what a hit means: the <c>hit</c> event is the game's cue. The demo answers it by playing a reaction
/// clip on the target of that play, with <see cref="SkinnedMeshComponent.PlayAnimation(string, bool)"/>.
/// <para/>
/// The actors are plain skinned entities: no dynamic body and no character controller, which a gesture refuses.
/// <para/>
/// Types to look at: <see cref="CutsceneAsset"/>, <see cref="CutsceneDirector"/>
/// (<see cref="CutsceneDirector.Play(CutsceneAsset, IReadOnlyDictionary{string, Entity}, IReadOnlyDictionary{string, float})"/>),
/// <see cref="FaceEntityCutsceneActionData"/>, <see cref="MoveRelativeCutsceneActionData"/>,
/// <see cref="PlayClipCutsceneActionData"/>, <see cref="MoveByCutsceneActionData"/> and
/// <see cref="RestoreTransformCutsceneActionData"/>.
/// </summary>
public sealed class CutsceneGesturesDemo : Demo
{
    private const string AttackerRole = "attacker";
    private const string TargetRole = "target";
    private const string ReachParameter = "reach";

    // The clips of the model asset. It has no attack and no hit clip: Run, played once, stands for the attack, and TPose, a
    // one frame pose that is held after its end, stands for the reaction.
    private const string IdleClip = "Idle";
    private const string MovingClip = "Walk";
    private const string AttackClip = "Run";
    private const string ReactionClip = "TPose";

    // Soldier.glb Run: the right-hand joint reaches its most forward position (-Z = -0.491 m) at 0.1 s.
    // Measured from the interpolated joint hierarchy, comparing both hands and both feet over the whole clip.
    private const float AttackHitSeconds = 0.1f;
    private const float RestartDelaySeconds = 1.5f;
    private const int TraceLineCount = 9;

    // A spatial click (Spatial3D, inverse distance clamped from 2 m), played on the head of the target and following it
    // (ADR-0317), and heard by the listener of the camera: the front pair is heard nearer and louder than the back one.
    private static readonly Guid HitSoundAssetId = new("6d2e9a41-7c35-4f08-b1d6-93a5e0c47f12");
    private const string HitBone = "mixamorig:Head";

    private readonly List<Lane> _lanes = [];
    private readonly List<string> _trace = [];
    private readonly StringBuilder _traceText = new(512);
    private CasaEngineGame? _game;
    private World? _world;
    private CutsceneAsset? _cutsceneAsset;
    private bool _autoPlayPending;

    public override string Title => "Cutscene gestures demo";

    public override string Description =>
        "One generic attack, written as a cutscene asset, plays on two pairs of animated actors at once. The attacker turns " +
        "towards the target, walks up to it, plays an attack clip, raises a hit event, steps back and returns to its start " +
        "pose. The two pairs run on two directors and give a different reach, so the attackers stop at different distances. " +
        "On the hit event the demo plays a reaction clip on the target.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart both plays from the start", "Cutscene.Restart"),
        DemoControl.ForActions("stop both plays where they are", "Cutscene.Stop"),
        DemoControl.ForActions("put the actors back on their start pose and restart", "Cutscene.Reset"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The asset names the roles attacker and target, not entities: the same data drives the front pair and the back pair.",
        "The front attacker stops one metre from its target; the back pair gives a reach of 1.5 m, so its attacker stops 2.5 m away.",
        "The attacker restores its own start pose at the end; the target holds the reaction pose the game started on the hit event.",
        "The hit sound starts on the head of the target and follows it; the listener is on the camera, so the front hit is louder.",
        "Each pair starts again by itself after its play has ended.",
    };

    public override string DocumentationPath => "docs/engine/cutscene_commandes_sequentielles_async_coroutine.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        var graphicsDevice = game.GraphicsDevice;

        // One model asset, shared by the four actors, as the skinned mesh demos do. It holds its own clips: Idle, Walk, Run, TPose.
        var riggedModel = game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb");
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);

        // The front pair is played by the world's own director, with no extra reach; the back pair by an extra director, against
        // a bigger target and with a reach of 1.5 m.
        _lanes.Add(new Lane("Front", skinnedMesh, _world, _world.RuntimeSystems.CutsceneDirector, false, new Vector3(-2.2f, 0f, 1.6f), 1f, 0f));
        _lanes.Add(new Lane("Back", skinnedMesh, _world, _world.RuntimeSystems.CreateCutsceneDirector(), true, new Vector3(-2.2f, 0f, -1.6f), 1.6f, 1.5f));

        for (int index = 0; index < _lanes.Count; index++)
        {
            _lanes[index].Trace = AddTrace;
        }

        _world.AddEntity(CreateGround(graphicsDevice));

        _cutsceneAsset = CreateAsset();
        _autoPlayPending = true;
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = "CutsceneGesturesDemoCamera" };
        var camera = new PerspectiveCameraComponent();
        entity.RootComponent = camera;

        // The ears of the demo: a listener under the camera, so the spatial hit sound is heard from where the scene is seen.
        camera.AddChildComponent(new AudioListenerComponent());
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        camera.SetPositionAndTarget(new Vector3(0.5f, 3.2f, 9.5f), new Vector3(0.5f, 0.9f, 0f));
    }

    public override void Update(GameTime gameTime)
    {
        TryAutoPlay();

        float deltaSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        for (int index = 0; index < _lanes.Count; index++)
        {
            // A play that completed starts again after a pause; the restart is made here, never inside the Ended handler.
            if (_lanes[index].TickRestart(deltaSeconds) && _cutsceneAsset != null)
            {
                _lanes[index].PlayFromStart(_cutsceneAsset);
            }
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart") || DemoInput.WasPressed(_game, "Cutscene.Reset"))
        {
            PlayFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            for (int index = 0; index < _lanes.Count; index++)
            {
                _lanes[index].Director.Stop();
            }
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null)
        {
            return;
        }

        var font = game.FontSystem.GetFont(14);
        _traceText.Clear();
        _traceText.AppendLine("=== Cutscene gestures: events, with the clock of their play ===");
        for (int index = 0; index < _trace.Count; index++)
        {
            _traceText.AppendLine(_trace[index]);
        }

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _traceText.ToString(), new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The world is cleared before Clean: its directors stay registered, so the extra one is released here and the world's
        // own one is only stopped.
        for (int index = 0; index < _lanes.Count; index++)
        {
            _lanes[index].Release(_world);
        }

        _lanes.Clear();
        _trace.Clear();
        _cutsceneAsset = null;
        _world = null;
        _game = null;
        _autoPlayPending = false;
    }

    // The asset, built in code so that the demo does not depend on a file: the same data is what a .cutscene file holds, and the
    // editor edits these actions. Two roles and one play parameter; the actions name the roles, never an entity.
    private static CutsceneAsset CreateAsset()
    {
        string attacker = CutsceneRoles.ToReference(AttackerRole);
        string target = CutsceneRoles.ToReference(TargetRole);

        var asset = new CutsceneAsset
        {
            Name = "GesturesDemo",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    // 1. Turn towards the target.
                    new FaceEntityCutsceneActionData { EntityName = attacker, TowardName = target, Seconds = 0.3f },

                    // 2. Walk up to one metre from the target, plus the reach of this play, while the walk clip plays.
                    new ParallelCutsceneActionData
                    {
                        Actions =
                        {
                            new MoveRelativeCutsceneActionData
                            {
                                EntityName = attacker,
                                TowardName = target,
                                StopDistance = 1f,
                                StopDistanceAddParameter = ReachParameter,
                                Seconds = 0.6f,
                            },
                            new PlayClipCutsceneActionData { EntityName = attacker, Clip = MovingClip, Loop = true, Wait = PlayClipWait.None },
                        },
                    },
                    new EventCutsceneActionData { Name = "arrived" },

                    // 3. The clip continues after the impact; the parallel action waits for both branches.
                    new ParallelCutsceneActionData
                    {
                        Actions =
                        {
                            new PlayClipCutsceneActionData { EntityName = attacker, Clip = AttackClip, Wait = PlayClipWait.End },
                            new SequenceCutsceneActionData
                            {
                                Actions =
                                {
                                    new AtCutsceneActionData
                                    {
                                        Seconds = AttackHitSeconds,
                                        Actions =
                                        {
                                            new EventCutsceneActionData { Name = "hit" },
                                            new PlaySoundCutsceneActionData { SoundAssetId = HitSoundAssetId, EntityName = target, Bone = HitBone, Follow = true },
                                        },
                                    },
                                },
                            },
                        },
                    },

                    // 4. A step back, in the frame of the attacker: its back is +Z, because its front is -Z.
                    new MoveByCutsceneActionData { EntityName = attacker, Offset = new Vector3(0f, 0f, 0.8f), Seconds = 0.4f },

                    // 5. Back to the position and the rotation it had when the play started.
                    new RestoreTransformCutsceneActionData { EntityName = attacker, Position = true, Rotation = true, Seconds = 0.4f },
                    new EventCutsceneActionData { Name = "done" },
                },
            },
        };
        asset.Roles.Add(AttackerRole);
        asset.Roles.Add(TargetRole);
        return asset;
    }

    private void AddTrace(string line)
    {
        _trace.Add(line);
        while (_trace.Count > TraceLineCount)
        {
            _trace.RemoveAt(0);
        }
    }

    // Starts the first play once the actors have a world; Initialize only raises the flag.
    private void TryAutoPlay()
    {
        if (!_autoPlayPending || _lanes.Count == 0 || _lanes[0].Attacker.World == null)
        {
            return;
        }

        _autoPlayPending = false;
        PlayFromStart();
    }

    private void PlayFromStart()
    {
        if (_cutsceneAsset == null)
        {
            return;
        }

        for (int index = 0; index < _lanes.Count; index++)
        {
            _lanes[index].PlayFromStart(_cutsceneAsset);
        }
    }

    private static Entity CreateGround(GraphicsDevice graphicsDevice)
    {
        var entity = new Entity { Name = "GesturesGround" };
        var ground = new StaticModelComponent();
        ground.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(14f, 0.08f, 8f));
        ground.StaticModel.Meshes[0].Initialize(graphicsDevice);
        ground.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = new Color(86, 114, 96) };
        ground.Position = new Vector3(0f, -0.04f, 0f);
        entity.RootComponent = ground;
        return entity;
    }

    /// <summary>One attacker and its target, a director, the roles and the play parameter of their play.</summary>
    private sealed class Lane
    {
        private readonly string _name;
        private readonly bool _ownsDirector;
        private readonly SkinnedMeshComponent _attackerMesh;
        private readonly SkinnedMeshComponent _targetMesh;
        private readonly Vector3 _attackerStart;
        private readonly Vector3 _targetStart;
        private readonly Quaternion _targetFacing;
        private readonly Dictionary<string, Entity> _roles = [];
        private readonly Dictionary<string, float> _parameters = [];
        private float _restartTimer = -1f;

        public Lane(string name, SkinnedMesh skinnedMesh, World world, CutsceneDirector director, bool ownsDirector, Vector3 attackerStart, float targetScale, float reach)
        {
            _name = name;
            _ownsDirector = ownsDirector;
            _attackerStart = attackerStart;
            _targetStart = new Vector3(1.6f, 0f, attackerStart.Z);

            // The model faces -Z. The attacker starts that way and turns towards the target in the play; the target starts
            // turned towards the attacker (a quarter turn to the left, which takes -Z onto -X).
            _targetFacing = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);

            _attackerMesh = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = true, ReceiveShadows = true };
            Attacker = new Entity { Name = "Gestures" + name + "Attacker", RootComponent = _attackerMesh };
            _targetMesh = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = true, ReceiveShadows = true };
            Target = new Entity { Name = "Gestures" + name + "Target", RootComponent = _targetMesh };
            _targetMesh.LocalScale = new Vector3(targetScale);

            world.AddEntity(Attacker);
            world.AddEntity(Target);

            Director = director;
            Director.EventRaised += OnEvent;
            Director.ActionStarted += OnActionStarted;
            Director.ActionEnded += OnActionEnded;
            Director.Ended += OnEnded;

            // The roles are bound by each play, and so is the reach: the asset reads a number named "reach".
            _roles[AttackerRole] = Attacker;
            _roles[TargetRole] = Target;
            _parameters[ReachParameter] = reach;
            ResetPose();
        }

        public Entity Attacker { get; }

        public Entity Target { get; }

        public CutsceneDirector Director { get; }

        public Action<string>? Trace { get; set; }

        public void PlayFromStart(CutsceneAsset asset)
        {
            _restartTimer = -1f;
            Director.Stop();
            ResetPose();
            Director.Play(asset, _roles, _parameters);
        }

        // True when the pause that follows a completed play is over.
        public bool TickRestart(float deltaSeconds)
        {
            if (_restartTimer < 0f)
            {
                return false;
            }

            _restartTimer -= deltaSeconds;
            return _restartTimer < 0f;
        }

        public void Release(World? world)
        {
            Director.EventRaised -= OnEvent;
            Director.ActionStarted -= OnActionStarted;
            Director.ActionEnded -= OnActionEnded;
            Director.Ended -= OnEnded;
            if (_ownsDirector)
            {
                world?.RuntimeSystems.ReleaseCutsceneDirector(Director);
            }
            else
            {
                Director.Stop();
            }
        }

        // The start pose of both actors: the pose the play captures for the attacker, and the idle clip on both.
        private void ResetPose()
        {
            _attackerMesh.LocalPosition = _attackerStart;
            _attackerMesh.LocalOrientation = Quaternion.Identity;
            _targetMesh.LocalPosition = _targetStart;
            _targetMesh.LocalOrientation = _targetFacing;
            _attackerMesh.AnimationPlaybackSpeed = 1f;
            _attackerMesh.PlayAnimation(IdleClip, true);
            _targetMesh.PlayAnimation(IdleClip, true);
        }

        // The game decides what an event means. "hit" starts the reaction clip on the target of this play: the action tree
        // never plays a clip on it, so the game drives it.
        private void OnEvent(in CutsceneEventNotification notification)
        {
            string line = $"{_name} ({(_ownsDirector ? "extra" : "world")} director): '{notification.Name}' at {notification.ElapsedSeconds:0.000} s, reach {_parameters[ReachParameter]:0.0} m";
            Logs.WriteInfo($"[CutsceneGesturesDemo] {line}");
            Trace?.Invoke(line);

            if (string.Equals(notification.Name, "hit", StringComparison.Ordinal))
            {
                _targetMesh.PlayAnimation(ReactionClip, false);
            }
        }

        private void OnActionStarted(in CutsceneActionNotification notification)
        {
            if (notification.Action is PlayClipCutsceneActionData { Clip: AttackClip })
            {
                Logs.WriteInfo($"[CutsceneGesturesDemo] {_name}: Run started at {notification.ElapsedSeconds:0.000} s");
            }
            else if (notification.Action is MoveByCutsceneActionData)
            {
                Logs.WriteInfo($"[CutsceneGesturesDemo] {_name}: recoil started at {notification.ElapsedSeconds:0.000} s");
            }
        }

        private void OnActionEnded(in CutsceneActionNotification notification)
        {
            if (notification.Action is PlayClipCutsceneActionData { Clip: AttackClip })
            {
                Logs.WriteInfo($"[CutsceneGesturesDemo] {_name}: Run ended at {notification.ElapsedSeconds:0.000} s");
            }
        }

        private void OnEnded(object? sender, CutsceneEndedEventArgs args)
        {
            if (args.State == CutsceneRuntimeState.Completed)
            {
                _restartTimer = RestartDelaySeconds;
            }
            else if (args.State != CutsceneRuntimeState.Stopped)
            {
                Logs.WriteWarning($"[CutsceneGesturesDemo] {_name}: the play ended as {args.State}.");
            }
        }
    }
}
