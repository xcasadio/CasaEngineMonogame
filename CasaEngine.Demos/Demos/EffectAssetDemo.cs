using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TextureAsset = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Visual effect assets (<c>.vfx</c>, ADR-0351) played by a director on a game-driven clock of 15 steps per second. Three effects
/// are built in code, written to <c>Effects/</c> in the project folder as <c>.vfx</c> files, read back from those files and played:
/// <list type="number">
/// <item>a skinned child takes a red tint and fades while a marker follows it; its parent stays opaque (<c>child_path</c>);</item>
/// <item>an additive mesh with vertex colours grows from 0 to 3 times its size in 14 steps while its opacity falls to 0 (<c>mesh</c>);</item>
/// <item>a textured mesh grows and fades, an impact flipbook plays 5 images of 2 steps each, and one spark is born at every step from
/// step 2 to step 15, lives 8 steps and is flipped at random (<c>mesh</c> and two <c>particles</c> elements).</item>
/// </list>
/// The effects are started by <see cref="CutsceneDirector.PlayEffect(VisualEffectAsset, EffectAnchorData, IReadOnlyDictionary{string, Entity}, IReadOnlyDictionary{string, float})"/>
/// and advance only when the demo calls <see cref="CutsceneDirector.Step"/>; the world never advances them. The log and the screen
/// give the values of each step. The sparks are drawn from a fixed seed: every play gives the same sparks, and the demo compares each
/// play with the first one.
/// <para/>
/// The models, the textures and the two particle systems the effects refer to are made by the demo and held in the asset manager
/// under fixed ids, so the <c>.vfx</c> files name them but the editor cannot resolve them: the files are for reading and for the
/// format, not for an editor preview. The optional catalogued ParticleContacts case shows mesh particles, contact
/// bursts and projected dust from a walking soldier; use CASAENGINE_PARTICLE_EVENTS_SAMPLE to select its project folder.
/// Use CASAENGINE_PARTICLE_SPAWN_FRAME_SAMPLE for independent follow settings and a separate aim entity.
/// <para/>
/// Use CASAENGINE_VFX_RENDER_CLOCK_SAMPLE for a body the demo attaches to a render interpolation clock of 15 steps per second
/// (ADR-0350), with a director that has no clock (ADR-0378): at step 5 the body jumps from its idle pose to the first key of a run,
/// and an impact fixed at its hand, a tint flash on the body and dust puffs under its feet start. The demo advances the clock
/// itself (<see cref="RenderInterpolationClock.AdvancesWithWorld"/> is false) and commits after the steps and the effect launches
/// of the frame. Paused, the drawing is held at <see cref="RenderInterpolationClock.Alpha"/> 0.5, or at
/// CASAENGINE_EFFECT_DEMO_FREEZE_ALPHA, so that the drawn state between two steps can be captured.
/// <para/>
/// Use CASAENGINE_VFX_TRAIL_SAMPLE for two trails on the hands of a running body (ADR-0380): an additive ribbon with a gradient
/// texture stretched along it, and an alpha ribbon whose colour fades with the age of its samples. The clock runs at 15 steps per
/// second, or at CASAENGINE_VFX_TRAIL_STEPS_PER_SECOND (15 or 30), for the effect and for the clip director that drives the run.
/// CASAENGINE_VFX_SAMPLE_EFFECT names another catalogued effect of the same project to play in its place on the same running
/// body (its <c>$actor</c>); the log then gives the position and the scale of each element at each step. AnchorPath (ADR-0411) also
/// gets three posts in front of the body, its <c>$first</c>, <c>$second</c> and <c>$third</c>.
/// <para/>
/// For any sample, CASAENGINE_EFFECT_DEMO_CAMERA (six numbers, invariant culture, separated by commas or spaces: eye x, y, z,
/// then target x, y, z) places the camera instead of the framing of the sample. CASAENGINE_EFFECT_DEMO_SPLIT=1 adds a second view
/// beside the first, whose camera is turned by 110 degrees around the same target: an element turned to the camera, or placed in
/// its frame, is then drawn for each of the two (ADR-0412).
/// <para/>
/// Use CASAENGINE_VFX_DISSOLVE_SAMPLE for three soldiers that dissolve with an orange edge (ADR-0386): opaque, alpha at an opacity
/// of 0.6, and additive on its nearest layer, the amount going from 0 to 1 in 14 steps. CASAENGINE_VFX_DISSOLVE_AMOUNT (0 to 1)
/// holds the three at that amount instead of playing the effect, with the edge, the noise size and the seed the effect gives, so
/// that an amount between two steps can be captured.
/// <para/>
/// Use CASAENGINE_VFX_CAPTURE_SAMPLE for effects that show an image of the scene (ADR-0413): the same effect raises two tiles of the
/// ground, a soldier is cut in two, and two animated soldiers are shown on a waving surface. A cutscene plays each effect and hides
/// what it shows at the same step.
/// <para/>
/// Types to look at: <see cref="VisualEffectAsset"/>, <see cref="VisualEffectMeshElement"/>, <see cref="VisualEffectParticlesElement"/>,
/// <see cref="VisualEffectBoundMeshesElement"/>, <see cref="VisualEffectTrailElement"/>, <see cref="EffectTrack"/>, <see cref="EffectAnchorData"/>.
/// </summary>
public sealed partial class EffectAssetDemo : Demo
{
    private const int StepsPerSecond = 15;
    private const int RestartDelaySteps = 20;
    private const int TraceLineCount = 9;
    private const uint SparkSeed = 7u;
    private const string CharacterName = "EffectCharacter";
    private const string CharacterRole = "character";
    private const string ChildName = "Companion";
    private const string EffectsFolder = "Effects";
    private const string PauseStepVariable = "CASAENGINE_EFFECT_DEMO_PAUSE_STEP";
    private const string SampleVariable = "CASAENGINE_PARTICLE_EVENTS_SAMPLE";
    private const string RestSpeedSampleVariable = "CASAENGINE_PARTICLE_REST_SPEED_SAMPLE";
    private const string BillboardPivotSampleVariable = "CASAENGINE_PARTICLE_BILLBOARD_PIVOT_SAMPLE";
    private const string SpawnFrameSampleVariable = "CASAENGINE_PARTICLE_SPAWN_FRAME_SAMPLE";
    private const string AnchorPoseSampleVariable = "CASAENGINE_VFX_ANCHOR_STEP_POSE_SAMPLE";
    private const string AnchorPoseClip = "Soldier_Walk";
    private const string RenderClockSampleVariable = "CASAENGINE_VFX_RENDER_CLOCK_SAMPLE";
    private const string TrailSampleVariable = "CASAENGINE_VFX_TRAIL_SAMPLE";
    private const string TrailStepsVariable = "CASAENGINE_VFX_TRAIL_STEPS_PER_SECOND";
    private const string TrailClip = "Soldier_Run";
    private const string TrailEffectName = "HandTrail";
    private const string PathEffectName = "AnchorPath";
    private const string SampleEffectVariable = "CASAENGINE_VFX_SAMPLE_EFFECT";
    private const string CameraVariable = "CASAENGINE_EFFECT_DEMO_CAMERA";
    private const string SplitVariable = "CASAENGINE_EFFECT_DEMO_SPLIT";
    private const float SplitTurnDegrees = 110f;
    private const string DissolveSampleVariable = "CASAENGINE_VFX_DISSOLVE_SAMPLE";
    private const string DissolveAmountVariable = "CASAENGINE_VFX_DISSOLVE_AMOUNT";
    private const string FreezeAlphaVariable = "CASAENGINE_EFFECT_DEMO_FREEZE_ALPHA";
    private const string RenderClockIdleClip = "Soldier_Idle";
    private const string RenderClockRunClip = "Soldier_Run";
    private const int RenderClockHitStep = 5;
    private const float DefaultFreezeAlpha = 0.5f;
    private const string HandBone = "mixamorig:LeftHand";

    private static readonly Guid GlowModelId = new("6d6f9a30-1c5b-4d3e-9a37-5be0c1d22a01");
    private static readonly Guid BlockModelId = new("6d6f9a30-1c5b-4d3e-9a37-5be0c1d22a02");
    private static readonly Guid ImpactImageId = new("6d6f9a30-1c5b-4d3e-9a37-5be0c1d22a03");
    private static readonly Guid ImpactTextureId = new("6d6f9a30-1c5b-4d3e-9a37-5be0c1d22a04");
    private static readonly Guid SparkImageId = new("6d6f9a30-1c5b-4d3e-9a37-5be0c1d22a05");
    private static readonly Guid SparkTextureId = new("6d6f9a30-1c5b-4d3e-9a37-5be0c1d22a06");
    private static readonly Guid ImpactParticlesId = new("6d6f9a30-1c5b-4d3e-9a37-5be0c1d22a07");
    private static readonly Guid SparkParticlesId = new("6d6f9a30-1c5b-4d3e-9a37-5be0c1d22a08");

    private static readonly Vector3 CharacterPosition = new(-4.2f, 0f, 0f);
    private static readonly Vector3 ChildPosition = new(1.7f, 0f, 0f);
    private static readonly Vector3 MarkerOffset = new(0f, 1.65f, 0f);
    private static readonly Vector3 GlowPosition = new(0f, 1.4f, 0f);
    private static readonly Vector3 ImpactPosition = new(4.2f, 1.2f, 0f);
    private static readonly Vector3 CameraEye = new(0f, 2.6f, 12.5f);
    private static readonly Vector3 CameraFocus = new(0f, 1.2f, 0f);
    private static readonly (string Role, Vector3 Position)[] PathPosts =
        [("first", new(1.4f, 0f, -2.8f)), ("second", new(-1.4f, 0f, -2.8f)), ("third", new(0f, 0f, -3.7f))];
    private static readonly string[] DissolveVariantNames = ["DissolveOpaque", "DissolveAlpha", "DissolveAdditive"];
    // The camera looks along +Z, so +X is on the left of the screen: opaque on the left, alpha in the centre, additive on the right.
    private static readonly float[] DissolveVariantX = [2.2f, 0f, -2.2f];

    private readonly List<string> _trace = [];
    private readonly List<Vector3> _firstPlaySparks = [];
    private readonly List<IDisposable> _holds = [];
    private readonly StringBuilder _traceText = new(1024);
    private CasaEngineGame _game;
    private World _world;
    private CutsceneDirector _director;
    private CutsceneDirector _anchorPoseClipDirector;
    private CutsceneDirector _trailClipDirector;
    private SkinnedMeshComponent _character;
    private SkinnedMeshComponent _child;
    private Entity _characterEntity;
    private readonly Dictionary<string, Entity> _trailRoles = [];
    private Entity _cameraEntity;
    private PerspectiveCameraComponent _splitCamera;
    private VisualEffectAsset _fadeEffect;
    private VisualEffectAsset _glowEffect;
    private VisualEffectAsset _impactEffect;
    private Vector3 _initialBaseTint;
    private float _initialBaseTintAmount;
    private Entity _markerEntity;
    private Entity _glowEntity;
    private Entity _blockEntity;
    private Entity _impactEntity;
    private Entity _sparksEntity;
    private double _accumulatedSeconds;
    private bool _setupPending;
    private bool _paused;
    private int _restartCountdown = -1;
    private int _playStep;
    private bool _firstPlayDone;
    private int _playCount;
    private string _sparkComparison = "first play";
    private bool _sparksSame = true;
    private int _pauseAtStep = -1;
    private VisualEffectAsset _contactEffect;
    private VisualEffectAsset _spawnFrameEffect;
    private VisualEffectAsset _anchorPoseEffect;
    private VisualEffectAsset _renderClockEffect;
    private VisualEffectAsset _trailEffect;
    private string _trailEffectName = TrailEffectName;
    private VisualEffectAsset _dissolveEffect;
    private Entity[] _dissolveSoldiers;
    private SkinnedMeshComponent[] _dissolveMeshes;
    private float _dissolveHeldAmount = -1f;
    private Guid _sampleStandInId;
    private int _stepsPerSecond = StepsPerSecond;
    private RenderInterpolationClock _renderClock;
    private float _freezeAlpha = DefaultFreezeAlpha;
    private int _committedStep;
    private bool _renderClockRunning;
    private Entity _aimEntity;
    private int _handIndex;
    private Quaternion _handBindRotation;
    private Func<Guid, AssetInfo> _previousAssetResolver;
    private bool _usingContactSample;
    private bool _usingRestSpeedSample;
    private bool _usingBillboardPivotSample;
    private readonly List<Vector3> _contacts = new(2);
    private readonly int[] _restSpeedContacts = new int[2];
    private readonly List<string> _firstSamplePlayback = [];

    public override string Title => "Visual effect asset demo";

    public override string Description =>
        "Three visual effect assets (.vfx) built in code, written to files, read back and played by a director on a clock the demo " +
        "advances at 15 steps per second: a child that tints and fades while a marker follows it, an additive mesh that grows and fades, " +
        "and a textured mesh with an impact flipbook and random sparks. The log gives the values of each step.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("play the effects again from the start", "Cutscene.Restart"),
        DemoControl.ForActions("pause or resume the clock", "Cutscene.Stop"),
        DemoControl.ForActions("while paused, advance the clock by one step", "Cutscene.Reset"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Left: the child tints and fades to zero opacity by step 14 while the parent remains opaque. The marker follows the child's world position.",
        "Centre: a mesh with vertex colours, in additive blend and without lighting, grows from 0 to 3 times its size in 14 steps while its opacity falls to 0.",
        "Right: a textured box grows and fades, an impact ring plays 5 images of 2 steps each, and a spark is born at every step from step 2 to step 15, lives 8 steps and may be flipped.",
        "The effects move by whole steps (15 per second): a key at k/15 s is reached exactly at step k, and nothing moves when the clock is paused.",
        "Every play uses the seed 7: the sparks are the same at every play, and the screen says so.",
    };

    public override string DocumentationPath => "docs/engine/demos-check-notes.md";

    // A dark background so the additive effects show, and the usual light rig for the character and the ground.
    public override void ConfigureSceneLighting(World world)
    {
        DemoSceneLightRig.AddLegacyDirectionalRig(world);
        var environmentSettings = world.EnvironmentSettings;
        environmentSettings.Type = EnvironmentType.None;
        environmentSettings.BackgroundMode = EnvironmentBackgroundMode.SolidColor;
        environmentSettings.BackgroundColor = new Color(14, 16, 28);
        environmentSettings.BackgroundCubemap = null;
        environmentSettings.SpecularEnvironmentCubemap = null;
        environmentSettings.AmbientColor = Vector3.One;
        environmentSettings.AmbientIntensity = 0.55f;
        environmentSettings.SpecularIntensity = 0.0f;
        environmentSettings.MarkDirty();
    }

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;

        string spawnFrameSample = Environment.GetEnvironmentVariable(SpawnFrameSampleVariable);
        string anchorPoseSample = Environment.GetEnvironmentVariable(AnchorPoseSampleVariable);
        string contactSample = Environment.GetEnvironmentVariable(SampleVariable);
        string restSpeedSample = Environment.GetEnvironmentVariable(RestSpeedSampleVariable);
        string billboardPivotSample = Environment.GetEnvironmentVariable(BillboardPivotSampleVariable);
        string renderClockSample = Environment.GetEnvironmentVariable(RenderClockSampleVariable);
        string trailSample = Environment.GetEnvironmentVariable(TrailSampleVariable);
        string dissolveSample = Environment.GetEnvironmentVariable(DissolveSampleVariable);
        string captureSample = Environment.GetEnvironmentVariable(CaptureSampleVariable);
        if (!string.IsNullOrWhiteSpace(captureSample))
        {
            SetUpCaptures(Path.GetFullPath(captureSample));
        }
        else if (!string.IsNullOrWhiteSpace(dissolveSample))
        {
            _dissolveEffect = LoadSample(Path.GetFullPath(dissolveSample), "SoldierDissolve");
            _dissolveHeldAmount = float.TryParse(Environment.GetEnvironmentVariable(DissolveAmountVariable), NumberStyles.Float, CultureInfo.InvariantCulture, out float held)
                && held >= 0f && held <= 1f
                ? held
                : -1f;
            SetUpDissolveSoldiers();
        }
        else if (!string.IsNullOrWhiteSpace(trailSample))
        {
            string sampleEffect = Environment.GetEnvironmentVariable(SampleEffectVariable);
            _trailEffectName = string.IsNullOrWhiteSpace(sampleEffect) ? TrailEffectName : sampleEffect.Trim();
            _trailEffect = LoadSample(Path.GetFullPath(trailSample), _trailEffectName, "AnchorPoseRig");
            _trailRoles["actor"] = _characterEntity;
            if (_trailEffectName == PathEffectName)
            {
                foreach ((string role, Vector3 position) in PathPosts)
                {
                    var model = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(0.3f, 0.6f, 0.3f)) };
                    model.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
                    model.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = new Color(120, 126, 150) };
                    model.LocalPosition = position;
                    _trailRoles[role] = new Entity { Name = $"PathPost {role}", RootComponent = model };
                    _world.AddEntity(_trailRoles[role]);
                }
            }

            _stepsPerSecond = Environment.GetEnvironmentVariable(TrailStepsVariable) == "30" ? 30 : StepsPerSecond;
            _trailClipDirector = _world.RuntimeSystems.CreateCutsceneDirector(_stepsPerSecond, sampleClipAnchorPoses: true);
        }
        else if (!string.IsNullOrWhiteSpace(renderClockSample))
        {
            _renderClockEffect = LoadSample(Path.GetFullPath(renderClockSample), "RenderClockImpact", "RenderClockRig");
            _freezeAlpha = float.TryParse(Environment.GetEnvironmentVariable(FreezeAlphaVariable), NumberStyles.Float, CultureInfo.InvariantCulture, out float freezeAlpha)
                && freezeAlpha >= 0f && freezeAlpha < 1f
                ? freezeAlpha
                : DefaultFreezeAlpha;
        }
        else if (!string.IsNullOrWhiteSpace(anchorPoseSample))
        {
            _anchorPoseEffect = LoadSample(Path.GetFullPath(anchorPoseSample), "AnchorStepPose", "AnchorPoseRig");
            _anchorPoseClipDirector = _world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond, sampleClipAnchorPoses: true);
        }
        else if (!string.IsNullOrWhiteSpace(billboardPivotSample))
        {
            _contactEffect = LoadSample(Path.GetFullPath(billboardPivotSample), "ParticleBillboardPivot");
            _usingContactSample = _usingBillboardPivotSample = true;
        }
        else if (!string.IsNullOrWhiteSpace(spawnFrameSample))
        {
            _spawnFrameEffect = LoadSample(Path.GetFullPath(spawnFrameSample), "ParticleSpawnFrames");
            _aimEntity = new Entity { Name = "SpawnFrameAim", RootComponent = new TransformComponent() };
            _world.AddEntity(_aimEntity);
        }
        else if (!string.IsNullOrWhiteSpace(restSpeedSample))
        {
            _contactEffect = LoadSample(Path.GetFullPath(restSpeedSample), "ParticleRestSpeed");
            _usingContactSample = _usingRestSpeedSample = true;
        }
        else if (!string.IsNullOrWhiteSpace(contactSample))
        {
            _contactEffect = LoadSample(Path.GetFullPath(contactSample), "ParticleContacts");
            _usingContactSample = true;
        }
        else
        {
            var riggedModel = game.AssetContentManager.LoadFromFile<RiggedModel>(@"SkinnedMesh\Soldier.glb");
            var skinnedMesh = new SkinnedMesh();
            skinnedMesh.SetRiggedModel(riggedModel);
            _character = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = false, ReceiveShadows = false };
            _character.LocalPosition = CharacterPosition;
            _characterEntity = new Entity { Name = CharacterName, RootComponent = _character };
            _child = new SkinnedMeshComponent
            {
                SkinnedMesh = skinnedMesh,
                CastShadows = false,
                ReceiveShadows = false,
                LocalPosition = ChildPosition,
                LocalScale = new Vector3(0.65f),
            };
            _characterEntity.AddChild(new Entity { Name = ChildName, RootComponent = _child });
        }
        _world.AddEntity(_characterEntity);

        var ground = new Entity { Name = "EffectGround" };
        var groundComponent = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(18f, 0.08f, 8f)) };
        groundComponent.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
        groundComponent.StaticModel.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = new Color(60, 66, 86) };
        groundComponent.Position = new Vector3(0f, _usingBillboardPivotSample ? -0.49f : -0.04f, 0f);
        ground.RootComponent = groundComponent;
        _world.AddEntity(ground);

        _director = _world.RuntimeSystems.CreateCutsceneDirector(_stepsPerSecond);
        _setupPending = true;

        // For a capture: the clock pauses once the first play reaches this step.
        _pauseAtStep = int.TryParse(Environment.GetEnvironmentVariable(PauseStepVariable), NumberStyles.Integer, CultureInfo.InvariantCulture, out int pauseStep)
            ? pauseStep
            : -1;
    }

    // Created after Initialize, as the camera entity of the shot demos is.
    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var entity = new Entity { Name = "EffectCamera" };
        var camera = new PerspectiveCameraComponent();
        entity.RootComponent = camera;
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        _cameraEntity = entity;
        if (Environment.GetEnvironmentVariable(SplitVariable) == "1")
        {
            _splitCamera = new PerspectiveCameraComponent();
            var splitEntity = new Entity { Name = "EffectSplitCamera", RootComponent = _splitCamera };
            splitEntity.Initialize();
            game.GameManager.CurrentWorld.AddEntity(splitEntity);
        }

        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        if (_captureShows.Count > 0)
        {
            camera.SetPositionAndTarget(new Vector3(0.5f, 4.8f, -11f), new Vector3(0.1f, 0.6f, 0f));
        }
        else if (_renderClockEffect != null)
        {
            camera.SetPositionAndTarget(new Vector3(-2.6f, 1.35f, -2.4f), new Vector3(0f, 0.85f, 0f));
        }
        else if (_anchorPoseEffect != null)
        {
            camera.SetPositionAndTarget(new Vector3(-2.7f, 1.65f, 1.9f), new Vector3(0f, 1.1f, 0f));
        }
        else if (_trailEffect != null)
        {
            camera.SetPositionAndTarget(new Vector3(-2.6f, 1.6f, -2.8f), new Vector3(0f, 1.0f, -0.2f));
        }
        else if (_dissolveEffect != null)
        {
            camera.SetPositionAndTarget(new Vector3(1.1f, 1.8f, -5.6f), new Vector3(0f, 0.95f, 0f));
        }
        else if (_usingBillboardPivotSample)
        {
            camera.SetPositionAndTarget(new Vector3(0f, 0.1f, 5.5f), new Vector3(0f, 0.1f, 1.1f));
        }
        else if (_spawnFrameEffect != null)
        {
            camera.SetPositionAndTarget(new Vector3(2f, 2.4f, 4.7f), new Vector3(0f, 0.95f, 0.35f));
        }
        else if (_usingContactSample)
        {
            camera.SetPositionAndTarget(new Vector3(2f, 3f, 5f), new Vector3(0f, 0.65f, 0.25f));
        }
        else
        {
            camera.SetPositionAndTarget(CameraEye, CameraFocus);
        }

        if (TryReadCamera(out Vector3 eye, out Vector3 target))
        {
            camera.SetPositionAndTarget(eye, target);
        }

        if (_splitCamera != null)
        {
            ShowTwoViews((PerspectiveCameraComponent)camera);
        }
    }

    // The same world in two views side by side, the second camera turned around the target of the first.
    private void ShowTwoViews(PerspectiveCameraComponent camera)
    {
        ViewManager views = _game.GameManager.ViewManager;
        PresentationParameters screen = _game.GraphicsDevice.PresentationParameters;
        Rectangle[] areas = SplitScreenLayout.Compute(views.GetLayoutArea(screen.BackBufferWidth, screen.BackBufferHeight), 2, SplitMode.Vertical);
        Vector3 target = camera.KeptTarget.Value;
        Vector3 arm = Vector3.Transform(camera.LocalPosition - target, Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(SplitTurnDegrees)));
        _splitCamera.SetPositionAndTarget(target + arm, target);

        views.Clear();
        views.AutoLayoutMode = SplitMode.Vertical;
        PerspectiveCameraComponent[] cameras = [camera, _splitCamera];
        for (int index = 0; index < cameras.Length; index++)
        {
            cameras[index].OnScreenResized(areas[index].Width, areas[index].Height);
            views.Add(new RenderView(_world, cameras[index], new BackBufferSurface(areas[index])) { Name = $"Effect view {index + 1}" });
        }
    }

    private static bool TryReadCamera(out Vector3 eye, out Vector3 target)
    {
        eye = target = Vector3.Zero;
        string text = Environment.GetEnvironmentVariable(CameraVariable);
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string[] parts = text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);
        var values = new float[6];
        for (int index = 0; index < parts.Length && index < values.Length; index++)
        {
            if (!float.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out values[index]) || !float.IsFinite(values[index]))
            {
                parts = [];
                break;
            }
        }

        if (parts.Length != values.Length)
        {
            Logs.WriteWarning($"[EffectAssetDemo] {CameraVariable} '{text}' is not six numbers (eye x, y, z, target x, y, z); ignored.");
            return false;
        }

        eye = new Vector3(values[0], values[1], values[2]);
        target = new Vector3(values[3], values[4], values[5]);
        return true;
    }

    public override void Update(GameTime gameTime)
    {
        if (_director == null)
        {
            return;
        }

        if (_setupPending && _characterEntity?.World != null && _cameraEntity?.World != null)
        {
            _setupPending = false;
            Setup();
            PlayFromStart();
        }

        if (_fadeEffect == null && _contactEffect == null && _spawnFrameEffect == null && _anchorPoseEffect == null && _renderClockEffect == null
            && _trailEffect == null && _dissolveEffect == null && _captureShows.Count == 0)
        {
            return;
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Restart"))
        {
            PlayFromStart();
        }

        if (_renderClock != null)
        {
            UpdateRenderClock(gameTime.ElapsedGameTime.TotalSeconds);
            return;
        }

        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            _paused = !_paused;
            _accumulatedSeconds = 0d;
        }

        if (_paused)
        {
            if (DemoInput.WasPressed(_game, "Cutscene.Reset"))
            {
                StepOnce();
            }

            DrawContactMarkers();
            return;
        }

        // The game's own clock: whole steps of 1/15 s (1/30 s for a trail sample at 30), the remainder kept for the next frame.
        _accumulatedSeconds += gameTime.ElapsedGameTime.TotalSeconds;
        double stepSeconds = 1d / _stepsPerSecond;
        while (_accumulatedSeconds >= stepSeconds)
        {
            _accumulatedSeconds -= stepSeconds;
            StepOnce();
        }
        DrawContactMarkers();
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null || _director == null)
        {
            return;
        }

        var font = game.FontSystem.GetFont(14);
        _traceText.Clear();
        _traceText.Append("=== Visual effects, ").Append(_stepsPerSecond).Append(" steps per second, play ").Append(_playCount)
            .Append(", step ").Append(_playStep).Append(_paused ? " (paused)" : string.Empty).AppendLine(" ===");
        if (_captureShows.Count > 0)
        {
            _traceText.AppendLine("An effect shows an image of what a cutscene hides at the same step");
        }
        else if (_renderClockEffect != null)
        {
            AppendRenderClockLines();
        }
        else if (_anchorPoseEffect != null)
        {
            _traceText.AppendLine("Gold: step start | Cyan: current logical pose")
                .AppendLine("Upper pair: fixed at birth | Lower pair: followed");
        }
        else if (_dissolveEffect != null)
        {
            _traceText.AppendLine("SoldierDissolve | left: opaque | centre: alpha, opacity 0.6 | right: additive, nearest layer")
                .AppendLine(_dissolveHeldAmount >= 0f
                    ? string.Create(CultureInfo.InvariantCulture, $"Held at amount {_dissolveHeldAmount:0.###} (CASAENGINE_VFX_DISSOLVE_AMOUNT); the effect is not played.")
                    : "Amount 0 to 1 in 14 steps, an orange edge 0.08 wide; the soldiers stay dissolved until the next play.")
                .AppendLine(_sparkComparison);
        }
        else if (_trailEffect != null && _trailEffectName != TrailEffectName)
        {
            _traceText.AppendLine($"{_trailEffectName} | {_trailEffect.Elements.Count} element(s) on the running body, {_stepsPerSecond} steps per second")
                .AppendLine(_sparkComparison);
        }
        else if (_trailEffect != null)
        {
            _traceText.AppendLine("HandTrail | left hand: additive, gradient texture stretched | right hand: alpha, age colour")
                .AppendLine("One sample per step; a segment lives 0.4 s after its newer sample.")
                .AppendLine(_sparkComparison);
        }
        else if (_spawnFrameEffect != null)
        {
            _traceText.AppendLine("ParticleSpawnFrames | p: birth position; v: initial velocity")
                .AppendLine("Hand turns at step 4; body and separate aim turn at step 10.")
                .AppendLine("The editor maps both roles to one stand-in; only the demo uses a separate aim.")
                .AppendLine(_sparkComparison);
        }
        else if (_usingContactSample)
        {
            if (_usingBillboardPivotSample)
            {
                _traceText.AppendLine("Centered (left) | Bottom edge (right) | Gold marks the contact")
                    .AppendLine(_sparkComparison);
            }
            else if (_usingRestSpeedSample)
            {
                _traceText.Append("Automatic (left): ").Append(_restSpeedContacts[0])
                    .Append(" | Explicit 0.05 m/s (right): ").Append(_restSpeedContacts[1]).Append(" | ").AppendLine(_sparkComparison);
            }
            else
            {
                _traceText.Append("ParticleContacts | recorded ground contacts: ").Append(_contacts.Count).Append(" | ").AppendLine(_sparkComparison);
            }
        }
        else
        {
            _traceText.Append("sparks, seed ").Append(SparkSeed).Append(": ").AppendLine(_sparkComparison);
        }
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
        if (_director != null)
        {
            _director.StopEffects();
            _world?.RuntimeSystems.ReleaseCutsceneDirector(_director);
        }

        if (_anchorPoseClipDirector != null)
        {
            _world.RuntimeSystems.ReleaseCutsceneDirector(_anchorPoseClipDirector);
            _anchorPoseClipDirector = null;
        }

        if (_trailClipDirector != null)
        {
            _world.RuntimeSystems.ReleaseCutsceneDirector(_trailClipDirector);
            _trailClipDirector = null;
        }

        if (_renderClock != null)
        {
            _character?.DetachRenderInterpolation();
            _world?.RuntimeSystems.ReleaseRenderInterpolationClock(_renderClock);
            _renderClock = null;
        }

        bool usedCaptures = _captureShows.Count > 0;
        CleanCaptures();

        // The assets made by the demo are given back: the asset manager frees them when the world changes.
        for (int index = 0; index < _holds.Count; index++)
        {
            _holds[index].Dispose();
        }

        _holds.Clear();
        if (_usingContactSample || _spawnFrameEffect != null || _anchorPoseEffect != null || _renderClockEffect != null || _trailEffect != null || _dissolveEffect != null || usedCaptures)
        {
            _game.AssetContentManager.RuntimeContext.ResolveAssetInfo = _previousAssetResolver;
        }
        _usingContactSample = false;
        _usingRestSpeedSample = false;
        _usingBillboardPivotSample = false;
        _previousAssetResolver = null;
        _contactEffect = null;
        _spawnFrameEffect = null;
        _anchorPoseEffect = null;
        _renderClockEffect = null;
        _trailEffect = null;
        _trailEffectName = TrailEffectName;
        _trailRoles.Clear();
        _dissolveEffect = null;
        _dissolveSoldiers = null;
        _dissolveMeshes = null;
        _dissolveHeldAmount = -1f;
        _sampleStandInId = Guid.Empty;
        _stepsPerSecond = StepsPerSecond;
        _freezeAlpha = DefaultFreezeAlpha;
        _committedStep = 0;
        _renderClockRunning = false;
        _aimEntity = null;
        _contacts.Clear();
        _firstSamplePlayback.Clear();
        _trace.Clear();
        _firstPlaySparks.Clear();
        _director = null;
        _character = null;
        _child = null;
        _characterEntity = null;
        _cameraEntity = null;
        if (_splitCamera != null)
        {
            _game.GameManager.ViewManager.Clear();
            _splitCamera = null;
        }

        _fadeEffect = null;
        _glowEffect = null;
        _impactEffect = null;
        _markerEntity = null;
        _glowEntity = null;
        _blockEntity = null;
        _impactEntity = null;
        _sparksEntity = null;
        _world = null;
        _game = null;
        _accumulatedSeconds = 0d;
        _setupPending = false;
        _paused = false;
        _restartCountdown = -1;
        _playStep = 0;
        _playCount = 0;
        _firstPlayDone = false;
        _sparkComparison = "first play";
        _sparksSame = true;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The assets the effects refer to, and the effects themselves
    // ---------------------------------------------------------------------------------------------------------------

    // Run once the world is loaded: the asset manager frees an asset nobody holds when a world change starts, so the demo
    // holds what it makes for as long as it plays.
    private void Setup()
    {
        AssetContentManager assets = _game!.AssetContentManager;
        if (_captureShows.Count > 0)
        {
            return;
        }

        if (_renderClockEffect != null)
        {
            if (!_character.AnimationClips.Any(clip => clip.Name == RenderClockIdleClip)
                || !_character.AnimationClips.Any(clip => clip.Name == RenderClockRunClip))
            {
                throw new InvalidOperationException($"The render clock sample requires the {RenderClockIdleClip} and {RenderClockRunClip} clips.");
            }

            // The host attaches the body to its clock; the director of the effects has none (ADR-0378, D2).
            _renderClock = _world.RuntimeSystems.CreateRenderInterpolationClock(1d / StepsPerSecond);
            _renderClock.AdvancesWithWorld = false;
            _character.AttachRenderInterpolation(_renderClock);
            return;
        }

        if (_dissolveEffect != null)
        {
            // The soldiers keep their bind pose: the dissolve is fixed to the body, a pose would not change it (ADR-0386).
            return;
        }

        if (_trailEffect != null)
        {
            if (!_character.AnimationClips.Any(clip => clip.Name == TrailClip))
            {
                throw new InvalidOperationException($"The trail sample requires the {TrailClip} clip.");
            }

            return;
        }

        if (_anchorPoseEffect != null)
        {
            if (!_character.AnimationClips.Any(clip => clip.Name == AnchorPoseClip))
            {
                throw new InvalidOperationException($"The anchor pose sample requires the {AnchorPoseClip} clip.");
            }

            return;
        }

        if (_spawnFrameEffect != null)
        {
            var skeleton = _character.SkeletonDefinition;
            if (skeleton == null || !skeleton.TryGetJointIndex(HandBone, out _handIndex))
            {
                throw new InvalidOperationException($"The spawn-frame sample requires the {HandBone} joint on Rig/Soldier.");
            }
            _handBindRotation = skeleton.GetBindLocalTransform(_handIndex).Rotation;
            return;
        }

        if (_usingContactSample)
        {
            if (!_character.PlayAnimation("Soldier_Walk"))
            {
                throw new InvalidOperationException("The particle events sample requires the Soldier_Walk clip on Rig/Soldier.");
            }
            _character.PauseAnimation();
            return;
        }

        GraphicsDevice device = _game.GraphicsDevice;

        Hold(assets, GlowModelId, CreateGlowModel());
        Hold(assets, BlockModelId, CreateBlockModel(assets));

        Hold(assets, ImpactImageId, CreateImpactImage(device));
        Hold(assets, ImpactTextureId, new TextureAsset(ImpactImageId, device));
        Hold(assets, SparkImageId, CreateSparkImage(device));
        Hold(assets, SparkTextureId, new TextureAsset(SparkImageId, device));
        Hold(assets, ImpactParticlesId, CreateImpactParticles());
        Hold(assets, SparkParticlesId, CreateSparkParticles());

        // The effects are written as files and read back: what plays is what the file says.
        _fadeEffect = WriteAndReload(CreateFadeEffect(), "character_fade.vfx");
        _glowEffect = WriteAndReload(CreateGlowEffect(), "expanding_glow.vfx");
        _impactEffect = WriteAndReload(CreateImpactEffect(), "impact_sparks.vfx");

        _initialBaseTint = _child.BaseTintColor;
        _initialBaseTintAmount = _child.BaseTintAmount;
        _character.PlayAnimation(0);
        _child.PlayAnimation(0);
    }

    private void Hold<T>(AssetContentManager assets, Guid id, T asset) where T : class
    {
        assets.Replace(id, asset);
        _holds.Add(assets.Acquire<T>(id));
    }

    // A sphere whose vertex colours go from orange at the bottom to pale yellow at the top.
    private static StaticModel CreateGlowModel()
    {
        StaticModel model = StaticModel.CreateFromPrimitive(new SpherePrimitive(1f, 20), "Glow");
        StaticModelMesh mesh = model.Meshes[0];
        var colors = new Color[mesh.GetVertices().Count];
        for (int index = 0; index < colors.Length; index++)
        {
            float height = mesh.GetVertices()[index].Normal.Y * 0.5f + 0.5f;
            colors[index] = Color.Lerp(new Color(255, 70, 20), new Color(255, 235, 160), height);
        }

        mesh.SetColors(colors);
        mesh.Material = new LitDiffuseMaterial { DiffuseColor = Color.White };
        return model;
    }

    // A box with the checker image of the demos project.
    private static StaticModel CreateBlockModel(AssetContentManager assets)
    {
        StaticModel model = StaticModel.CreateFromPrimitive(new BoxPrimitive(1f, 1f, 1f), "Block");
        model.Meshes[0].Material = new LitDiffuseMaterial
        {
            BasColor = assets.LoadFromFile<Texture2D>("checkboard.png"),
            DiffuseColor = Color.White,
        };
        return model;
    }

    // Five images side by side, 64 x 64 each: a ring that widens and thins out.
    private static Texture2D CreateImpactImage(GraphicsDevice device)
    {
        const int frame = 64;
        const int frames = 5;
        var texture = new Texture2D(device, frame * frames, frame);
        var pixels = new Color[frame * frames * frame];
        for (int image = 0; image < frames; image++)
        {
            float radius = 8f + 5.5f * image;
            float fade = 1f - image / (float)frames;
            for (int y = 0; y < frame; y++)
            {
                for (int x = 0; x < frame; x++)
                {
                    float distance = MathF.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f));
                    float ring = Math.Clamp(1f - MathF.Abs(distance - radius) / 4f, 0f, 1f) * fade;
                    pixels[y * frame * frames + image * frame + x] = new Color(ring, ring * 0.85f, ring * 0.45f, ring);
                }
            }
        }

        texture.SetData(pixels);
        return texture;
    }

    // A comet: a bright head at the top left and a tail to the bottom right, so that a flip is visible.
    private static Texture2D CreateSparkImage(GraphicsDevice device)
    {
        const int size = 32;
        var texture = new Texture2D(device, size, size);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = x / (size - 1f);
                float v = y / (size - 1f);
                float along = Math.Clamp((u + v) * 0.5f - 0.1f, 0f, 0.8f) / 0.8f;
                float across = MathF.Abs(u - v) * 0.7071f;
                float width = 0.12f * (1f - along) + 0.01f;
                float value = Math.Clamp(1f - across / width, 0f, 1f) * (1f - along * 0.85f);
                pixels[y * size + x] = new Color(value, value * 0.9f, value * 0.6f, value);
            }
        }

        texture.SetData(pixels);
        return texture;
    }

    // One image per 2 steps: 5 images in 10 steps at 7.5 images per second. One particle, born by a burst at time 0.
    private static ParticleEffectAsset CreateImpactParticles()
    {
        var asset = new ParticleEffectAsset { Name = "ImpactRing" };
        float life = 10f / StepsPerSecond;
        var emitter = new ParticleEmitterDefinition
        {
            Name = "Ring",
            Duration = life,
            Looping = false,
            MaxParticles = 4,
        };

        emitter.Emission.RateOverTime = 0f;
        emitter.Emission.Bursts.Add(new ParticleBurst { Time = 0f, CountMin = 1, CountMax = 1 });
        emitter.Shape.ShapeType = ParticleShapeType.Point;
        emitter.Initial.Lifetime = new FloatRange(life, life);
        emitter.Initial.Speed = new FloatRange(0f, 0f);
        emitter.Initial.Rotation = new FloatRange(0f, 0f);
        emitter.Initial.AngularVelocity = new FloatRange(0f, 0f);
        emitter.Initial.Size = Vector2Range.Constant(new Vector2(2.4f, 2.4f));
        emitter.Initial.StartColor = ColorGradient.White;
        emitter.Simulation.SimulationSpace = ParticleSimulationSpace.World;
        emitter.Simulation.Gravity = Vector3.Zero;
        emitter.Renderer.TextureAssetId = ImpactTextureId;
        emitter.Renderer.Flipbook.Columns = 5;
        emitter.Renderer.Flipbook.Rows = 1;
        emitter.Renderer.Flipbook.FrameCount = 5;
        emitter.Renderer.Flipbook.FramesPerSecond = StepsPerSecond / 2f;
        emitter.Renderer.BlendMode = ParticleBlendMode.Additive;
        emitter.Renderer.RenderQueue = 3100;
        asset.Emitters.Add(emitter);
        return asset;
    }

    // One spark per step for 14 steps, each living 8 steps, flipped at random in X and in Y.
    private static ParticleEffectAsset CreateSparkParticles()
    {
        var asset = new ParticleEffectAsset { Name = "Sparks" };
        float life = 8f / StepsPerSecond;
        var emitter = new ParticleEmitterDefinition
        {
            Name = "Sparks",
            Duration = 14f / StepsPerSecond,
            Looping = false,
            MaxParticles = 64,
        };

        emitter.Emission.RateOverTime = StepsPerSecond;
        emitter.Shape.ShapeType = ParticleShapeType.Sphere;
        emitter.Shape.Radius = 0.05f;
        emitter.Initial.Lifetime = new FloatRange(life, life);
        emitter.Initial.Speed = new FloatRange(2.2f, 4.2f);
        emitter.Initial.Rotation = new FloatRange(0f, 0f);
        emitter.Initial.AngularVelocity = new FloatRange(0f, 0f);
        emitter.Initial.Size = new Vector2Range(new Vector2(0.45f), new Vector2(0.7f));
        emitter.Initial.StartColor = ColorGradient.Constant(new Color(255, 225, 140));
        emitter.Flip.XProbability = 0.5f;
        emitter.Flip.YProbability = 0.5f;
        emitter.Simulation.SimulationSpace = ParticleSimulationSpace.World;
        emitter.Simulation.Gravity = new Vector3(0f, -9.8f, 0f);
        emitter.Simulation.GravityScale = 0.3f;
        emitter.Simulation.Drag = 0.1f;
        emitter.Simulation.AlphaOverLifetime = FloatCurve.FadeOut();
        emitter.Renderer.TextureAssetId = SparkTextureId;
        emitter.Renderer.BlendMode = ParticleBlendMode.Additive;
        emitter.Renderer.RenderQueue = 3200;
        asset.Emitters.Add(emitter);
        return asset;
    }

    // The marker and the bound tracks address the same child, but only the marker is placed at its world position.
    private static VisualEffectAsset CreateFadeEffect()
    {
        var asset = new VisualEffectAsset { Name = "CharacterFade", DurationSeconds = 15.0 / StepsPerSecond };
        string target = "$" + CharacterRole;
        var element = new VisualEffectBoundMeshesElement { Name = ChildName, Target = target, ChildPath = ChildName, KeepAtEnd = true };

        var tint = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Step);
        for (int step = 0; step < 14; step++)
        {
            float other = 0.75f * (1f - step / 13f);
            tint.AddVectorKey(step / (double)StepsPerSecond, new Vector3(1f, other, other));
        }

        var amount = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Step);
        amount.AddNumberKey(0.0, 0.85f);

        var opacity = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        opacity.AddNumberKey(0.0, 1f);
        opacity.AddNumberKey(14.0 / StepsPerSecond, 0f);

        var blend = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
        blend.AddEnumKey(0.0, (int)RiggedMaterialBlendMode.Alpha);

        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintColor, tint));
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, amount));
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Blend, blend));
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacity));
        asset.Elements.Add(element);

        var marker = new VisualEffectMeshElement
        {
            Name = "Child marker",
            ModelAssetId = GlowModelId,
            Blend = RiggedMaterialBlendMode.Additive,
            Anchor = new EffectAnchorData { Target = target, ChildPath = ChildName, Offset = MarkerOffset },
        };
        var size = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Step);
        size.AddNumberKey(0.0, 0.18f);
        marker.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, size));
        asset.Elements.Add(marker);
        return asset;
    }

    // Effect 2: a mesh with vertex colours, additive and unlit, from 0 to 3 times its size in 14 steps, its opacity from 1 to 0.
    // The scale is multiplied by the play parameter "size" (1 unless the play says otherwise).
    private static VisualEffectAsset CreateGlowEffect()
    {
        var asset = new VisualEffectAsset { Name = "ExpandingGlow", DurationSeconds = 14.0 / StepsPerSecond };
        asset.Parameters.Add(new VisualEffectParameter("size", 1f));
        var element = new VisualEffectMeshElement { Name = "Glow", ModelAssetId = GlowModelId, Blend = RiggedMaterialBlendMode.Additive };

        double last = 13.0 / StepsPerSecond;
        var scale = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear) { ScaleByParameter = "size" };
        scale.AddNumberKey(0.0, 0f);
        scale.AddNumberKey(last, 3f);

        var opacity = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        opacity.AddNumberKey(0.0, 1f);
        opacity.AddNumberKey(last, 0f);

        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, scale));
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacity));
        asset.Elements.Add(element);
        return asset;
    }

    // Effect 3: a textured box that grows and fades for 14 steps, an impact flipbook from step 0 (drawn in front of the box by a
    // camera offset a play parameter can change), and sparks from step 2, one per step for 14 steps. The effect lasts until the last
    // spark has died: step 2 + 13 births + 8 steps of life = 24 steps.
    private static VisualEffectAsset CreateImpactEffect()
    {
        var asset = new VisualEffectAsset { Name = "ImpactSparks", DurationSeconds = 24.0 / StepsPerSecond };
        asset.Parameters.Add(new VisualEffectParameter("impact_offset", 1.5f));

        var block = new VisualEffectMeshElement
        {
            Name = "Block",
            ModelAssetId = BlockModelId,
            Blend = RiggedMaterialBlendMode.Alpha,
            EndSeconds = 14.0 / StepsPerSecond,
        };
        double last = 13.0 / StepsPerSecond;
        var scale = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        scale.AddNumberKey(0.0, 0.5f);
        scale.AddNumberKey(last, 1.5f);
        var opacity = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Ease);
        opacity.AddNumberKey(0.0, 1f);
        opacity.AddNumberKey(last, 0.2f);
        block.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, scale));
        block.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacity));
        asset.Elements.Add(block);

        asset.Elements.Add(new VisualEffectParticlesElement
        {
            Name = "Impact",
            ParticleAssetId = ImpactParticlesId,
            CameraOffsetParameter = "impact_offset",
        });
        asset.Elements.Add(new VisualEffectParticlesElement
        {
            Name = "Sparks",
            ParticleAssetId = SparkParticlesId,
            StartSeconds = 2.0 / StepsPerSecond,
        });
        return asset;
    }

    private VisualEffectAsset WriteAndReload(VisualEffectAsset asset, string fileName)
    {
        string directory = Path.Combine(EngineEnvironment.ProjectPath, EffectsFolder);
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, fileName);

        var node = new JObject();
        VisualEffectAssetJsonSerializer.Save(asset, node);
        File.WriteAllText(path, node.ToString(Formatting.Indented));

        var loaded = new VisualEffectAsset();
        loaded.Load(JObject.Parse(File.ReadAllText(path)));
        VisualEffectValidationResult validation = loaded.Validate();
        foreach (VisualEffectValidationMessage error in validation.Errors)
        {
            Logs.WriteWarning($"[EffectAssetDemo] {fileName}: {error.Path}: {error.Message}");
        }

        Logs.WriteInfo($"[EffectAssetDemo] {fileName} written and read back: {loaded.Elements.Count} element(s), {loaded.DurationSeconds.ToString("0.000", CultureInfo.InvariantCulture)} s.");
        return loaded;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Play
    // ---------------------------------------------------------------------------------------------------------------

    private void PlayFromStart()
    {
        if (_director == null || (_fadeEffect == null && _contactEffect == null && _spawnFrameEffect == null && _anchorPoseEffect == null && _renderClockEffect == null
            && _trailEffect == null && _dissolveEffect == null && _captureShows.Count == 0))
        {
            return;
        }

        _restartCountdown = -1;
        int stopped = _director.EffectCount;
        _director.StopEffects();
        _trace.Clear();

        // A restart before the first play ended keeps it the first play: its record starts over, so the later plays compare with a whole one.
        if (_firstPlayDone)
        {
            _playCount++;
        }
        else
        {
            _playCount = 1;
            _firstPlaySparks.Clear();
            _firstSamplePlayback.Clear();
        }

        _playStep = 0;
        if (_captureShows.Count > 0)
        {
            PlayCaptures();
            return;
        }

        PoseCharacterPair();
        _sparkComparison = _firstPlayDone ? "comparing with the first play" : "first play";
        _sparksSame = true;

        if (_renderClockEffect != null)
        {
            // Back to the idle pose without drawing a blend from the run.
            _character.ResetInterpolation();
            if (_playCount == 1 && _pauseAtStep == 0)
            {
                _paused = true;
                _accumulatedSeconds = 0d;
            }

            LogRenderClockStep();
            return;
        }

        if (_dissolveEffect != null)
        {
            if (_dissolveHeldAmount >= 0f)
            {
                HoldDissolve();
            }
            else
            {
                for (int index = 0; index < _dissolveSoldiers.Length; index++)
                {
                    if (_director.PlayEffect(_dissolveEffect, roles: new Dictionary<string, Entity> { ["actor"] = _dissolveSoldiers[index] }) <= 0)
                    {
                        throw new InvalidOperationException($"Cannot play {_dissolveEffect.Name}: {_director.LastEffectFailure}");
                    }
                }
            }

            if (_playCount == 1 && _pauseAtStep == 0)
            {
                _paused = true;
                _accumulatedSeconds = 0d;
            }

            LogDissolveStep();
            return;
        }

        if (_trailEffect != null)
        {
            // The clip is posed for step 0 before the effect takes its first samples (ADR-0376). A looped clip is driven only
            // while its play runs: the play waits beyond the end of the effect, as in the editor preview.
            var run = new SequenceCutsceneActionData();
            run.Actions.Add(new PlayClipCutsceneActionData { EntityName = _characterEntity.Name, Clip = TrailClip, Loop = true, Wait = PlayClipWait.None });
            run.Actions.Add(new WaitCutsceneActionData { Seconds = (float)_trailEffect.DurationSeconds + 1f });
            _trailClipDirector.Play(new CutsceneAsset { Name = "Trail clip", RootAction = run });
            _trailClipDirector.Step();
            if (_director.PlayEffect(_trailEffect, roles: _trailRoles) <= 0)
            {
                throw new InvalidOperationException($"Cannot play {_trailEffect.Name}: {_director.LastEffectFailure}");
            }

            if (_playCount == 1 && _pauseAtStep == 0)
            {
                _paused = true;
                _accumulatedSeconds = 0d;
            }

            LogTrailStep();
            return;
        }

        if (_anchorPoseEffect != null)
        {
            _anchorPoseClipDirector.Play(new CutsceneAsset
            {
                Name = "Anchor pose clip",
                RootAction = new PlayClipCutsceneActionData { EntityName = _characterEntity.Name, Clip = AnchorPoseClip, Speed = 3f },
            });
            _anchorPoseClipDirector.Step();
            if (_director.PlayEffect(_anchorPoseEffect, roles: new Dictionary<string, Entity> { ["actor"] = _characterEntity }) <= 0)
            {
                throw new InvalidOperationException($"Cannot play {_anchorPoseEffect.Name}: {_director.LastEffectFailure}");
            }

            if (_playCount == 1 && _pauseAtStep == 0)
            {
                _paused = true;
                _accumulatedSeconds = 0d;
            }

            LogAnchorPoseStep();
            return;
        }

        if (_spawnFrameEffect != null)
        {
            Logs.WriteInfo($"[ParticleSpawnFrames] Stop: {stopped} -> {_director.EffectCount} active effects.");
            if (_director.PlayEffect(_spawnFrameEffect, roles: new Dictionary<string, Entity>
            {
                ["actor"] = _characterEntity,
                ["aim"] = _aimEntity,
            }) <= 0)
            {
                throw new InvalidOperationException($"Cannot play the spawn-frame sample: {_director.LastEffectFailure}");
            }
            LogSpawnFrameStep();
            return;
        }

        if (_usingContactSample)
        {
            _contacts.Clear();
            Array.Clear(_restSpeedContacts);
            Logs.WriteInfo($"[{_contactEffect.Name}] Stop: {stopped} -> {_director.EffectCount} active effects.");
            if (_director.PlayEffect(_contactEffect, roles: new Dictionary<string, Entity> { ["actor"] = _characterEntity }) <= 0)
            {
                throw new InvalidOperationException($"Cannot play {_contactEffect.Name}: {_director.LastEffectFailure}");
            }
            LogContactStep();
            return;
        }

        // The first effect keeps its final state (keep_at_end); put the child back for a replay.
        _child.Opacity = 1f;
        _child.BaseTintColor = _initialBaseTint;
        _child.BaseTintAmount = _initialBaseTintAmount;

        var glowAnchor = new EffectAnchorData { Position = GlowPosition };
        var impactAnchor = new EffectAnchorData { Position = ImpactPosition };
        var sparkParameters = new Dictionary<string, float> { ["seed"] = SparkSeed };

        _director.PlayEffect(_fadeEffect, roles: new Dictionary<string, Entity> { [CharacterRole] = _characterEntity });
        _director.PlayEffect(_glowEffect, glowAnchor);
        _director.PlayEffect(_impactEffect, impactAnchor, null, sparkParameters);

        _markerEntity = FindElementEntity(_fadeEffect, 1);
        _glowEntity = FindElementEntity(_glowEffect, 0);
        _blockEntity = FindElementEntity(_impactEffect, 0);
        _impactEntity = FindElementEntity(_impactEffect, 1);
        _sparksEntity = FindElementEntity(_impactEffect, 2);

        // An effect shows its first picture, the step 0, as soon as it plays.
        LogStep();
    }

    private void StepOnce()
    {
        if (_director == null)
        {
            return;
        }

        if (_restartCountdown >= 0)
        {
            if (--_restartCountdown < 0)
            {
                PlayFromStart();
            }

            return;
        }

        if (_captureShows.Count > 0)
        {
            StepCaptures();
            return;
        }

        _playStep++;
        PoseCharacterPair();
        _anchorPoseClipDirector?.Step();
        _trailClipDirector?.Step();
        _director.Step();
        if (_renderClockEffect != null)
        {
            // The impact is born at the step where the clip starts, on the pose of that step; the commit comes after.
            if (_playStep == RenderClockHitStep
                && _director.PlayEffect(_renderClockEffect, roles: new Dictionary<string, Entity> { ["actor"] = _characterEntity }) <= 0)
            {
                throw new InvalidOperationException($"Cannot play {_renderClockEffect.Name}: {_director.LastEffectFailure}");
            }

            LogRenderClockStep();
        }
        else if (_anchorPoseEffect != null)
        {
            LogAnchorPoseStep();
        }
        else if (_dissolveEffect != null)
        {
            LogDissolveStep();
        }
        else if (_trailEffect != null)
        {
            LogTrailStep();
        }
        else if (_spawnFrameEffect != null)
        {
            LogSpawnFrameStep();
        }
        else if (_usingContactSample)
        {
            LogContactStep();
        }
        else
        {
            LogStep();
        }

        if (_playCount == 1 && _playStep == _pauseAtStep)
        {
            _paused = true;
            _accumulatedSeconds = 0d;
        }

        if (_director.EffectCount == 0 && (_renderClockEffect == null || _playStep > RenderClockHitStep))
        {
            _firstPlayDone = true;
            _sparkComparison = _playCount == 1
                ? "first play recorded"
                : !_sparksSame ? "DIFFERENT from the first play"
                : _usingContactSample || _spawnFrameEffect != null || _anchorPoseEffect != null || _renderClockEffect != null || _trailEffect != null || _dissolveEffect != null
                    ? "same trace as the first play" : "same sparks as the first play";
            Logs.WriteInfo($"[EffectAssetDemo] play {_playCount} ended at step {_playStep}: {_sparkComparison}.");
            _restartCountdown = RestartDelaySteps;
        }
    }

    private void PoseCharacterPair()
    {
        if (_renderClockEffect != null)
        {
            // Idle until the hit step, then the run from its first key: the pose jumps at that step.
            bool running = _playStep >= RenderClockHitStep;
            if (running != _renderClockRunning || _playStep == 0)
            {
                _character.PlayAnimation(running ? RenderClockRunClip : RenderClockIdleClip);
                _character.PauseAnimation();
                _renderClockRunning = running;
            }

            _character.SeekAnimation((running ? _playStep - RenderClockHitStep : _playStep) / (float)StepsPerSecond);
            return;
        }

        if (_anchorPoseEffect != null || _trailEffect != null || _dissolveEffect != null)
        {
            return;
        }

        if (_spawnFrameEffect != null)
        {
            _characterEntity.RootComponent.LocalOrientation = _playStep >= 10
                ? Quaternion.CreateFromAxisAngle(Vector3.Up, -MathHelper.PiOver2) : Quaternion.Identity;
            _aimEntity.RootComponent.LocalOrientation = _playStep >= 10
                ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2) : Quaternion.Identity;
            var handRotation = _playStep >= 4
                ? _handBindRotation * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2) : _handBindRotation;
            _character.SetBoneRotationConstraint(0, new BoneRotationConstraint(_handIndex, handRotation));
            _character.SeekAnimation(0f);
            return;
        }

        if (_usingContactSample)
        {
            _character.SeekAnimation(_playStep / (float)StepsPerSecond);
            return;
        }

        float phase = _playStep * MathHelper.TwoPi / 24f;
        _character.LocalPosition = CharacterPosition + new Vector3(0.45f * MathF.Sin(phase), 0f, 0f);
        _child.LocalPosition = ChildPosition + new Vector3(0f, 0.35f * (1f - MathF.Cos(phase)), 0f);
    }

    // The host's loop for the render clock sample: the demo advances the clock, steps the logic, then commits.
    private void UpdateRenderClock(double elapsedSeconds)
    {
        if (DemoInput.WasPressed(_game, "Cutscene.Stop"))
        {
            _paused = !_paused;
            _accumulatedSeconds = 0d;
        }

        if (_paused)
        {
            if (DemoInput.WasPressed(_game, "Cutscene.Reset"))
            {
                // The drawing reaches the last step, then one step is committed on time.
                _renderClock.Advance((1f - _renderClock.Alpha) * _renderClock.IntervalSeconds);
                StepAndCommit(0d);
            }

            HoldRenderClock();
            return;
        }

        _renderClock.Advance(elapsedSeconds);
        _accumulatedSeconds += elapsedSeconds;
        double stepSeconds = 1d / StepsPerSecond;
        while (_accumulatedSeconds >= stepSeconds)
        {
            _accumulatedSeconds -= stepSeconds;
            StepAndCommit(_accumulatedSeconds);
            if (_paused)
            {
                _accumulatedSeconds = 0d;
                HoldRenderClock();
                return;
            }
        }
    }

    // A step of the logic and of the effects, then its commit: what the step changed is drawn from the next frame on.
    private void StepAndCommit(double lateSeconds)
    {
        StepOnce();
        _renderClock.Commit(lateSeconds);
        _committedStep = _playStep;
    }

    // Paused, the drawing stops between two steps, at the freeze alpha when it is not past it already.
    private void HoldRenderClock()
    {
        float alpha = _renderClock.Alpha;
        if (alpha < _freezeAlpha)
        {
            _renderClock.Advance((_freezeAlpha - alpha) * _renderClock.IntervalSeconds);
        }
    }

    private void AppendRenderClockLines()
    {
        float alpha = _renderClock?.Alpha ?? 1f;
        float bodyStep = _renderClock == null || _renderClock.CommitCount == 0 || alpha >= 1f ? _committedStep : _committedStep - 1 + alpha;
        _traceText.Append("Render clock ").Append(StepsPerSecond).Append(" steps/s | Alpha ").Append(F(alpha))
            .Append(_paused ? " (held)" : string.Empty).Append(" | hit at step ").Append(RenderClockHitStep).AppendLine();
        _traceText.Append("Drawn step | body ").Append(F(bodyStep)).Append(" | effect ");
        if (FindElementEntity(_renderClockEffect, 0)?.RootComponent is not { } impact)
        {
            _traceText.AppendLine("(no impact)");
        }
        else if (impact.RenderInterpolationClock != null)
        {
            _traceText.Append(F(bodyStep)).AppendLine(" (on the body's clock)");
        }
        else
        {
            _traceText.Append(_playStep).AppendLine(" (logic step)");
        }

        _traceText.AppendLine(_sparkComparison);
    }

    private void LogRenderClockStep()
    {
        _trace.Clear();
        string clip = _renderClockRunning ? RenderClockRunClip : RenderClockIdleClip;
        string line = FindElementEntity(_renderClockEffect, 0)?.RootComponent is { } impact
            ? $"step {_playStep} | {clip} | impact at {Point(impact.Position)}"
            : $"step {_playStep} | {clip} | no impact";
        _trace.Add(line);
        Logs.WriteInfo($"[RenderClockImpact] {line}");
        CompareSampleStep(line);
    }

    private VisualEffectAsset LoadSample(string directory, string effectName, string standInName = "SoldierHierarchy")
    {
        var assets = _game.AssetContentManager;
        var entries = (JArray)JObject.Parse(File.ReadAllText(Path.Combine(directory, "AssetInfos.json")))["asset_infos"];
        var sample = new Dictionary<Guid, AssetInfo>();
        Guid standIn = Guid.Empty;
        Guid effect = Guid.Empty;
        foreach (JObject entry in entries)
        {
            var info = new AssetInfo();
            info.Load(entry);
            string relative = info.FileName.Replace('\\', Path.DirectorySeparatorChar);
            info.FileName = Path.Combine(directory, relative);
            sample.Add(info.Id, info);
            if (info.Name == standInName) standIn = info.Id;
            // A cutscene may have the name of the effect it plays.
            if (info.Name == effectName && relative.EndsWith(".vfx", StringComparison.OrdinalIgnoreCase)) effect = info.Id;
        }

        if (standIn == Guid.Empty || effect == Guid.Empty)
        {
            throw new InvalidDataException($"Missing {standInName} or {effectName} in the catalog at '{directory}'.");
        }

        _previousAssetResolver = assets.RuntimeContext.ResolveAssetInfo;
        assets.RuntimeContext.ResolveAssetInfo = id => sample.TryGetValue(id, out var item) ? item : _previousAssetResolver(id);
        _sampleStandInId = standIn;
        _characterEntity = assets.LoadCopy<Entity>(standIn);
        _character = _characterEntity.RootComponent as SkinnedMeshComponent ?? _characterEntity.Children.Single(item => item.Name == "Rig")
            .Children.Single(item => item.Name == "Soldier").GetComponent<SkinnedMeshComponent>();
        var handle = assets.Acquire<VisualEffectAsset>(effect);
        _holds.Add(handle);
        return handle.Asset;
    }

    private void LogAnchorPoseStep()
    {
        _trace.Clear();
        for (int index = 0; index < _anchorPoseEffect.Elements.Count; index++)
        {
            if (FindElementEntity(_anchorPoseEffect, index)?.RootComponent is not { } root)
            {
                continue;
            }

            var element = (VisualEffectMeshElement)_anchorPoseEffect.Elements[index];
            string line = $"step {_playStep} | {element.Name}: joint {Point(root.LocalPosition - element.Anchor.Offset)}";
            _trace.Add(line);
            Logs.WriteInfo($"[AnchorStepPose] {line}");
        }

        CompareSampleStep(string.Join('\n', _trace));
    }

    // Three copies of the stand-in side by side, one per blend variant (ADR-0386); the first is the character the demo adds to the world.
    private void SetUpDissolveSoldiers()
    {
        _dissolveSoldiers = new Entity[DissolveVariantNames.Length];
        _dissolveMeshes = new SkinnedMeshComponent[DissolveVariantNames.Length];
        for (int index = 0; index < _dissolveSoldiers.Length; index++)
        {
            Entity soldier = index == 0 ? _characterEntity : _game.AssetContentManager.LoadCopy<Entity>(_sampleStandInId);
            soldier.Name = DissolveVariantNames[index];
            soldier.RootComponent.LocalPosition = new Vector3(DissolveVariantX[index], 0f, 0f);
            SkinnedMeshComponent mesh = soldier.Children.Single(item => item.Name == "Rig")
                .Children.Single(item => item.Name == "Soldier").GetComponent<SkinnedMeshComponent>();
            if (index == 1)
            {
                mesh.BlendModeOverride = RiggedMaterialBlendMode.Alpha;
                mesh.Opacity = 0.6f;
            }
            else if (index == 2)
            {
                mesh.BlendModeOverride = RiggedMaterialBlendMode.Additive;
                mesh.BlendLayering = SkinnedBlendLayering.NearestLayer;
            }

            _dissolveSoldiers[index] = soldier;
            _dissolveMeshes[index] = mesh;
            if (index > 0)
            {
                _world.AddEntity(soldier);
            }
        }

        _character = _dissolveMeshes[0];
    }

    // The values the effect gives at its first key, at the held amount: the same edge, noise size and seed as a play.
    private void HoldDissolve()
    {
        var element = (VisualEffectBoundMeshesElement)_dissolveEffect.Elements[0];
        Vector4 edge = element.FindTrack(VisualEffectProperty.DissolveEdgeColor)?.Keys[0].Value ?? Vector4.One;
        float width = element.FindTrack(VisualEffectProperty.DissolveEdgeWidth)?.Keys[0].Value.X ?? 0f;
        for (int index = 0; index < _dissolveMeshes.Length; index++)
        {
            SkinnedMeshComponent mesh = _dissolveMeshes[index];
            mesh.DissolveAmount = _dissolveHeldAmount;
            mesh.DissolveEdgeColor = new Vector3(edge.X, edge.Y, edge.Z);
            mesh.DissolveEdgeWidth = width;
            mesh.DissolveNoiseCells = element.DissolveNoiseCells;
            mesh.DissolveSeed = _dissolveEffect.Seed;
        }
    }

    private void LogDissolveStep()
    {
        _trace.Clear();
        for (int index = 0; index < _dissolveMeshes.Length; index++)
        {
            SkinnedMeshComponent mesh = _dissolveMeshes[index];
            string line = string.Create(CultureInfo.InvariantCulture,
                $"step {_playStep} | {DissolveVariantNames[index]}: amount {mesh.DissolveAmount:0.000}, edge {Point(mesh.DissolveEdgeColor)} width {mesh.DissolveEdgeWidth:0.000}, cells {mesh.DissolveNoiseCells:0.##}, seed {mesh.DissolveSeed}");
            _trace.Add(line);
            Logs.WriteInfo($"[SoldierDissolve] {line}");
        }

        CompareSampleStep(string.Join('\n', _trace));
    }

    // The box of the living segments of each trail. The first step of an element takes one sample and draws no segment (ADR-0380).
    private void LogTrailStep()
    {
        _trace.Clear();
        for (int index = 0; index < _trailEffect.Elements.Count; index++)
        {
            if (FindElementEntity(_trailEffect, index)?.RootComponent is not { } root)
            {
                continue;
            }

            string ribbon = _trailEffectName != TrailEffectName
                ? $"position {Point(root.Position)}, scale {Point(root.Scale)}"
                : _playStep == 0 ? "one sample, no segment" : BoxText(root.GetBoundingBox());
            string line = $"step {_playStep} | {_trailEffect.Elements[index].Name}: {ribbon}";
            _trace.Add(line);
            Logs.WriteInfo($"[{_trailEffectName}] {line}");
        }

        CompareSampleStep(string.Join('\n', _trace));

        static string BoxText(BoundingBox box) => $"ribbon box {Point(box.Min)} to {Point(box.Max)}";
    }

    private void LogSpawnFrameStep()
    {
        var trace = new StringBuilder();
        for (int index = 0; index < _spawnFrameEffect.Elements.Count; index++)
        {
            if (FindElementEntity(_spawnFrameEffect, index)?.GetComponent<ParticleSystemComponent>()?.RuntimeInstance is not { } system)
            {
                continue;
            }
            var emitter = system.Emitters[0];
            foreach (int i in emitter.AliveParticleIndices)
            {
                ref Particle particle = ref emitter.GetParticle(i);
                if (particle.AgeSteps == 0)
                {
                    trace.AppendLine(CultureInfo.InvariantCulture,
                        $"step {_playStep} | {_spawnFrameEffect.Elements[index].Name}: p={Point(particle.Position)} v={Point(particle.InitialVelocity)}");
                }
                else if (_playStep == 12 && particle.AgeSteps == 12)
                {
                    trace.AppendLine(CultureInfo.InvariantCulture,
                        $"step {_playStep} | {_spawnFrameEffect.Elements[index].Name}: original spark at {Point(particle.Position)} v={Point(particle.Velocity)}");
                }
            }
        }

        string text = trace.ToString();
        CompareSampleStep(text);
        if (text.Length == 0)
        {
            return;
        }
        _trace.Clear();
        foreach (string line in text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries))
        {
            Logs.WriteInfo($"[ParticleSpawnFrames] play {_playCount}: {line}");
            _trace.Add(line);
        }
    }

    private void LogContactStep()
    {
        if (_usingRestSpeedSample || _usingBillboardPivotSample)
        {
            LogPairedContactStep();
            return;
        }

        var line = new StringBuilder();
        line.Append(CultureInfo.InvariantCulture, $"s={_playStep / (double)StepsPerSecond:F3}");
        if (FindElementEntity(_contactEffect, 0)?.GetComponent<ParticleSystemComponent>()?.RuntimeInstance is { } system)
        {
            var casing = system.Emitters[0];
            var sparks = system.Emitters[1];
            line.Append($" | casing={casing.AliveCount}");
            foreach (int i in casing.AliveParticleIndices)
            {
                ref Particle particle = ref casing.GetParticle(i);
                line.Append(CultureInfo.InvariantCulture, $" p={Point(particle.Position)} v={Point(particle.Velocity)} yaw={particle.MeshYawDegrees:F1}");
            }

            int newborns = 0;
            Vector3 position = default;
            foreach (int i in sparks.AliveParticleIndices)
            {
                ref Particle spark = ref sparks.GetParticle(i);
                if (spark.AgeSteps == 0)
                {
                    position = spark.Position;
                    newborns++;
                }
            }

            if (newborns != 0)
            {
                float height = casing.Definition.Collision.GroundHeight;
                bool contact = MathF.Abs(position.Y - height) < 1e-5f;
                if (contact)
                {
                    _contacts.Add(position);
                }
                line.Append($" | {(contact ? $"contact {_contacts.Count}" : "birth")}: {newborns} sparks age=0 at {Point(position)}");
            }
        }

        for (int i = 1; i <= 5; i++)
        {
            if (FindElementEntity(_contactEffect, i)?.GetComponent<ParticleSystemComponent>()?.RuntimeInstance is not { } systemAtAnchor)
            {
                continue;
            }
            var emitter = systemAtAnchor.Emitters[0];
            if (emitter.AliveCount > 0)
            {
                ref Particle particle = ref emitter.GetParticle(emitter.AliveParticleIndices[0]);
                if (i <= 3 && particle.AgeSteps == 0)
                {
                    line.Append($" | dust {i} at {Point(particle.Position)}");
                }
                else if (i > 3 && _playStep <= 1)
                {
                    line.Append(CultureInfo.InvariantCulture, $" | strip {i - 3} {Point(particle.Position)} yaw={particle.MeshYawDegrees:F1}");
                }
            }
        }

        string text = line.ToString();
        CompareSampleStep(text);
        Logs.WriteInfo($"[ParticleContacts] play {_playCount}: {text}");
        _trace.Add(text);
        if (_trace.Count > TraceLineCount)
        {
            _trace.RemoveAt(0);
        }
    }

    private void LogPairedContactStep()
    {
        var trace = new StringBuilder();
        for (int index = 0; index < _restSpeedContacts.Length; index++)
        {
            var system = FindElementEntity(_contactEffect, index)?.GetComponent<ParticleSystemComponent>()?.RuntimeInstance;
            if (system == null)
            {
                continue;
            }

            var sparks = system.Emitters[1];
            int newborns = 0;
            Vector3 point = default;
            foreach (int i in sparks.AliveParticleIndices)
            {
                ref Particle spark = ref sparks.GetParticle(i);
                if (spark.AgeSteps == 0)
                {
                    point = spark.Position;
                    newborns++;
                }
            }
            if (newborns == 0)
            {
                continue;
            }

            _contacts.Add(point);
            int ordinal = ++_restSpeedContacts[index];
            string line = $"step {_playStep} | {_contactEffect.Elements[index].Name}: contact {ordinal}, ";
            if (_usingBillboardPivotSample)
            {
                var markers = system.Emitters[2];
                string marker = markers.AliveCount == 0 ? "missing" : Point(markers.GetParticle(markers.AliveParticleIndices[0]).Position);
                line += $"{newborns} quads at {Point(point)}, marker: {marker}";
            }
            else
            {
                line += $"{newborns} sparks at {Point(point)}, casings alive: {system.Emitters[0].AliveCount}";
            }
            trace.AppendLine(line);
            Logs.WriteInfo($"[{_contactEffect.Name}] play {_playCount}: {line}");
            _trace.Add(line);
        }

        CompareSampleStep(trace.ToString());
    }

    private void CompareSampleStep(string text)
    {
        if (!_firstPlayDone)
        {
            _firstSamplePlayback.Add(text);
        }
        else if (_playStep >= _firstSamplePlayback.Count || text != _firstSamplePlayback[_playStep])
        {
            _sparksSame = false;
        }
    }

    private static string Point(Vector3 p) => string.Create(CultureInfo.InvariantCulture, $"({p.X:F3},{p.Y:F3},{p.Z:F3})");

    private void DrawContactMarkers()
    {
        if (!_usingContactSample || _usingBillboardPivotSample)
        {
            return;
        }

        var lines = _game.Line3dRendererComponent;
        lines.AddLine(new Vector3(-2, 0.02f, 0), new Vector3(2, 0.02f, 0), Color.SlateGray);
        lines.AddLine(new Vector3(0, 0.02f, -2), new Vector3(0, 0.02f, 2), Color.SlateGray);
        foreach (Vector3 point in _contacts)
        {
            lines.AddLine(point - Vector3.UnitX * 0.09f, point + Vector3.UnitX * 0.09f, Color.Orange);
            lines.AddLine(point - Vector3.UnitZ * 0.09f, point + Vector3.UnitZ * 0.09f, Color.Orange);
        }
    }

    // The entities of the elements are named by the director: "Effect '<effect name>' element <index>".
    private Entity FindElementEntity(VisualEffectAsset effect, int index)
    {
        string name = $"Effect '{effect.Name}' element {index}";
        for (int entityIndex = 0; entityIndex < _world!.Entities.Count; entityIndex++)
        {
            // StopEffects destroys the entities of the previous play, which stay in the world until its next update.
            if (_world.Entities[entityIndex].Name == name && !_world.Entities[entityIndex].ToBeRemoved)
            {
                return _world.Entities[entityIndex];
            }
        }

        return null;
    }

    private void LogStep()
    {
        var line = new StringBuilder(160);
        line.Append("step ").Append(_playStep).Append(": ");

        Vector3 child = _child.Position;
        line.Append("opacity parent/child ").Append(F(_character.Opacity)).Append('/').Append(F(_child.Opacity));
        line.Append(" | child (").Append(F(child.X)).Append(", ").Append(F(child.Y)).Append(')');
        if (IsAlive(_markerEntity))
        {
            Vector3 marker = _markerEntity.RootComponent.Position;
            line.Append(" marker (").Append(F(marker.X)).Append(", ").Append(F(marker.Y)).Append(')');
        }

        AppendMesh(line, " | glow", _glowEntity);
        AppendMesh(line, " | block", _blockEntity);
        AppendImpact(line);
        AppendSparks(line);

        string text = line.ToString();
        Logs.WriteInfo($"[EffectAssetDemo] {text}");
        _trace.Add(text);
        while (_trace.Count > TraceLineCount)
        {
            _trace.RemoveAt(0);
        }
    }

    private static void AppendMesh(StringBuilder line, string label, Entity entity)
    {
        line.Append(label);
        if (!IsAlive(entity) || entity.RootComponent is not StaticModelComponent model || model.EffectDraw == null)
        {
            line.Append(" -");
            return;
        }

        line.Append(" scale ").Append(F(model.LocalScale.X)).Append(" opacity ").Append(F(model.EffectDraw.Opacity));
    }

    private void AppendImpact(StringBuilder line)
    {
        line.Append(" | impact");
        if (!IsAlive(_impactEntity) || _impactEntity.RootComponent is not ParticleSystemComponent particles || particles.RuntimeInstance == null)
        {
            line.Append(" -");
            return;
        }

        ParticleEmitterRuntime emitter = particles.RuntimeInstance.Emitters[0];
        if (emitter.AliveCount == 0)
        {
            line.Append(" none");
            return;
        }

        line.Append(" image ").Append(emitter.GetParticle(emitter.AliveParticleIndices[0]).FlipbookFrame);
    }

    private void AppendSparks(StringBuilder line)
    {
        line.Append(" | sparks");
        if (!IsAlive(_sparksEntity) || _sparksEntity.RootComponent is not ParticleSystemComponent particles || particles.RuntimeInstance == null)
        {
            line.Append(" -");
            RecordSparks(0, Vector3.Zero);
            return;
        }

        ParticleEmitterRuntime emitter = particles.RuntimeInstance.Emitters[0];
        Vector3 sum = Vector3.Zero;
        int flips = 0;
        for (int index = 0; index < emitter.AliveCount; index++)
        {
            ref Particle particle = ref emitter.GetParticle(emitter.AliveParticleIndices[index]);
            sum += particle.Position - ImpactPosition;
            if (particle.FlipX || particle.FlipY)
            {
                flips++;
            }
        }

        line.Append(' ').Append(emitter.AliveCount).Append(" alive, ").Append(flips).Append(" flipped, sum (")
            .Append(F(sum.X)).Append(", ").Append(F(sum.Y)).Append(", ").Append(F(sum.Z)).Append(')');
        RecordSparks(emitter.AliveCount, sum);
    }

    // The sum of the positions of the sparks, relative to the impact, at each step: the first play records it, the next ones compare.
    private void RecordSparks(int alive, Vector3 sum)
    {
        var signature = new Vector3(alive, sum.X + sum.Y, sum.Z);
        if (_playCount == 1)
        {
            if (_playStep == _firstPlaySparks.Count)
            {
                _firstPlaySparks.Add(signature);
            }

            return;
        }

        if (_playStep >= _firstPlaySparks.Count || Vector3.DistanceSquared(_firstPlaySparks[_playStep], signature) > 1e-8f)
        {
            _sparksSame = false;
        }
    }

    private static bool IsAlive(Entity entity) => entity != null && !entity.ToBeRemoved && entity.World != null;

    private static string F(float value) => value.ToString("0.000", CultureInfo.InvariantCulture);
}
