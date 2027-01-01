using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Shifting a group of entities (ADR-0323): <c>World.ShiftEntities(entities, offset)</c> moves the entities the game picks by a
/// vector, in one frame, as a change of origin, and nothing else moves. The scene holds a group of five entities (an orange
/// column with a yellow ball as a child component, a blue static block, a cyan vehicle that slides on the ground and a purple
/// block whose X translation is locked) and two things that are not in the group: a green block and a red column of a static
/// entity. One key shifts the group by a fixed vector, back and forth. The group jumps in one frame while the green and the red
/// entities stay where they are, and the text in the corner reads their positions before and after.
/// <para>
/// The physics bodies are part of the shift: the vehicle keeps sliding at the same velocity, the purple block stays on the X it is
/// held at (translated with the group), and the wire-frames of the physics debug view follow the bodies. This is the part of the
/// operation that moves the transforms, the spatial index and the physics bodies.
/// </para>
/// <para>
/// The sounds are part of it too: the vehicle carries the audio listener, the orange column and the green block each carry a looped
/// spatial sound with a Doppler effect (the speed of sound is lowered to 16 units per second for the demo, so that the vehicle's
/// 2 units per second is heard). A shift of the group moves the listener and the column's sound in the same frame, and the speed
/// each sound is heard with stays continuous: the jump of the origin is not a speed, so there is no Doppler spike, and the green
/// block's sound, which is not in the group, is heard from the shifted listener without one either.
/// </para>
/// <para>
/// The last two parts of the shift are in the scene as well. A fire emitter of the group simulates its particles in world space,
/// so the particles that are alive at the moment of the shift jump with the emitter instead of staying where they were born. A
/// soldier of the group walks along Z with the feet pinned to the ground by a foot lock, whose pins are world positions: they
/// travel with the soldier, so the feet stay locked across the shift (the slide distance in the corner stays small) instead of
/// being released because the pins are 18 units behind.
/// </para>
/// <para>
/// A pawn of the group is driven by a <c>MoveTo</c> request on a character controller that walks on a triangle field: two strips
/// of ground, the second a copy of the first 18 units along X (the scenery a game duplicates for a world that wraps around). The
/// pawn walks back and forth along its strip with a new request each time it arrives. The request in progress at the moment of the
/// shift has its destination translated with the pawn, which finds its ground again in the copy: it keeps walking on the strip,
/// does not fall and arrives at the translated destination (the corner reads the ground state and the destination).
/// </para>
/// <para>
/// Harness variables (optional): <c>CASAENGINE_ENTITY_SHIFT_DEMO_SHIFTED=1</c> starts the demo with the group already shifted once;
/// <c>CASAENGINE_ENTITY_SHIFT_DEMO_SHIFT_AT_MS=&lt;milliseconds&gt;</c> shifts the group once after that time, which is how a request
/// in progress is caught by the shift.
/// </para>
/// </summary>
public sealed class EntityShiftDemo : Demo
{
    private const string ShiftedVariable = "CASAENGINE_ENTITY_SHIFT_DEMO_SHIFTED";
    private const string ShiftAtVariable = "CASAENGINE_ENTITY_SHIFT_DEMO_SHIFT_AT_MS";
    private const string ShiftAction = "EntityShift.Shift";

    // A looped, spatial sound with a Doppler effect (content of the demos).
    private static readonly Guid SpeakerSoundAssetId = new("dba0b624-4ac3-4fb6-90a2-5c29b2ee69e5");
    private const float DemoSpeedOfSound = 16.0f;

    // Id of the soft round sprite in the demo's asset catalogue (Textures\soft_particle.texture in AssetInfos.json).
    private static readonly Guid SoftParticleTextureAssetId = new("2af8c1e7-8d4e-4a87-b146-8b84d888fff2");

    private const float VehicleSpeed = 2.0f;
    private const float VehicleLimit = 11.0f;

    // The soldier walks along Z at a constant speed, back to the start when it reaches the end of the ground.
    private const float SoldierSpeed = 1.2f;
    private const float SoldierStartZ = -12.0f;
    private const float SoldierEndZ = 12.0f;

    // The ankle of this model is about 0.15 above the ground while the foot is planted (measured on the walk clip), so a foot is
    // planted below 0.2. A pin further than FootLockMaxDistance from the animated ankle is released.
    private const float FootContactHeightThreshold = 0.2f;
    private const float FootLockMaxDistance = 2.0f;

    // The pawn walks along Z on a strip of the walk mesh; the copy of the strip is ShiftVector further along X.
    private const float PawnSpeed = 1.5f;
    private const float PawnStripMinX = -7.0f;
    private const float PawnStripMaxX = -3.0f;
    private const float PawnStripHalfLength = 12.0f;
    private const float PawnLane = -5.0f;
    private const float PawnTurnZ = 9.0f;
    private const float PawnStoppingDistance = 0.2f;

    private static readonly Vector3 ShiftVector = new(18.0f, 0.0f, 0.0f);

    private static readonly Vector3 CameraPosition = new(0.0f, 18.0f, 26.0f);
    private static readonly Vector3 CameraTarget = new(0.0f, 0.0f, 0.0f);

    private CasaEngineGame? _game;
    private readonly List<Entity> _group = new();
    private Entity? _leader;
    private Entity? _bystander;
    private Entity? _staticMarker;
    private Entity? _vehicle;
    private CollisionComponent? _vehicleBody;
    private Entity? _lockedBlock;
    private CollisionComponent? _lockedBody;
    private StaticModelComponent? _ball;
    private AudioListenerComponent? _listener;
    private SoundEmitterComponent? _leaderSound;
    private SoundEmitterComponent? _bystanderSound;
    private ParticleSystemComponent? _fire;
    private SkinnedMeshComponent? _soldier;
    private FootLockController? _footLock;
    private Entity? _pawn;
    private CharacterControllerComponent? _pawnController;
    private ICharacterMotionHandle? _pawnMove;
    private Vector3 _pawnDestination;
    private int _pawnArrivals;
    private AudioService? _audioService;
    private float _savedSpeedOfSound;
    private int _shiftCount;
    private bool _shifted;
    private bool _startShifted;
    private float _shiftAtSeconds = -1.0f;
    private float _elapsedSeconds;
    private string _shiftKey = string.Empty;
    private readonly StringBuilder _hudBuilder = new();

    public override string Title => "Entity shift";

    public override string Description =>
        "Moves a group of entities by a vector in one frame, as a change of origin. The entities of the group jump together, " +
        "children, spatial index, physics bodies, a character walking to a destination, audio, live particles and locked feet included; the others do not move.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("shift the group by 18 units along X, then back", ShiftAction),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The column, its ball and the blue block jump by the same vector in one frame; the ball, a child component, follows its column.",
        "The cyan vehicle keeps its velocity across the shift, and the purple block, locked on X, stays on its shifted X.",
        "The pink pawn walks back and forth on a strip of the walk mesh with a MoveTo request: the request in progress jumps with it, the pawn finds its ground again on the copy of the strip, does not fall, and arrives at the translated destination.",
        "The audio listener (on the cyan vehicle) and the column's sound jump with the group without a Doppler spike; the green block's sound, outside the group, is heard from the shifted listener the same way.",
        "The fire emitter's live particles jump with the emitter: the flame is not cut in two, and the mean X of the live particles follows the emitter.",
        "The walking soldier's feet stay locked across the shift: the slide distance of the foot lock stays small instead of growing by the shifted distance.",
        "The green block and the red static column are not in the group and do not move.",
        "The positions in the corner of the screen are the ones the world reports after the shift.",
    };

    public override string DocumentationPath => "docs/engine/entity-shift.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _shiftKey = DemoBindingText.KeyLabel(DemoInput.Describe(game, ShiftAction).Key);

        var world = game.GameManager.CurrentWorld;
        GraphicsDevice graphicsDevice = game.GraphicsDevice;

        AddPrimitive(
            world,
            graphicsDevice,
            "Entity shift ground",
            new BoxPrimitive(1.0f, 1.0f, 1.0f),
            new Vector3(0.0f, -0.2f, 0.0f),
            new Vector3(70.0f, 0.4f, 30.0f),
            new LitPbrMaterial { Name = "EntityShiftGround", BaseColor = new Color(120, 130, 120), Metallic = 0.0f, Roughness = 0.9f });

        // What the bodies slide on: a static collider the size of the ground, in no group. It is not shifted.
        var groundCollider = new Entity { Name = "Entity shift ground collider", RootComponent = new TransformComponent { LocalPosition = new Vector3(0.0f, -0.2f, 0.0f) } };
        groundCollider.RootComponent.AddChildComponent(CreateCollider(PhysicsType.Static, new Vector3(70.0f, 0.4f, 30.0f), friction: 0.0f));
        world.AddEntity(groundCollider);

        var orange = new LitPbrMaterial { Name = "EntityShiftOrange", BaseColor = new Color(235, 130, 40), Metallic = 0.0f, Roughness = 0.5f };
        var yellow = new LitPbrMaterial { Name = "EntityShiftYellow", BaseColor = new Color(240, 215, 70), Metallic = 0.0f, Roughness = 0.4f };
        var blue = new LitPbrMaterial { Name = "EntityShiftBlue", BaseColor = new Color(60, 110, 220), Metallic = 0.0f, Roughness = 0.5f };
        var green = new LitPbrMaterial { Name = "EntityShiftGreen", BaseColor = new Color(70, 190, 90), Metallic = 0.0f, Roughness = 0.5f };
        var cyan = new LitPbrMaterial { Name = "EntityShiftCyan", BaseColor = new Color(50, 200, 210), Metallic = 0.0f, Roughness = 0.4f };
        var purple = new LitPbrMaterial { Name = "EntityShiftPurple", BaseColor = new Color(150, 80, 200), Metallic = 0.0f, Roughness = 0.5f };
        var red = new LitPbrMaterial { Name = "EntityShiftRed", BaseColor = new Color(210, 60, 60), Metallic = 0.0f, Roughness = 0.5f };

        // The group: a column with a ball as a child component, and a block. Only the column and the block are listed.
        _leader = CreatePrimitiveEntity(graphicsDevice, "Entity shift leader", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(-9.0f, 1.5f, 0.0f), new Vector3(2.0f, 3.0f, 2.0f), orange);

        // A child component follows the root of its entity and takes its scale: the local values undo the (2, 3, 2) of the column,
        // so that the ball is a round 1.6 units wide, 2.5 above the column's centre.
        _ball = CreateMesh(graphicsDevice, new SpherePrimitive(1.0f, 16), new Vector3(0.0f, 2.5f / 3.0f, 0.0f), new Vector3(0.8f, 1.6f / 3.0f, 0.8f), yellow);
        _leader.RootComponent.AddChildComponent(_ball);
        world.AddEntity(_leader);
        _group.Add(_leader);

        // The blue block is a static body: the shift moves its pose and its broad phase bounds.
        _group.Add(AddBodyBox(world, graphicsDevice, "Entity shift follower", new Vector3(1.5f), new Vector3(-6.0f, 0.75f, 4.0f), blue, PhysicsType.Static));

        // The vehicle: a dynamic box that slides on the ground at a constant velocity (no friction). The shift moves it and keeps its
        // velocity, so it carries on in the same direction at the same speed. The demo turns it round at the ends of the ground.
        _vehicle = AddBodyBox(world, graphicsDevice, "Entity shift vehicle", new Vector3(2.0f, 1.0f, 3.0f), new Vector3(-15.0f, 0.55f, -8.0f), cyan, PhysicsType.Dynamic, out _vehicleBody);
        _vehicleBody!.Velocity = new Vector3(0.0f, 0.0f, VehicleSpeed);
        _group.Add(_vehicle);

        // The audio listener rides on the vehicle, so that it moves at the vehicle's speed and jumps with the group.
        _listener = new AudioListenerComponent();
        _vehicle.RootComponent.AddChildComponent(_listener);

        // A dynamic block whose translation is locked on X: the solver holds it at the X it was given. A shift moves that X with the
        // group, so the block stays at its shifted X instead of being brought back to the old one after the next step.
        _lockedBlock = AddBodyBox(world, graphicsDevice, "Entity shift locked block", new Vector3(1.5f), new Vector3(-12.0f, 3.0f, -4.0f), purple, PhysicsType.Dynamic, out _lockedBody);
        _lockedBody!.PhysicsDefinition.LinearFactor = new Vector3(0.0f, 1.0f, 1.0f);
        _group.Add(_lockedBlock);

        // Not in the group: a movable block and a static column.
        _bystander = AddPrimitive(world, graphicsDevice, "Entity shift bystander", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(0.0f, 1.0f, -6.0f), new Vector3(2.0f), green);
        _staticMarker = AddPrimitive(world, graphicsDevice, "Entity shift static marker", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(0.0f, 2.0f, 10.0f), new Vector3(1.5f, 4.0f, 1.5f), red);
        _staticMarker.Policies.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);

        // One looped spatial sound in the group (on the column) and one outside it (on the green block).
        _leaderSound = new SoundEmitterComponent { SoundAssetId = SpeakerSoundAssetId, PlayOnStart = true };
        _leader.RootComponent.AddChildComponent(_leaderSound);
        _bystanderSound = new SoundEmitterComponent { SoundAssetId = SpeakerSoundAssetId, PlayOnStart = true };
        _bystander.RootComponent.AddChildComponent(_bystanderSound);

        // A fire emitter in the group: its particles live in world space, so a shift has to move the ones that are alive.
        _fire = AddFire(world, "Entity shift fire", new Vector3(-9.0f, 0.2f, 6.0f));
        _group.Add(_fire.Owner!);

        // A soldier of the group, walking along Z with its feet pinned by a foot lock.
        _soldier = AddSoldier(world, game);

        // A pawn of the group, walking on a triangle field under a MoveTo request.
        _pawn = AddPawn(world, graphicsDevice);

        // The vehicle moves at 2 units per second: the speed of sound is lowered so that its Doppler shift is heard.
        _audioService = game.AudioSystemComponent?.Service;
        if (_audioService != null)
        {
            _savedSpeedOfSound = _audioService.SpeedOfSound;
            _audioService.SpeedOfSound = DemoSpeedOfSound;
        }

        // The entities enter the world at its next update: the group is shifted from the first update of the demo that sees it.
        _startShifted = Environment.GetEnvironmentVariable(ShiftedVariable) == "1";
        _elapsedSeconds = 0.0f;
        _shiftAtSeconds = float.TryParse(Environment.GetEnvironmentVariable(ShiftAtVariable), NumberStyles.Float, CultureInfo.InvariantCulture, out float shiftAtMs) && shiftAtMs >= 0.0f
            ? shiftAtMs / 1000.0f
            : -1.0f;
    }

    public override void ConfigureSceneLighting(World world)
    {
        var settings = world.EnvironmentSettings;
        settings.Type = EnvironmentType.None;
        settings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        settings.BackgroundColor = new Color(150, 185, 225);
        settings.AmbientColor = new Vector3(0.45f);
        settings.MarkDirty();

        DemoSceneLightRig.AddDirectionalLight(
            world,
            "EntityShiftSun",
            Vector3.Normalize(new Vector3(0.4f, -0.8f, -0.45f)),
            Color.White,
            Color.White,
            1.2f,
            castShadows: false);
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, CameraPosition, CameraTarget);
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null)
        {
            return;
        }

        if (_startShifted && _leader?.World != null)
        {
            _startShifted = false;
            Shift();
        }

        _elapsedSeconds += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_shiftAtSeconds >= 0.0f && _elapsedSeconds >= _shiftAtSeconds && _leader?.World != null)
        {
            _shiftAtSeconds = -1.0f;
            Shift();
        }

        if (DemoInput.WasPressed(_game, ShiftAction))
        {
            Shift();
        }

        TurnVehicleRound();
        DrivePawn();
        WalkSoldier((float)gameTime.ElapsedGameTime.TotalSeconds);
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _leader?.RootComponent == null || _ball == null || _bystander?.RootComponent == null || _staticMarker?.RootComponent == null)
        {
            return;
        }

        _hudBuilder.Clear();
        _hudBuilder.AppendLine("=== Entity shift ===");
        _hudBuilder.AppendLine($"[{_shiftKey}] Shift the group by {Format(ShiftVector)} (then back)   shifts: {_shiftCount}");
        _hudBuilder.AppendLine($"Group leader (orange):  {Format(_leader.RootComponent.Position)}");
        _hudBuilder.AppendLine($"Group ball, a child component (yellow):  {Format(_ball.Position)}");
        if (_vehicle?.RootComponent != null && _vehicleBody != null && _lockedBlock?.RootComponent != null)
        {
            _hudBuilder.AppendLine($"Vehicle (cyan, dynamic):  {Format(_vehicle.RootComponent.Position)}   velocity {Format(_vehicleBody.Velocity)}");
            _hudBuilder.AppendLine($"Locked block (purple, X locked):  {Format(_lockedBlock.RootComponent.Position)}");
        }

        if (_listener != null && _leaderSound != null && _bystanderSound != null)
        {
            _hudBuilder.AppendLine($"Audio: listener on the vehicle {(_listener.IsRegistered ? "registered" : "not registered")}, column sound {(_leaderSound.IsPlaying ? "playing" : "silent")}, green block sound {(_bystanderSound.IsPlaying ? "playing" : "silent")}");
        }

        if (_fire?.RuntimeInstance != null && _fire.Owner?.RootComponent != null)
        {
            _hudBuilder.AppendLine($"Fire (group): emitter X {_fire.Owner.RootComponent.Position.X.ToString("F1", CultureInfo.InvariantCulture)}, {_fire.RuntimeInstance.AliveCount} live particles, mean X {MeanParticleX(_fire.RuntimeInstance).ToString("F1", CultureInfo.InvariantCulture)}");
        }

        if (_soldier != null && _footLock != null)
        {
            _hudBuilder.AppendLine($"Soldier (group): {Format(_soldier.Position)}   left foot {FormatFoot(_footLock.GetFootState(0))}, right foot {FormatFoot(_footLock.GetFootState(1))}");
        }

        if (_pawn?.RootComponent != null && _pawnController != null && _pawnMove != null)
        {
            _hudBuilder.AppendLine($"Pawn (pink, MoveTo):  {Format(_pawn.RootComponent.Position)}   destination asked {Format(_pawnDestination)}   {(_pawnController.IsGrounded ? "grounded" : "AIRBORNE")} on triangle {_pawnController.CurrentTriangleId}, {_pawnArrivals} arrivals");
        }

        _hudBuilder.AppendLine($"Bystander (green, not in the group):  {Format(_bystander.RootComponent.Position)}");
        _hudBuilder.AppendLine($"Static marker (red, not in the group):  {Format(_staticMarker.RootComponent.Position)}");

        var font = game.FontSystem.GetFont(14);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _hudBuilder.ToString(), new Vector2(10f, 10f), Color.Black);
        spriteBatch.End();
    }

    public override void Clean()
    {
        if (_audioService != null)
        {
            _audioService.SpeedOfSound = _savedSpeedOfSound;
            _audioService = null;
        }

        _group.Clear();
        _leader = null;
        _ball = null;
        _listener = null;
        _leaderSound = null;
        _bystanderSound = null;
        _fire = null;
        _soldier = null;
        _footLock = null;
        _pawn = null;
        _pawnController = null;
        _pawnMove = null;
        _pawnArrivals = 0;
        _bystander = null;
        _staticMarker = null;
        _vehicle = null;
        _vehicleBody = null;
        _lockedBlock = null;
        _lockedBody = null;
        _shiftCount = 0;
        _shifted = false;
        _startShifted = false;
        _shiftAtSeconds = -1.0f;
        _elapsedSeconds = 0.0f;
        _game = null;
    }

    private static string Format(Vector3 value)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        return $"({value.X.ToString("F1", culture)}, {value.Y.ToString("F1", culture)}, {value.Z.ToString("F1", culture)})";
    }

    private static string FormatFoot(FootLockFootState state)
    {
        return state.IsLocked
            ? $"locked (slide {state.SlideDistance.ToString("F2", CultureInfo.InvariantCulture)})"
            : "free";
    }

    private static float MeanParticleX(ParticleRuntimeInstance instance)
    {
        float sum = 0.0f;
        int count = 0;
        for (int emitterIndex = 0; emitterIndex < instance.Emitters.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = instance.Emitters[emitterIndex];
            for (int aliveIndex = 0; aliveIndex < emitter.AliveCount; aliveIndex++)
            {
                sum += emitter.Particles[emitter.AliveParticleIndices[aliveIndex]].Position.X;
                count++;
            }
        }

        return count == 0 ? 0.0f : sum / count;
    }

    private void TurnVehicleRound()
    {
        if (_vehicle?.RootComponent == null || _vehicleBody == null)
        {
            return;
        }

        float z = _vehicle.RootComponent.Position.Z;
        float velocityZ = _vehicleBody.Velocity.Z;
        if (z > VehicleLimit && velocityZ > 0.0f)
        {
            _vehicleBody.Velocity = new Vector3(0.0f, 0.0f, -VehicleSpeed);
        }
        else if (z < -VehicleLimit && velocityZ < 0.0f)
        {
            _vehicleBody.Velocity = new Vector3(0.0f, 0.0f, VehicleSpeed);
        }
    }

    /// <summary>
    /// Moves the soldier along Z. The position is read back each frame, so the shift of the group is kept. At the end of the
    /// ground the soldier goes back to the start, which is a teleport: the pins of the foot lock are moved by the same vector.
    /// </summary>
    private void WalkSoldier(float elapsedSeconds)
    {
        if (_soldier == null)
        {
            return;
        }

        Vector3 position = _soldier.LocalPosition + new Vector3(0.0f, 0.0f, SoldierSpeed * elapsedSeconds);
        if (position.Z > SoldierEndZ)
        {
            var wrap = new Vector3(0.0f, 0.0f, SoldierStartZ - SoldierEndZ);
            position += wrap;
            _footLock?.TranslateLockedPositions(wrap);
        }

        _soldier.LocalPosition = position;
    }

    /// <summary>
    /// Keeps the pawn walking: when a request is over, a new one sends it to the other end of its strip, on the lane it is on, so
    /// that it goes on in the copy of the strip after a shift. A request that is in progress at the moment of the shift is not
    /// touched by the demo: its destination is translated by the engine.
    /// </summary>
    private void DrivePawn()
    {
        if (_game == null || _pawn?.RootComponent == null || _pawnController == null || _pawn.World == null)
        {
            return;
        }

        if (_pawnMove != null && _pawnMove.IsActive)
        {
            return;
        }

        if (_pawnMove != null && _pawnMove.HasReachedDestination)
        {
            _pawnArrivals++;
        }

        Vector3 position = _pawn.RootComponent.Position;
        float targetZ = position.Z > 0.0f ? -PawnTurnZ : PawnTurnZ;
        _pawnDestination = new Vector3(position.X, 0.0f, targetZ);
        _pawnMove = _game.GameManager.CurrentWorld.CharacterMotion.MoveTo(
            _pawn,
            _pawnDestination,
            new CharacterMoveToOptions { StoppingDistance = PawnStoppingDistance, ControlMode = CharacterControlMode.Cutscene });
    }

    /// <summary>
    /// The walk mesh is two flat strips of ground (a strip and its copy, ShiftVector further along X), and the pawn a controller on
    /// the first one in the heading mode. The ground of the demo is a physics collider and a mesh, the walk mesh is what the
    /// controller walks on; two dark pads show the strips.
    /// </summary>
    private Entity AddPawn(World world, GraphicsDevice graphicsDevice)
    {
        float copyOffset = ShiftVector.X;
        var vertices = new List<Vector3>
        {
            new(PawnStripMinX, 0.0f, -PawnStripHalfLength), new(PawnStripMaxX, 0.0f, -PawnStripHalfLength),
            new(PawnStripMaxX, 0.0f, PawnStripHalfLength), new(PawnStripMinX, 0.0f, PawnStripHalfLength),
            new(PawnStripMinX + copyOffset, 0.0f, -PawnStripHalfLength), new(PawnStripMaxX + copyOffset, 0.0f, -PawnStripHalfLength),
            new(PawnStripMaxX + copyOffset, 0.0f, PawnStripHalfLength), new(PawnStripMinX + copyOffset, 0.0f, PawnStripHalfLength),
        };

        var triangles = new List<CollisionMeshTriangle>
        {
            new(0, 1, 2),
            new(0, 2, 3),
            new(4, 5, 6),
            new(4, 6, 7),
        };

        var up = Vector3.Up;
        world.CollisionField = new TriangleMeshCollisionField(
            new CollisionTriangleMesh(vertices, CollisionTriangleMeshNeighbours.Compute(vertices, triangles, up), up));

        var padMaterial = new LitPbrMaterial { Name = "EntityShiftPad", BaseColor = new Color(70, 80, 90), Metallic = 0.0f, Roughness = 0.9f };
        float padWidth = PawnStripMaxX - PawnStripMinX;
        float padCentreX = (PawnStripMinX + PawnStripMaxX) * 0.5f;
        var padSize = new Vector3(padWidth, 0.04f, PawnStripHalfLength * 2.0f);
        AddPrimitive(world, graphicsDevice, "Entity shift strip", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(padCentreX, 0.02f, 0.0f), padSize, padMaterial);
        AddPrimitive(world, graphicsDevice, "Entity shift strip copy", new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(padCentreX + copyOffset, 0.02f, 0.0f), padSize, padMaterial);

        var pink = new LitPbrMaterial { Name = "EntityShiftPink", BaseColor = new Color(235, 90, 160), Metallic = 0.0f, Roughness = 0.4f };
        var root = new DemoRootComponent { Position = new Vector3(PawnLane, 0.0f, -PawnTurnZ) };
        root.AddChildComponent(CreateMesh(graphicsDevice, new BoxPrimitive(1.0f, 1.0f, 1.0f), new Vector3(0.0f, 0.8f, 0.0f), new Vector3(0.9f, 1.6f, 0.9f), pink));

        var entity = new Entity { Name = "Entity shift pawn", RootComponent = root };
        _pawnController = new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings
            {
                MaxHorizontalSpeed = PawnSpeed,
                Acceleration = 30.0f,
                Deceleration = 30.0f,
                Radius = 0.45f,
                Height = 1.6f,
                FieldMoveMode = CharacterFieldMoveMode.HeadingDeflect,
            },
        };
        entity.AddComponent(_pawnController);
        world.AddEntity(entity);
        _group.Add(entity);
        return entity;
    }

    private SkinnedMeshComponent AddSoldier(World world, CasaEngineGame game)
    {
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(SoldierLocomotionModelFactory.Create(game));

        // The model faces -Z: turned 180 degrees round Y it walks towards +Z. Its feet are at the origin of the model, and the
        // ground's top surface is at Y = 0.
        var soldier = new SkinnedMeshComponent
        {
            SkinnedMesh = skinnedMesh,
            CastShadows = false,
            ReceiveShadows = false,
            LocalPosition = new Vector3(-2.0f, 0.02f, SoldierStartZ),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.Pi),
        };
        soldier.PlayAnimation(SoldierLocomotionModelFactory.WalkClipName);

        var skeleton = soldier.SkeletonDefinition;
        if (skeleton != null
            && skeleton.TryGetJointIndex("mixamorig:LeftFoot", out _)
            && skeleton.TryGetJointIndex("mixamorig:RightFoot", out _))
        {
            _footLock = new FootLockController(
                skeleton,
                new FootLockSettings { MaxLockDistance = FootLockMaxDistance },
                FootLockFoot.FromAnkleName(skeleton, "mixamorig:LeftFoot"),
                FootLockFoot.FromAnkleName(skeleton, "mixamorig:RightFoot"));
            soldier.AttachFootLock(_footLock, FillFootContacts);
        }

        var entity = new Entity { Name = "Entity shift soldier", RootComponent = soldier };
        world.AddEntity(entity);
        _group.Add(entity);
        return soldier;
    }

    /// <summary>A foot is planted while its animated ankle is close to the ground.</summary>
    private void FillFootContacts(Span<bool> contacts)
    {
        var pose = _soldier?.CurrentModelPose;
        if (pose == null || _footLock == null || _soldier == null)
        {
            return;
        }

        Matrix entityWorld = _soldier.WorldMatrixWithScale;
        for (int footIndex = 0; footIndex < _footLock.FeetCount; footIndex++)
        {
            float ankleWorldY = Vector3.Transform(pose.GetTransform(_footLock.Feet[footIndex].EndJointIndex).Translation, entityWorld).Y;
            contacts[footIndex] = ankleWorldY <= FootContactHeightThreshold;
        }
    }

    /// <summary>A looping fire whose particles are simulated in world space, on an entity of its own.</summary>
    private static ParticleSystemComponent AddFire(World world, string name, Vector3 position)
    {
        var asset = new ParticleEffectAsset { Name = "EntityShiftFire" };
        var emitter = new ParticleEmitterDefinition
        {
            Modules = { new RateModule() },
            Name = "Fire",
            Duration = 1.0f,
            Looping = true,
            MaxParticles = 160,
        };

        emitter.GetOrAddModule<RateModule>().Rate = 40.0f;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Point;
        emitter.GetOrAddModule<ShapeModule>().Radius = 0.3f;
        emitter.GetOrAddModule<ShapeModule>().AngleDegrees = 12.0f;
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(1.4f, 2.0f);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(1.5f, 2.5f);
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(new Vector2(0.5f, 0.5f), new Vector2(0.9f, 0.9f));
        var startColor = new ColorGradient();
        startColor.AddColorKey(0.0f, new Color(255, 190, 60));
        startColor.AddAlphaKey(0.0f, 0.9f);
        startColor.AddAlphaKey(1.0f, 0.0f);
        emitter.FindModule<ParticleModule>().StartColor = startColor;

        // World space: a particle keeps its absolute position once it is born, so it does not follow the entity. A shift of the
        // entity has to move the live particles by hand, which is what the shift does.
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.GetOrAddModule<GravityModule>().Acceleration = new Vector3(0.0f, 1.2f, 0.0f) * 0.5f;
        emitter.GetOrAddModule<DragModule>().Drag = 0.1f;
        emitter.GetOrAddModule<SizeOverLifeModule>().Curve = FloatCurve.FadeOut();
        emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = FloatCurve.FadeOut();
        emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = FloatCurve.Constant(0.8f);
        emitter.FindModule<DrawModule>().TextureAssetId = SoftParticleTextureAssetId;
        emitter.FindModule<DrawModule>().BlendMode = ParticleBlendMode.Additive;
        emitter.FindModule<DrawModule>().SortMode = ParticleSortMode.Distance;
        asset.Emitters.Add(emitter);

        var entity = new Entity { Name = name };
        var component = new ParticleSystemComponent
        {
            PlayOnStart = true,
            SimulateInEditor = true,
        };
        entity.RootComponent = component;
        component.LocalPosition = position;
        component.SetParticleEffectAsset(asset);
        world.AddEntity(entity);
        return component;
    }

    private void Shift()
    {
        if (_game == null)
        {
            return;
        }

        // The group goes forth, then back: the second press undoes the first.
        _shifted = !_shifted;
        _game.GameManager.CurrentWorld.ShiftEntities(_group, _shifted ? ShiftVector : -ShiftVector);
        _shiftCount++;
    }

    private static CollisionComponent CreateCollider(PhysicsType physicsType, Vector3 size, float friction)
    {
        var body = new CollisionComponent();
        body.Fixtures.Add(new ColliderFixture(new Box { Size = size }));
        body.PhysicsDefinition.PhysicsType = physicsType;
        body.PhysicsDefinition.Mass = physicsType == PhysicsType.Dynamic ? 1.0f : 0.0f;
        body.PhysicsDefinition.Friction = friction;
        body.PhysicsDefinition.AngularFactor = Vector3.Zero;
        return body;
    }

    private static Entity AddBodyBox(World world, GraphicsDevice graphicsDevice, string name, Vector3 size, Vector3 position, MaterialBase material, PhysicsType physicsType)
    {
        return AddBodyBox(world, graphicsDevice, name, size, position, material, physicsType, out _);
    }

    /// <summary>A box mesh of the given size, with a collision body of the same size as a child component (a dynamic body writes the pose of its parent).</summary>
    private static Entity AddBodyBox(
        World world,
        GraphicsDevice graphicsDevice,
        string name,
        Vector3 size,
        Vector3 position,
        MaterialBase material,
        PhysicsType physicsType,
        out CollisionComponent body)
    {
        Entity entity = CreatePrimitiveEntity(graphicsDevice, name, new BoxPrimitive(size.X, size.Y, size.Z), position, Vector3.One, material);
        body = CreateCollider(physicsType, size, friction: 0.0f);
        entity.RootComponent.AddChildComponent(body);
        world.AddEntity(entity);
        return entity;
    }

    private static Entity CreatePrimitiveEntity(
        GraphicsDevice graphicsDevice,
        string name,
        GeometricPrimitive primitive,
        Vector3 position,
        Vector3 scale,
        MaterialBase material)
    {
        var entity = new Entity { Name = name };
        entity.RootComponent = CreateMesh(graphicsDevice, primitive, position, scale, material);
        return entity;
    }

    private static StaticModelComponent CreateMesh(
        GraphicsDevice graphicsDevice,
        GeometricPrimitive primitive,
        Vector3 position,
        Vector3 scale,
        MaterialBase material)
    {
        var mesh = new StaticModelComponent { CastShadows = false };
        mesh.StaticModel = StaticModel.CreateFromPrimitive(primitive);
        mesh.StaticModel.Meshes[0].Initialize(graphicsDevice);
        mesh.StaticModel.Meshes[0].Material = material;
        mesh.LocalPosition = position;
        mesh.LocalScale = scale;
        return mesh;
    }

    private static Entity AddPrimitive(
        World world,
        GraphicsDevice graphicsDevice,
        string name,
        GeometricPrimitive primitive,
        Vector3 position,
        Vector3 scale,
        MaterialBase material)
    {
        Entity entity = CreatePrimitiveEntity(graphicsDevice, name, primitive, position, scale, material);
        world.AddEntity(entity);
        return entity;
    }

    private sealed class DemoRootComponent : SceneComponent
    {
        public override EntityComponent Clone() => new DemoRootComponent();
    }
}
