using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A character that walks and flies in a closed room (ADR-0418). Four things to read here:
/// <list type="bullet">
///   <item>the mode: <see cref="CharacterControllerComponent.SetMovementMode"/> changes it while the game runs
///   (<see cref="ToggleMode"/>);</item>
///   <item>the orders of a flight: a move intent in three dimensions, a dash and an immediate stop
///   (<see cref="GiveOrders"/>);</item>
///   <item>a fast curve, which is only an intent that turns at each step, with a high speed and a high acceleration
///   (<see cref="CurveDirection"/>);</item>
///   <item>the fixed step: the orders are given in <c>World.CharacterMotion.BeforeStep</c>, 60 times per second, so the path does
///   not depend on the frame rate, and the drawing is interpolated between two steps (ADR-0350).</item>
/// </list>
/// The collision volume keeps its orientation; only the model, a child of the root, turns toward the movement.
/// <para/>
/// Set <c>CASAENGINE_FLYING_DEMO_AUTOPILOT=1</c> to make the character play a fixed sequence on its own; each phase writes what it
/// reached to the log.
/// </summary>
public sealed class FlyingCharacterDemo : Demo
{
    private const string ToggleModeAction = "FlyingCharacter.ToggleMode";
    private const string UpAction = "FlyingCharacter.Up";
    private const string DownAction = "FlyingCharacter.Down";
    private const string DashAction = "FlyingCharacter.Dash";
    private const string StopAction = "FlyingCharacter.Stop";
    private const string CurveAction = "FlyingCharacter.Curve";
    private const string StickXAction = "FlyingCharacter.StickX";
    private const string StickYAction = "FlyingCharacter.StickY";

    private const float StepSeconds = 1f / 60f;

    // The room, centred on the origin, its floor at height 0.
    private const float RoomWidth = 24f;
    private const float RoomDepth = 18f;
    private const float RoomHeight = 9f;
    private const float WallThickness = 0.5f;

    // The character. The curve uses the whole maximum speed, the free flight half of it: an intent shorter than 1 asks for a
    // part of the maximum speed.
    private const float MaxFlyingSpeed = 14f;
    private const float FreeFlightIntent = 0.5f;
    private const float CurveRadius = 4f;
    private const float CurveCorrection = 2f;
    private const float MaxLean = MathF.PI / 6f;
    private static readonly Vector3 BodySize = new(0.7f, 1.4f, 0.7f);
    private static readonly Vector3 StartPosition = new(-6f, 0.75f, 4f);

    private static readonly Color WalkingColor = new(90, 150, 220);
    private static readonly Color FlyingColor = new(230, 190, 70);
    private static readonly Color DashingColor = new(235, 90, 60);

    private enum AutopilotPhase
    {
        Walk,
        ClimbToCeiling,
        Descend,
        Brake,
        Curve,
        Dash,
        Stop,
        Land,
        Count,
    }

    // How long each phase of the autopilot lasts, in steps.
    private static readonly int[] AutopilotSteps = [45, 90, 40, 45, 240, 30, 30, 120];

    private readonly StringBuilder _text = new(256);
    private CasaEngineGame _game;
    private World _world;
    private RenderInterpolationClock _clock;
    private Entity _character;
    private CharacterControllerComponent _controller;
    private SceneComponent _model;
    private LitDiffuseMaterial _bodyMaterial;
    private bool _attached;
    private float _yaw;
    private string _hud = string.Empty;

    // The orders read in the frame, given to the controller at each step.
    private Vector3 _heldDirection;
    private bool _curveHeld;
    private bool _stopHeld;

    private bool _autopilot;
    private AutopilotPhase _phase;
    private int _phaseStep;

    public override string Title => "Flying character";

    public override string Description =>
        "A character controller that walks, then flies: up, down, dash in any direction, immediate stop, and a fast curve around a " +
        "pillar. Walls, pillars, floor and ceiling stop it, and it slides along them.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("walk or fly", ToggleModeAction),
        DemoControl.ForActions("move", DemoInput.MoveLeft, DemoInput.MoveRight, DemoInput.MoveUp, DemoInput.MoveDown),
        new DemoControl(string.Empty, "move", "Left stick"),
        DemoControl.ForActions("fly up (jump while walking)", UpAction),
        DemoControl.ForActions("fly down", DownAction),
        DemoControl.ForActions("dash in the direction of the movement", DashAction),
        DemoControl.ForActions("stop at once and stay still while held", StopAction),
        DemoControl.ForActions("while held, fly fast around the central pillar", CurveAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Release every key in flight: the character brakes, then hovers. The stop key stops it at once.",
        "Dash, then change direction: the dash keeps the direction it started with.",
        "The curve is not a mode of the engine: the demo turns the intent at each step. Fly up or down during the curve for a helix.",
        "Push against a wall, a pillar or the ceiling: the text gives the normal of the contact, and the character slides.",
        "The front wall and the ceiling are not drawn: the physics debug view shows their outline.",
        "Back to walking: the character falls to the floor.",
    };

    public override string DocumentationPath => "docs/engine/character-motion.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;

        CreateRoom(game.GraphicsDevice);
        CreateCharacter(game.GraphicsDevice);

        // The step of every character of this world. The orders are given before each step, not once per frame.
        _world.CharacterMotion.FixedTimeStep = StepSeconds;
        _world.CharacterMotion.BeforeStep += OnBeforeStep;
        _world.CharacterMotion.AfterStep += OnAfterStep;
        _clock = _world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds);

        _autopilot = Environment.GetEnvironmentVariable("CASAENGINE_FLYING_DEMO_AUTOPILOT") == "1";
        _phase = AutopilotPhase.Walk;
        _phaseStep = 0;
    }

    private void CreateRoom(GraphicsDevice graphicsDevice)
    {
        const float halfWidth = RoomWidth * 0.5f;
        const float halfDepth = RoomDepth * 0.5f;
        const float halfHeight = RoomHeight * 0.5f;
        const float halfWall = WallThickness * 0.5f;
        var floorColor = new Color(88, 100, 112);
        var wallColor = new Color(120, 130, 145);
        var pillarColor = new Color(150, 120, 100);

        AddSolid(graphicsDevice, "floor", new Vector3(RoomWidth, WallThickness, RoomDepth), new Vector3(0f, -halfWall, 0f), floorColor);
        AddSolid(graphicsDevice, "back wall", new Vector3(RoomWidth, RoomHeight, WallThickness), new Vector3(0f, halfHeight, -halfDepth - halfWall), wallColor);
        AddSolid(graphicsDevice, "left wall", new Vector3(WallThickness, RoomHeight, RoomDepth), new Vector3(-halfWidth - halfWall, halfHeight, 0f), wallColor);
        AddSolid(graphicsDevice, "right wall", new Vector3(WallThickness, RoomHeight, RoomDepth), new Vector3(halfWidth + halfWall, halfHeight, 0f), wallColor);

        // Between the camera and the room: they stop the character, and are not drawn.
        AddSolid(graphicsDevice, "front wall", new Vector3(RoomWidth, RoomHeight, WallThickness), new Vector3(0f, halfHeight, halfDepth + halfWall), null);
        AddSolid(graphicsDevice, "ceiling", new Vector3(RoomWidth, WallThickness, RoomDepth), new Vector3(0f, RoomHeight + halfWall, 0f), null);

        AddSolid(graphicsDevice, "central pillar", new Vector3(2f, RoomHeight, 2f), new Vector3(0f, halfHeight, 0f), pillarColor);
        AddSolid(graphicsDevice, "left pillar", new Vector3(1.5f, RoomHeight, 1.5f), new Vector3(-8f, halfHeight, -4f), pillarColor);
        AddSolid(graphicsDevice, "right pillar", new Vector3(1.5f, RoomHeight, 1.5f), new Vector3(8f, halfHeight, -4f), pillarColor);
    }

    private void AddSolid(GraphicsDevice graphicsDevice, string name, Vector3 size, Vector3 position, Color? color)
    {
        var entity = new Entity { Name = name };
        SceneComponent root = color.HasValue ? CreateBox(graphicsDevice, size, color.Value, out _) : new DemoRootComponent();
        entity.RootComponent = root;
        root.Position = position;

        var body = new CollisionComponent();
        body.PhysicsDefinition.PhysicsType = PhysicsType.Static;
        body.PhysicsDefinition.Mass = 0f;
        body.Fixtures.Add(new ColliderFixture(new Box { Size = size }));
        root.AddChildComponent(body);

        _world.AddEntity(entity);
    }

    private void CreateCharacter(GraphicsDevice graphicsDevice)
    {
        _character = new Entity { Name = "flying character" };
        var root = new DemoRootComponent { Position = StartPosition };
        _character.RootComponent = root;

        // The volume, centred on the root: the controller sweeps it from there. Its orientation never changes.
        var body = new CollisionComponent();
        body.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        body.PhysicsDefinition.ProfileName = CollisionProfileNames.Pawn;
        body.Fixtures.Add(new ColliderFixture(new Box { Size = BodySize }));
        root.AddChildComponent(body);

        // What is drawn turns with the movement; the nose, on the local +Z side, shows where it goes.
        _model = new DemoRootComponent();
        root.AddChildComponent(_model);
        _model.AddChildComponent(CreateBox(graphicsDevice, BodySize * 0.95f, WalkingColor, out _bodyMaterial));
        StaticModelComponent nose = CreateBox(graphicsDevice, new Vector3(0.25f, 0.25f, 0.5f), new Color(250, 240, 200), out _);
        nose.LocalPosition = new Vector3(0f, 0.35f, 0.5f);
        _model.AddChildComponent(nose);

        _controller = new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings
            {
                MaxHorizontalSpeed = 6f,
                JumpSpeed = 6f,
                Gravity = 15f,
                MaxFlyingSpeed = MaxFlyingSpeed,
                // A circle at speed v and radius r needs v * v / r: 49 here.
                FlyingAcceleration = 120f,
                FlyingDeceleration = 20f,
                DashSpeed = 24f,
                DashDurationSeconds = 0.25f,
                DashCooldownSeconds = 0.4f,
                FlyingDashExitSpeed = 7f,
            },
        };
        _character.AddComponent(_controller);
        _world.AddEntity(_character);
    }

    private static StaticModelComponent CreateBox(GraphicsDevice graphicsDevice, Vector3 size, Color color, out LitDiffuseMaterial material)
    {
        material = new LitDiffuseMaterial { DiffuseColor = color };
        var component = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(size.X, size.Y, size.Z)) };
        component.StaticModel.Meshes[0].Initialize(graphicsDevice);
        component.StaticModel.Meshes[0].Material = material;
        return component;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 9f, 23f), new Vector3(0f, 3.5f, 0f));
    }

    /// <summary>Reads the input once per frame. A press acts here; what is held is given to the controller at each step.</summary>
    public override void Update(GameTime gameTime)
    {
        if (_game == null || _controller == null || _clock == null)
        {
            return;
        }

        if (!_attached)
        {
            // Once in the world, at their first pose: attaching starts without interpolation.
            _attached = true;
            _character.RootComponent.AttachRenderInterpolation(_clock);
            _model.AttachRenderInterpolation(_clock);
        }

        if (_autopilot)
        {
            return;
        }

        // X is world X, "up" on the keyboard and the stick is away from the camera (-Z).
        float x = Axis(DemoInput.MoveLeft, DemoInput.MoveRight) + DemoInput.Value(_game, StickXAction);
        float z = Axis(DemoInput.MoveUp, DemoInput.MoveDown) - DemoInput.Value(_game, StickYAction);
        _heldDirection = new Vector3(x, Axis(DownAction, UpAction), z);
        if (_heldDirection.LengthSquared() > 1f)
        {
            _heldDirection.Normalize();
        }

        _curveHeld = DemoInput.IsDown(_game, CurveAction);
        _stopHeld = DemoInput.IsDown(_game, StopAction);

        if (DemoInput.WasPressed(_game, ToggleModeAction))
        {
            ToggleMode();
        }

        if (DemoInput.WasPressed(_game, UpAction))
        {
            // Ignored in flight.
            _controller.RequestJump();
        }

        if (DemoInput.WasPressed(_game, StopAction))
        {
            _controller.Stop();
        }

        if (!_stopHeld && DemoInput.WasPressed(_game, DashAction))
        {
            // Without a direction, the dash takes the one of the intent, then the one of the velocity.
            _controller.RequestDash(_heldDirection);
        }
    }

    private float Axis(string negative, string positive)
    {
        return (DemoInput.IsDown(_game, positive) ? 1f : 0f) - (DemoInput.IsDown(_game, negative) ? 1f : 0f);
    }

    private void ToggleMode()
    {
        bool flies = _controller.MovementMode == CharacterMovementMode.Flying;
        _controller.SetMovementMode(flies ? CharacterMovementMode.Walking : CharacterMovementMode.Flying);
    }

    private void OnBeforeStep(float stepSeconds)
    {
        if (_controller == null)
        {
            return;
        }

        if (_autopilot)
        {
            RunAutopilot();
        }

        GiveOrders();
    }

    /// <summary>The orders of one step.</summary>
    private void GiveOrders()
    {
        if (_stopHeld)
        {
            _controller.SetMoveIntent(Vector3.Zero);
        }
        else if (_controller.MovementMode != CharacterMovementMode.Flying)
        {
            // Walking uses the horizontal part of the direction.
            _controller.SetMoveIntent(_heldDirection);
        }
        else if (_curveHeld)
        {
            _controller.SetMoveIntent(CurveDirection(_character.RootComponent.Position, _heldDirection.Y));
        }
        else
        {
            _controller.SetMoveIntent(_heldDirection * FreeFlightIntent);
        }
    }

    /// <summary>
    /// The direction of a flight around the vertical axis of the central pillar: along the circle, corrected toward it by the
    /// distance to it, so the character joins the circle from anywhere and stays on it.
    /// </summary>
    private static Vector3 CurveDirection(Vector3 position, float vertical)
    {
        var outward = new Vector3(position.X, 0f, position.Z);
        float distance = outward.Length();
        outward = distance > 0.001f ? outward / distance : Vector3.UnitX;
        Vector3 tangent = Vector3.Cross(Vector3.Up, outward);
        float correction = MathHelper.Clamp((CurveRadius - distance) * CurveCorrection, -1f, 1f);
        return Vector3.Normalize(tangent + outward * correction + Vector3.Up * vertical);
    }

    private void OnAfterStep(float stepSeconds)
    {
        if (_controller == null || _clock == null)
        {
            return;
        }

        TurnModel();

        // Dated by the time the frame still holds after this step.
        _clock.Commit(_world.CharacterMotion.CurrentStepLateSeconds);
    }

    /// <summary>The model turns along the velocity, and leans a little with it in flight.</summary>
    private void TurnModel()
    {
        Vector3 velocity = _controller.Velocity;
        float horizontal = MathF.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z);
        bool moves = horizontal >= 0.5f;
        if (moves)
        {
            _yaw = MathF.Atan2(velocity.X, velocity.Z);
        }

        // Upright while walking, hovering, or going straight up or down.
        float pitch = moves && _controller.MovementMode == CharacterMovementMode.Flying ? MathHelper.Clamp(MathF.Atan2(-velocity.Y, horizontal), -MaxLean, MaxLean) : 0f;
        _model.LocalOrientation = Quaternion.CreateFromYawPitchRoll(_yaw, pitch, 0f);
    }

    /// <summary>The fixed sequence of <c>CASAENGINE_FLYING_DEMO_AUTOPILOT</c>, one call per step.</summary>
    private void RunAutopilot()
    {
        if (_phaseStep == AutopilotSteps[(int)_phase])
        {
            LogPhase();
            _phase = (AutopilotPhase)(((int)_phase + 1) % (int)AutopilotPhase.Count);
            _phaseStep = 0;
        }

        if (_phaseStep == 0)
        {
            if (_phase is AutopilotPhase.ClimbToCeiling or AutopilotPhase.Land)
            {
                ToggleMode();
            }
            else if (_phase == AutopilotPhase.Dash)
            {
                _controller.RequestDash(new Vector3(-1f, 0.5f, 0f));
            }
            else if (_phase == AutopilotPhase.Stop)
            {
                _controller.Stop();
            }
        }

        _curveHeld = _phase == AutopilotPhase.Curve;
        _stopHeld = _phase == AutopilotPhase.Stop;
        _heldDirection = _phase switch
        {
            AutopilotPhase.Walk => Vector3.Right,
            AutopilotPhase.ClimbToCeiling => Vector3.Up,
            AutopilotPhase.Descend => Vector3.Down,
            _ => Vector3.Zero,
        };
        _phaseStep++;
    }

    private void LogPhase()
    {
        Vector3 position = _character.RootComponent.Position;
        float fromAxis = MathF.Sqrt(position.X * position.X + position.Z * position.Z);
        Vector3 normal = _controller.LastContact.ContactNormal;
        Logs.WriteInfo(string.Create(CultureInfo.InvariantCulture,
            $"[FlyingCharacterDemo] end of {_phase}: state {_controller.MovementState}, position ({position.X:0.00}, {position.Y:0.00}, {position.Z:0.00}), " +
            $"speed {_controller.Velocity.Length():0.00}, distance to the pillar axis {fromAxis:0.00}, contact normal ({normal.X:0.00}, {normal.Y:0.00}, {normal.Z:0.00})"));
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _controller == null)
        {
            return;
        }

        _bodyMaterial.DiffuseColor = _controller.IsDashing ? DashingColor
            : _controller.MovementMode == CharacterMovementMode.Flying ? FlyingColor
            : WalkingColor;

        WriteHud();
        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hud, new Vector2(10f, 10f), Color.White);
        spriteBatch.End();
    }

    private void WriteHud()
    {
        CharacterControllerContactReport contact = _controller.LastContact;
        Vector3 velocity = _controller.Velocity;
        Vector3 normal = contact.ContactNormal;
        CultureInfo culture = CultureInfo.InvariantCulture;

        _text.Clear();
        _text.Append("Mode: ").Append(_controller.MovementMode == CharacterMovementMode.Flying ? "flying" : "walking")
            .Append(_controller.IsDashing ? ", dashing" : _controller.DashCooldownRemainingSeconds > 0f ? ", dash cooling down" : string.Empty)
            .AppendLine();
        _text.Append(culture, $"Speed: {velocity.Length():0.0}   velocity ({velocity.X:0.0}, {velocity.Y:0.0}, {velocity.Z:0.0})").AppendLine();

        // The contact normal belongs to the flight; walking reports the ground.
        if (_controller.MovementMode != CharacterMovementMode.Flying)
        {
            _text.Append(_controller.IsGrounded ? "On the ground" : "In the air");
        }
        else if (contact.SweepHit)
        {
            _text.Append(culture, $"Contact normal: ({normal.X:0.0}, {normal.Y:0.0}, {normal.Z:0.0})");
        }
        else
        {
            _text.Append("Contact: none");
        }

        _hud = _text.ToString();
    }

    public override void Clean()
    {
        if (_world != null)
        {
            _world.CharacterMotion.BeforeStep -= OnBeforeStep;
            _world.CharacterMotion.AfterStep -= OnAfterStep;

            // The world is cleared before Clean: the clock stays registered and is released here.
            if (_clock != null)
            {
                _world.RuntimeSystems.ReleaseRenderInterpolationClock(_clock);
            }
        }

        _clock = null;
        _controller = null;
        _character = null;
        _model = null;
        _bodyMaterial = null;
        _world = null;
        _game = null;
        _attached = false;
        _yaw = 0f;
        _heldDirection = Vector3.Zero;
        _curveHeld = false;
        _stopHeld = false;
        _hud = string.Empty;
    }

    private sealed class DemoRootComponent : SceneComponent
    {
        public override EntityComponent Clone() => new DemoRootComponent();
    }
}
