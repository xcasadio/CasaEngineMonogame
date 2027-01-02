using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Engine.Physics;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Streaming;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scripting;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The debug tools of the engine on a scene where everything moves: falling bodies, an animated character, particles, a script
/// and coroutines that count, an interface, music and a fade. Pause, step, slow motion and the free camera are reached with the
/// in-game menu (F10); pausing freezes all of it at once. It also has what each rendering tool acts on: cut-out leaves,
/// see-through panes, a glowing block, bloom, ambient occlusion and fog. A walker follows a path, a character jumps and a
/// script draws shapes, for the inspection tools. The demo adds tools of its own
/// (<see cref="DebugToolsDemoTools"/>) and removes them when it is left.
/// </summary>
public sealed class DebugToolsDemo : Demo
{
    private const int BoxCount = 20;
    private const float DropSeconds = 0.35f;
    private const float MusicSeconds = 6f;
    private const float FadeSeconds = 2f;

    private static readonly Guid MusicAssetId = new("7c9e5d31-4b62-4a08-8e17-2f6ba0c4d5e9");
    private static readonly Vector3 CharacterPosition = new(-5f, 0f, 0f);
    private static readonly Vector3 WalkStart = new(-6.5f, 0.5f, 5.5f);
    private static readonly Vector3 WalkEnd = new(1.5f, 0.5f, 5.5f);
    private const float JumperHalfHeight = 0.9f;

    private readonly StaticModelComponent[] _boxes = new StaticModelComponent[BoxCount];
    private readonly CollisionComponent[] _bodies = new CollisionComponent[BoxCount];
    private readonly DebugToolsDemoTools _tools;
    private CasaEngineGame? _game;
    private SpinningScript? _script;
    private SkinnedMeshComponent? _character;
    private ParticleSystemComponent? _sparks;
    private Texture2D? _leaves;
    private NavigationAgentComponent? _walker;
    private CharacterControllerComponent? _jumper;
    private DebugToolsDemoHudScreen? _hud;
    private AssetHandle<SoundAsset>? _musicHandle;
    private MusicTrackHandle _musicTrack = MusicTrackHandle.None;
    private int _nextBox;
    private int _ticks;
    private bool _wereToolsEnabled;
    private float _spin = 0.5f;
    private float _loadMilliseconds;

    public DebugToolsDemo()
    {
        _tools = new DebugToolsDemoTools(DropBoxes, () => _spin, value => _spin = value,
            () => _loadMilliseconds, value => _loadMilliseconds = value);
    }

    public override string Title => "Debug tools demo";

    public override string Description =>
        "Everything moves here: falling boxes, an animated character, particles, a script and a coroutine that count, an " +
        "interface, music and a fade. Open the debug tools with F10: pause and everything freezes, step one frame, slow " +
        "the game down, or look around with the free camera.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        new("F10", "open the debug tools: pause, step, slow motion, free camera"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Pause (time.pause): the boxes, the character, the particles, the counters, the fade and the music all stop.",
        "Step (time.step) runs one frame; the speed (time.speed) slows everything but the sound.",
        "The free camera (camera.free) looks around, paused or not, without the game noticing.",
        "Measure the frames (perf.measure, perf.overlay), raise demo.load_ms and read the hitches and the steps.",
        "Turn on errors.pause and run demo.error: the game stops on the error, once until errors.clear.",
        "The walker, the jumper and the script's shapes are for draw.navigation, the Entities tab and inspect.overlay.",
        "Cut the effects (render.fog, render.bloom, render.ssao) or hide a family (render.transparent).",
        "Change render.view: wireframe, unlit, normals, depth, overdraw, lighting only or no texture; the leaves keep their holes.",
        "The Demo tools are added by the demo itself and leave with it.",
        "Leaving the demo gives back the time, the camera and the physics volumes as they were.",
    };

    public override string DocumentationPath => "docs/engine/debug-tools.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _nextBox = 0;
        _ticks = 0;
        World world = game.GameManager.CurrentWorld;

        _wereToolsEnabled = game.DebugTools.IsEnabled;
        game.DebugTools.IsEnabled = true;
        _tools.Add(game.DebugTools);

        CreateGround(game, world);
        CreateBoxes(game, world);
        CreateCharacter(game, world);
        CreateScriptedCube(game, world);
        CreateParticles(world);
        CreateLeaves(game, world);
        CreatePanes(game, world);
        CreateGlowingBlock(game, world);
        CreateWalker(game, world);
        CreateJumper(game, world);
        SetEnvironment(world);
    }

    public override CameraComponent CreateCamera(CasaEngineGame game)
    {
        var camera = new PerspectiveCameraComponent();
        var entity = new Entity { Name = "debug tools demo camera", RootComponent = camera };
        entity.Initialize();
        game.GameManager.CurrentWorld.AddEntity(entity);
        return camera;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        camera.SetPositionAndTarget(new Vector3(0f, 6f, 15f), new Vector3(0f, 2.5f, 0f));

        // Called once the world and its views exist: the interface, the music and the coroutines start here.
        var game = _game!;
        _hud = new DebugToolsDemoHudScreen();
        game.GameManager.ViewManager.GetActiveUIView()?.PushScreen(_hud);

        _musicHandle = game.AssetContentManager.Acquire<SoundAsset>(MusicAssetId);
        PlayMusic();

        var coroutines = game.GameManager.CurrentWorld.CoroutineManager;
        coroutines.StartCoroutine(Count(), this, "DebugToolsDemo.Count");
        coroutines.StartCoroutine(Drop(), this, "DebugToolsDemo.Drop");
        coroutines.StartCoroutine(FadeAndAnimate(), this, "DebugToolsDemo.Fade");
        coroutines.StartCoroutine(Patrol(), this, "DebugToolsDemo.Patrol");
        coroutines.StartCoroutine(Jump(), this, "DebugToolsDemo.Jump");
    }

    // Not called while the simulation is halted (DemosGame), so the panel keeps what it showed.
    public override void Update(GameTime gameTime)
    {
        if (_script != null)
        {
            _hud?.Show(_script.Frames, _script.Seconds, _ticks);
        }
    }

    public override void Clean()
    {
        if (_game is { } game)
        {
            _tools.Remove(game.DebugTools);
            game.DebugTools.IsEnabled = _wereToolsEnabled;
            game.ScreenEffectComponent?.Service.Clear();
            game.AudioSystemComponent?.Service.Music.Stop(_musicTrack);
        }

        _loadMilliseconds = 0f;
        _musicTrack = MusicTrackHandle.None;
        _musicHandle?.Dispose();
        _musicHandle = null;
        _leaves?.Dispose();
        _leaves = null;
        _hud = null;
        _script = null;
        _character = null;
        _sparks = null;
        _walker = null;
        _jumper = null;
        _game = null;
        Array.Clear(_boxes);
        Array.Clear(_bodies);
    }

    private void PlayMusic()
    {
        var service = _game?.AudioSystemComponent?.Service;
        if (service != null && _musicHandle?.Asset is { } music)
        {
            _musicTrack = service.Music.Play(music, FadeSeconds, _game!.GameManager.CurrentWorld);
        }
    }

    private IEnumerator Count()
    {
        while (true)
        {
            yield return new WaitForSeconds(0.1f);
            _ticks++;
        }
    }

    private IEnumerator Drop()
    {
        int drops = 0;
        while (true)
        {
            yield return new WaitForSeconds(DropSeconds);
            DropBoxes(1);
            // The sparks are a one-shot effect: fired again every few boxes.
            if (++drops % 4 == 0)
            {
                _sparks?.Restart(clearParticles: true);
            }
        }
    }

    // The fade: the music goes out and a dark veil comes, then both come back; the character changes clip.
    private IEnumerator FadeAndAnimate()
    {
        int clip = 0;
        while (true)
        {
            yield return new WaitForSeconds(MusicSeconds);
            _game?.AudioSystemComponent?.Service.Music.Stop(_musicTrack, FadeSeconds);
            Veil(0, 150);
            if (_character is { AnimationClips.Count: > 1 })
            {
                clip = (clip + 1) % _character.AnimationClips.Count;
                _character.CrossFadeToAnimation(clip, 0.35f);
            }

            yield return new WaitForSeconds(FadeSeconds);
            PlayMusic();
            Veil(150, 0);
        }
    }

    private void Veil(byte from, byte to)
        => _game?.ScreenEffectComponent?.Service.StartFade(0, 0, 30, from, 0, 0, 30, to, FadeSeconds, SpriteBlendMode.AlphaBlend);

    // From one end of its lane to the other, forever: the path drawn is the one it follows.
    private IEnumerator Patrol()
    {
        bool toTheEnd = true;
        while (true)
        {
            _walker?.MoveTo(toTheEnd ? WalkEnd : WalkStart);
            toTheEnd = !toTheEnd;
            yield return new WaitForSeconds(4f);
        }
    }

    private IEnumerator Jump()
    {
        while (true)
        {
            yield return new WaitForSeconds(2f);
            _jumper?.RequestJump();
        }
    }

    private void CreateWalker(CasaEngineGame game, World world)
    {
        // A grid of one lane, in the XZ plane, under the walker.
        var grid = new NavigationGrid2D(10, 1, 1f, new Vector3(-7f, 0.5f, 5f));
        for (int x = 0; x < grid.Width; x++)
        {
            grid.SetCell(x, 0, new NavigationGridCell(true, 1f, NavigationLayerMask.Ground));
        }

        var entity = CreateCharacterBody(game, world, "walker", WalkStart, new Vector3(0.8f, 1f, 0.8f), new Color(190, 86, 74));
        _walker = new NavigationAgentComponent
        {
            NavigationMap = grid,
            Query = new NavigationQuery { LayerMask = NavigationLayerMask.Ground },
            StoppingDistance = 0.12f,
        };
        entity.AddComponent(_walker);
        entity.AddComponent(new CharacterControllerNavigationDriverComponent());
        entity.AddComponent(new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings
            {
                MaxHorizontalSpeed = 2.5f,
                Radius = 0.4f,
                Height = 1f,
                Acceleration = 18f,
                Deceleration = 24f,
            },
        });
        world.AddEntity(entity);
    }

    private void CreateJumper(CasaEngineGame game, World world)
    {
        var entity = CreateCharacterBody(game, world, "jumper", new Vector3(-2.5f, JumperHalfHeight, -2f),
            new Vector3(0.8f, 1.8f, 0.8f), new Color(210, 182, 74));
        _jumper = new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings { Radius = 0.4f, Height = 1.8f },
        };
        entity.AddComponent(_jumper);
        world.AddEntity(entity);
    }

    // The character controller moves the root; the mesh is a child and follows.
    private static Entity CreateCharacterBody(
        CasaEngineGame game, World world, string name, Vector3 position, Vector3 size, Color color)
    {
        var mesh = new StaticModelComponent
        {
            StaticModel = CreateModel(game, new BoxPrimitive(size.X, size.Y, size.Z), new LitDiffuseMaterial { DiffuseColor = color }),
        };
        var root = new CharacterRootComponent { Position = position };
        root.AddChildComponent(mesh);
        // The character controller sweeps the shape of this body; it is what stands on the ground.
        var body = new CollisionComponent();
        body.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        body.PhysicsDefinition.ProfileName = CollisionProfileNames.Pawn;
        body.Fixtures.Add(new ColliderFixture(new Box { Size = size }));
        root.AddChildComponent(body);
        return new Entity { Name = name, RootComponent = root };
    }

    // The boxes are made once and dropped again in turn.
    private void DropBoxes(int count)
    {
        for (int i = 0; i < count; i++)
        {
            int index = _nextBox;
            _nextBox = (_nextBox + 1) % BoxCount;
            if (_boxes[index] is not { } box || _bodies[index] is not { } body)
            {
                return;
            }

            box.Position = new Vector3(0.8f + ((index * 7) % 5 - 2) * 0.55f, 8f, 2.5f + ((index * 3) % 3 - 1) * 0.55f);
            body.SyncTransformFromScene();
            body.Velocity = Vector3.Zero;
        }
    }

    private static void CreateGround(CasaEngineGame game, World world)
    {
        var mesh = new StaticModelComponent();
        var entity = new Entity { Name = "ground", RootComponent = mesh };
        mesh.StaticModel = CreateModel(game, new BoxPrimitive(20f, 1f, 14f), new LitDiffuseMaterial
        {
            BasColor = game.AssetContentManager.LoadFromFile<Texture2D>("checkboard.png"),
            DiffuseColor = Color.White,
        });
        mesh.LocalPosition = new Vector3(0f, -0.5f, 0f);

        var body = new CollisionComponent();
        body.Fixtures.Add(new ColliderFixture(new Box()));
        entity.AddComponent(body);
        body.PhysicsDefinition.PhysicsType = PhysicsType.Static;
        body.PhysicsDefinition.Mass = 0f;
        body.LocalScale = new Vector3(20f, 1f, 14f);
        body.LocalPosition = new Vector3(0f, -0.5f, 0f);
        world.AddEntity(entity);
    }

    private void CreateBoxes(CasaEngineGame game, World world)
    {
        StaticModel model = CreateModel(game, new BoxPrimitive(), new LitDiffuseMaterial
        {
            BasColor = game.AssetContentManager.LoadFromFile<Texture2D>("paper_box_texture.jpg"),
            DiffuseColor = Color.White,
        });

        for (int i = 0; i < BoxCount; i++)
        {
            var mesh = new StaticModelComponent { StaticModel = model };
            var entity = new Entity { Name = $"box {i}", RootComponent = mesh };
            // A column above the ground, so that they rain from the start.
            mesh.Position = new Vector3(0.8f + ((i * 7) % 5 - 2) * 0.55f, 1f + i * 0.7f, 2.5f + ((i * 3) % 3 - 1) * 0.55f);

            var body = new CollisionComponent();
            body.Fixtures.Add(new ColliderFixture(new Box()));
            mesh.AddChildComponent(body);
            body.PhysicsDefinition.PhysicsType = PhysicsType.Dynamic;
            body.PhysicsDefinition.Mass = 1f;

            _boxes[i] = mesh;
            _bodies[i] = body;
            world.AddEntity(entity);
        }
    }

    private void CreateCharacter(CasaEngineGame game, World world)
    {
        var skinnedMesh = game.AssetContentManager.LoadFromFile<SkinnedMesh>("SkinnedMesh\\kid_idle.model");
        skinnedMesh.Initialize(game.AssetContentManager);

        _character = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh };
        var entity = new Entity { Name = "kid", RootComponent = _character };
        _character.LocalScale = new Vector3(0.055f);
        _character.LocalPosition = CharacterPosition;
        _character.PlayAnimation(0);
        world.AddEntity(entity);
    }

    private void CreateScriptedCube(CasaEngineGame game, World world)
    {
        var mesh = new StaticModelComponent
        {
            StaticModel = CreateModel(game, new BoxPrimitive(1.6f, 1.6f, 1.6f), new LitDiffuseMaterial { DiffuseColor = new Color(70, 130, 230) }),
        };
        var entity = new Entity { Name = "scripted cube", RootComponent = mesh };
        mesh.LocalPosition = new Vector3(4.5f, 4.5f, 0f);
        // An entity whose root is a static model is not updated by default; its script needs it to be.
        entity.Policies.PolicySourceMode = EntityPolicySourceMode.Explicit;
        entity.Policies.TickPolicy = TickPolicy.EveryFrame;
        _script = new SpinningScript(() => _spin, () => _loadMilliseconds, game.DebugDraw);
        entity.SetGameplayProxy(_script);
        world.AddEntity(entity);
    }

    private void CreateParticles(World world)
    {
        // The effects of the particle demo, drawn larger to be seen from this camera.
        AddEffect(world, "fire", new Vector3(-2.6f, 0.1f, 4f), Enlarge(ParticleSystemDemo.CreateFireLoop(), 3f));
        _sparks = AddEffect(world, "sparks", new Vector3(2.3f, 1.5f, 1f), Enlarge(ParticleSystemDemo.CreateSparkBurst(), 3f));
    }

    // Leaves cut out of a texture made here: what has no leaf is not drawn, in any view.
    private void CreateLeaves(CasaEngineGame game, World world)
    {
        const int Side = 128;
        var texels = new Color[Side * Side];
        var random = new Random(7);
        for (int leaf = 0; leaf < 90; leaf++)
        {
            int centerX = random.Next(8, Side - 8);
            int centerY = random.Next(8, Side - 8);
            var green = new Color(30 + random.Next(50), 110 + random.Next(100), 25 + random.Next(40));
            for (int y = -7; y <= 7; y++)
            {
                for (int x = -7; x <= 7; x++)
                {
                    if (x * x + y * y * 3 <= 49)
                    {
                        texels[(centerY + y) * Side + centerX + x] = green;
                    }
                }
            }
        }

        _leaves = new Texture2D(game.GraphicsDevice, Side, Side, true, SurfaceFormat.Color);
        MipmapChain.UploadChain(_leaves, texels);
        StaticModel model = CreateModel(game, new BoxPrimitive(3f, 3f, 0.05f), new LitDiffuseMaterial
        {
            BasColor = _leaves,
            DiffuseColor = Color.White,
            AmbientColor = new Vector3(0.4f),
            Queue = RenderQueue.AlphaTest,
            AlphaCutoff = 0.5f,
        });

        AddModel(world, "leaves", model, new Vector3(-7.5f, 1.5f, -1f));
        AddModel(world, "more leaves", model, new Vector3(-6.3f, 1.5f, -3f));

        // The same leaves blended rather than cut out, with the default blend of a transparent material: the empty texels
        // are black and clear (premultiplied), and stay empty in the lighting and no-texture views.
        AddModel(world, "blended leaves", CreateModel(game, new BoxPrimitive(3f, 3f, 0.05f), new LitDiffuseMaterial
        {
            BasColor = _leaves,
            DiffuseColor = Color.White,
            AmbientColor = new Vector3(0.4f),
            Queue = RenderQueue.Transparent,
            BlendState = BlendState.AlphaBlend,
            DepthStencilState = DepthStencilState.DepthRead,
        }), new Vector3(-6.9f, 4.4f, -1.5f));
    }

    // Two panes that overlap, one behind the other: see-through surfaces, and layers for the overdraw view.
    private static void CreatePanes(CasaEngineGame game, World world)
    {
        AddModel(world, "red pane", CreatePane(game, new Color(230, 70, 60)), new Vector3(6f, 1.6f, 2f));
        AddModel(world, "blue pane", CreatePane(game, new Color(60, 120, 230)), new Vector3(6.8f, 2f, 0.8f));
    }

    private static StaticModel CreatePane(CasaEngineGame game, Color color)
    {
        StaticModel model = StaticModel.CreateFromPrimitive(new BoxPrimitive(2.6f, 3f, 0.05f));
        model.Meshes[0].Initialize(game.GraphicsDevice);
        model.Meshes[0].Material = new UnlitTextureMaterial
        {
            Tint = color,
            Alpha = 0.4f,
            Queue = RenderQueue.Transparent,
            BlendState = BlendState.NonPremultiplied,
            DepthStencilState = DepthStencilState.DepthRead,
        };
        return model;
    }

    // Brighter than white, for the bloom to glow around.
    private static void CreateGlowingBlock(CasaEngineGame game, World world)
        => AddModel(world, "glowing block",
            CreateModel(game, new BoxPrimitive(), new LitDiffuseMaterial { EmissiveColor = new Vector3(4f, 3f, 1f) }),
            new Vector3(3f, 0.5f, -4f));

    private static void AddModel(World world, string name, StaticModel model, Vector3 position)
    {
        var mesh = new StaticModelComponent { StaticModel = model };
        var entity = new Entity { Name = name, RootComponent = mesh };
        mesh.LocalPosition = position;
        world.AddEntity(entity);
    }

    private static void SetEnvironment(World world)
    {
        WorldEnvironmentSettings environment = world.EnvironmentSettings;
        environment.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
        environment.ColorPipeline.BloomEnabled = true;
        environment.ColorPipeline.SsaoEnabled = true;
        environment.ColorPipeline.AntiAliasing = AntiAliasingMode.Fxaa;
        environment.Fog.Mode = FogMode.Linear;
        environment.Fog.Color = new Vector3(0.55f, 0.65f, 0.8f);
        environment.Fog.Start = 14f;
        environment.Fog.End = 45f;
        environment.MarkDirty();
    }

    private static ParticleEffectAsset Enlarge(ParticleEffectAsset asset, float factor)
    {
        var emitter = asset.Emitters[0];
        emitter.FindModule<ParticleModule>().Size = new Vector2Range(emitter.FindModule<ParticleModule>().Size.Min * factor, emitter.FindModule<ParticleModule>().Size.Max * factor);
        emitter.FindModule<ParticleModule>().Speed = new FloatRange(emitter.FindModule<ParticleModule>().Speed.Min * 1.5f, emitter.FindModule<ParticleModule>().Speed.Max * 1.5f);
        return asset;
    }

    private static ParticleSystemComponent AddEffect(World world, string name, Vector3 position, ParticleEffectAsset asset)
    {
        var component = new ParticleSystemComponent { PlayOnStart = true, SimulateInEditor = true };
        var entity = new Entity { Name = name, RootComponent = component };
        component.LocalPosition = position;
        component.SetParticleEffectAsset(asset);
        world.AddEntity(entity);
        return component;
    }

    private static StaticModel CreateModel(CasaEngineGame game, GeometricPrimitive primitive, LitDiffuseMaterial material)
    {
        StaticModel model = StaticModel.CreateFromPrimitive(primitive);
        model.Meshes[0].Initialize(game.GraphicsDevice);
        model.Meshes[0].Material = material;
        return model;
    }

    // A root with no mesh of its own: it only holds the place of its children.
    private sealed class CharacterRootComponent : SceneComponent
    {
        public override EntityComponent Clone() => new CharacterRootComponent();
    }

    /// <summary>A script: turns its cube, counts the frames and the time it received, draws around it and wastes the asked load.</summary>
    private sealed class SpinningScript : GameplayProxy
    {
        private readonly Func<float> _turnsPerSecond;
        private readonly Func<float> _loadMilliseconds;

        private readonly DebugDraw _draw;

        public SpinningScript(Func<float> turnsPerSecond, Func<float> loadMilliseconds, DebugDraw draw)
        {
            _draw = draw;
            _turnsPerSecond = turnsPerSecond;
            _loadMilliseconds = loadMilliseconds;
        }

        public int Frames { get; private set; }

        public float Seconds { get; private set; }

        public override void Update(float elapsedTime)
        {
            Frames++;
            Seconds += elapsedTime;
            Waste(_loadMilliseconds());
            if (Owner?.RootComponent is { } root)
            {
                root.LocalOrientation *= Quaternion.CreateFromYawPitchRoll(
                    elapsedTime * _turnsPerSecond() * MathHelper.TwoPi, elapsedTime * _turnsPerSecond() * 2f, 0f);
                Show(root.Position);
            }
        }

        public override IGameplayProxy Clone() => new SpinningScript(_turnsPerSecond, _loadMilliseconds, _draw);

        // Shapes and a text around the cube, in a category of their own: drawn each frame, gone with the next.
        private void Show(Vector3 center)
        {
            var category = new DebugDrawOptions { Category = DebugToolsDemoTools.DrawCategory };
            var box = new BoundingBox(center - new Vector3(1.2f), center + new Vector3(1.2f));
            _draw.Box(in box, Color.Yellow, in category);
            _draw.Sphere(center, 1.9f, Color.Cyan, in category);
            _draw.Text(center + new Vector3(0f, 1.9f, 0f), "script: " + Frames, Color.White, in category);
        }

        // A busy wait: the time shows in the step of the entities, whatever the machine.
        private static void Waste(float milliseconds)
        {
            var until = Stopwatch.GetTimestamp() + (long)(milliseconds * Stopwatch.Frequency / 1000f);
            while (Stopwatch.GetTimestamp() < until)
            {
                Thread.SpinWait(50);
            }
        }

        public override void InitializeWithWorld(World world)
        {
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
    }

    public override void ConfigureSceneLighting(World world) => DemoSceneLightRig.AddLegacyDirectionalRig(world);
}
