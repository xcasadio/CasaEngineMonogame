using System;
using System.Collections.Generic;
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
/// Plays one cutscene asset on two entities at the same time. The asset declares a role, <c>attacker</c>, and its
/// actions target <c>$attacker</c> instead of an entity name: each play binds the role to its own entity. The two plays run
/// on two directors of the world, because a director plays one cutscene at a time. An Event action tells the game that the
/// attacker has arrived, and the demo answers by changing the tint of that attacker. A second Event asks the player, and
/// a WaitSignal action holds the play until the game answers with <see cref="CutsceneDirector.Signal"/>.
/// <para/>
/// Types to look at: <see cref="CutsceneAsset"/> (<see cref="CutsceneAsset.Roles"/>), <see cref="CutsceneDirector"/>
/// (<see cref="CutsceneDirector.Play(CutsceneAsset, IReadOnlyDictionary{string, Entity})"/> and
/// <see cref="CutsceneDirector.EventRaised"/>), <see cref="WorldRuntimeSystems.CreateCutsceneDirector"/> and
/// <see cref="EventCutsceneActionData"/>, <see cref="WaitSignalCutsceneActionData"/> and <see cref="CutsceneDirector.Signal"/>.
/// </summary>
public sealed class CutsceneRolesDemo : Demo
{
    private const string AttackerRole = "attacker";
    private const string AnswerAction = "Cutscene.Answer";
    private const string AnswerSignal = "answered";
    private static readonly Vector3 Target = new(4f, 0.5f, 0f);
    private static readonly Color FlashColor = new(236, 190, 46);

    private readonly List<Lane> _lanes = [];
    private CasaEngineGame? _game;
    private World? _world;
    private CutsceneAsset? _cutsceneAsset;
    private bool _autoPlayPending;
    private string _askText = string.Empty;

    public override string Title => "Cutscene roles demo";

    public override string Description =>
        "One cutscene asset plays on two cubes at once. The asset targets a role, $attacker, and each play binds it to " +
        "its own cube; two extra directors of the world run the two plays. An Event action tells the demo that the " +
        "cube has arrived, and the demo flashes that cube. Then each play asks the player and waits: a WaitSignal " +
        "action holds it until the demo signals \"answered\".";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("restart both plays from the start", "Cutscene.Restart"),
        DemoControl.ForActions("stop both plays where they are", "Cutscene.Stop"),
        DemoControl.ForActions("put the cubes back on their start marker and restart", "Cutscene.Reset"),
        DemoControl.ForActions("answer the cubes that wait: signal \"answered\" to their plays", AnswerAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The asset names a role, not an entity: the same data drives the red cube and the blue one.",
        "The two cubes move at different speeds because each play has its own director and clock.",
        "Each cube flashes gold when its Event action raises \"arrived\".",
        "Then its play raises \"ask\" and waits on a WaitSignal action: the cube stays gold until the answer key is pressed.",
        "The answer only goes to the plays that asked: a signal sent earlier would be kept, and would let the wait go at once.",
    };

    public override string DocumentationPath => "docs/engine/cutscene_commandes_sequentielles_async_coroutine.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        var graphicsDevice = game.GraphicsDevice;

        // Two lanes, one asset. The lane is where a role gets bound: its cube is the entity of the "attacker" role of its play.
        _lanes.Add(new Lane("Red", graphicsDevice, _world, new Vector3(-5f, 0.5f, -1.5f), new Color(190, 86, 74), 3.5f));
        _lanes.Add(new Lane("Blue", graphicsDevice, _world, new Vector3(-5f, 0.5f, 1.5f), new Color(74, 128, 190), 2f));

        // Scenery only: the target both cubes walk towards, and a ground.
        _world.AddEntity(CreateMarker(graphicsDevice, "RolesTarget", Target, new Color(210, 182, 74)));
        _world.AddEntity(CreateGround(graphicsDevice));

        _cutsceneAsset = CreateAsset();
        _askText = "Press " + DemoBindingText.KeyboardText([DemoInput.Describe(game, AnswerAction)]) + " to continue";
        _autoPlayPending = true;
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = "CutsceneRolesDemoCamera" };
        var camera = new PerspectiveCameraComponent();
        entity.RootComponent = camera;
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        camera.SetPositionAndTarget(new Vector3(0f, 7f, 12f), new Vector3(0f, 0.5f, 0f));
    }

    public override void Update(GameTime gameTime)
    {
        TryAutoPlay();

        if (DemoInput.WasPressed(_game, "Cutscene.Restart") || DemoInput.WasPressed(_game, "Cutscene.Reset"))
        {
            PlayFromStart();
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            for (int index = 0; index < _lanes.Count; index++)
            {
                _lanes[index].Stop();
            }
        }

        // The game holds the sequence: a lane that asked gets the signal its WaitSignal action waits for.
        if (DemoInput.WasPressed(_game, AnswerAction))
        {
            for (int index = 0; index < _lanes.Count; index++)
            {
                _lanes[index].Answer();
            }
        }
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || !IsAnyLaneAsking())
        {
            return;
        }

        var font = game.FontSystem.GetFont(24);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _askText, new Vector2(20f, 20f), Color.White);
        spriteBatch.End();
    }

    public override void Clean()
    {
        // The world is cleared before Clean: its directors stay registered, so the two extra ones are released here.
        for (int index = 0; index < _lanes.Count; index++)
        {
            _lanes[index].Release(_world);
        }

        _lanes.Clear();
        _cutsceneAsset = null;
        _world = null;
        _game = null;
        _autoPlayPending = false;
        _askText = string.Empty;
    }

    // The asset, built in code here so that the demo does not depend on a file: the same data is what a .cutscene file holds,
    // and the editor edits the roles and the Event action of such a file.
    private static CutsceneAsset CreateAsset()
    {
        var asset = new CutsceneAsset
        {
            Name = "RolesDemo",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new MoveToCutsceneActionData
                    {
                        EntityName = CutsceneRoles.ToReference(AttackerRole),
                        Destination = Target,
                        StoppingDistance = 1.6f,
                        TimeoutSeconds = 15f,
                    },
                    new EventCutsceneActionData { Name = "arrived", Payload = "gold" },
                    new AtCutsceneActionData
                    {
                        Seconds = 0.6f,
                        Actions =
                        {
                            new EventCutsceneActionData { Name = "ask" },
                            // Held until the game calls Signal("answered"); no timeout, so the play waits for the player.
                            new WaitSignalCutsceneActionData { Name = AnswerSignal },
                            new EventCutsceneActionData { Name = "done" },
                        },
                    },
                },
            },
        };
        asset.Roles.Add(AttackerRole);
        return asset;
    }

    // Starts the first play once the cubes have a world; Initialize only raises the flag.
    private void TryAutoPlay()
    {
        if (!_autoPlayPending || _lanes.Count == 0 || _lanes[0].Entity.World == null)
        {
            return;
        }

        _autoPlayPending = false;
        PlayFromStart();
    }

    private bool IsAnyLaneAsking()
    {
        for (int index = 0; index < _lanes.Count; index++)
        {
            if (_lanes[index].IsAsking)
            {
                return true;
            }
        }

        return false;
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

    private static Entity CreateMarker(GraphicsDevice graphicsDevice, string name, Vector3 position, Color color)
    {
        var entity = new Entity { Name = name };
        var marker = new StaticModelComponent();
        marker.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(0.35f, 0.08f, 0.35f));
        marker.StaticModel.Meshes[0].Initialize(graphicsDevice);
        marker.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color };
        marker.Position = new Vector3(position.X, 0.04f, position.Z);
        entity.RootComponent = marker;
        return entity;
    }

    private static Entity CreateGround(GraphicsDevice graphicsDevice)
    {
        var entity = new Entity { Name = "RolesGround" };
        var ground = new StaticModelComponent();
        ground.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(12f, 0.08f, 5f));
        ground.StaticModel.Meshes[0].Initialize(graphicsDevice);
        ground.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = new Color(86, 114, 96) };
        ground.Position = new Vector3(0f, -0.08f, 0f);
        entity.RootComponent = ground;
        return entity;
    }

    /// <summary>One cube, its own director, and the binding of the role to that cube.</summary>
    private sealed class Lane
    {
        private readonly string _name;
        private readonly Vector3 _start;
        private readonly Color _baseColor;
        private readonly LitDiffuseMaterial _material;
        private readonly CharacterControllerComponent _controller;
        private readonly Dictionary<string, Entity> _bindings = [];

        public Lane(string name, GraphicsDevice graphicsDevice, World world, Vector3 start, Color color, float speed)
        {
            _name = name;
            _start = start;
            _baseColor = color;

            Entity = new Entity { Name = "Roles" + name };
            // The root component is what the character controller moves, so it carries the position; the cube is its child.
            var root = new LaneRootComponent { Position = start };
            var mesh = new StaticModelComponent();
            mesh.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(0.8f, 1f, 0.8f));
            mesh.StaticModel.Meshes[0].Initialize(graphicsDevice);
            _material = new LitDiffuseMaterial { DiffuseColor = color };
            mesh.StaticModel.Meshes[0].Material = _material;
            root.AddChildComponent(mesh);
            Entity.RootComponent = root;

            // The component a MoveTo action drives. Gravity and ground snapping are zero because the ground is only a mesh.
            _controller = new CharacterControllerComponent
            {
                Settings = new CharacterControllerSettings
                {
                    MaxHorizontalSpeed = speed,
                    Acceleration = 18f,
                    Deceleration = 24f,
                    Gravity = 0f,
                    GroundSnapDistance = 0f,
                }
            };
            Entity.AddComponent(_controller);
            world.AddEntity(Entity);

            // An extra director: the world's own one would play a single cutscene for both cubes.
            Director = world.RuntimeSystems.CreateCutsceneDirector();
            Director.EventRaised += OnEvent;
            _bindings[AttackerRole] = Entity;
        }

        public Entity Entity { get; }

        public CutsceneDirector Director { get; }

        /// <summary>True from the "ask" event of the play until the lane is answered or the play restarts.</summary>
        public bool IsAsking { get; private set; }

        public void Stop()
        {
            Director.Stop();
            IsAsking = false;
        }

        // Only a play that asked gets the signal: a signal sent before its WaitSignal action would be kept and let it go at once.
        public void Answer()
        {
            if (IsAsking)
            {
                IsAsking = false;
                Director.Signal(AnswerSignal);
            }
        }

        public void PlayFromStart(CutsceneAsset asset)
        {
            Director.Stop();
            IsAsking = false;
            _material.DiffuseColor = _baseColor;
            if (Entity.RootComponent != null)
            {
                Entity.RootComponent.Position = _start;
            }

            _controller.SetControlMode(CharacterControlMode.Player);
            _controller.Stop();
            Director.Play(asset, _bindings);
        }

        public void Release(World? world)
        {
            Director.EventRaised -= OnEvent;
            world?.RuntimeSystems.ReleaseCutsceneDirector(Director);
        }

        // The game decides what an event means: here "arrived" flashes the cube in the colour of its payload, "ask" waits for
        // the player, "done" puts the colour back.
        private void OnEvent(in CutsceneEventNotification notification)
        {
            Logs.WriteInfo($"[CutsceneRolesDemo] {_name}: event '{notification.Name}' payload '{notification.Payload}' at {notification.ElapsedSeconds:0.00} s");
            switch (notification.Name)
            {
                case "arrived":
                    _material.DiffuseColor = string.Equals(notification.Payload, "gold", StringComparison.Ordinal) ? FlashColor : Color.White;
                    break;
                case "ask":
                    IsAsking = true;
                    break;
                case "done":
                    _material.DiffuseColor = _baseColor;
                    break;
            }
        }
    }

    // A root with no mesh of its own: a plain SceneComponent whose only job is to hold the transform of its children.
    private sealed class LaneRootComponent : SceneComponent
    {
        public override EntityComponent Clone()
        {
            return new LaneRootComponent();
        }
    }
}
