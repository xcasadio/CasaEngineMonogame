using System.Globalization;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// The debug drawings the engine already had, gathered as tools: physics shapes, spatial index, camera occluders, skeletons
/// and navigation paths. What a tool changed is given back when it is turned off, when the tools are turned off and at the
/// end of a session.
/// </summary>
internal sealed class EngineDrawTools
{
    private const string Category = "Drawing";

    private static readonly string[] PhysicsModeNames = ["Volumes", "Volumes and contacts", "Boxes"];

    private static readonly PhysicsDebugDrawModes[] PhysicsModes =
        [PhysicsDebugDrawModes.DrawWireframe, PhysicsDebugDrawModes.MaxDebugDrawMode, PhysicsDebugDrawModes.DrawAabb];

    private readonly CasaEngineGame _game;
    private readonly WorldSwitch _spatialIndex = new(
        world => world.DisplaySpacePartitioning, (world, value) => world.DisplaySpacePartitioning = value);
    private readonly WorldSwitch _occluders = new(
        world => world.DisplayCameraOccluders, (world, value) => world.DisplayCameraOccluders = value);

    // What the physics mode was before the tool changed it; null when it did not.
    private PhysicsDebugDrawModes? _physicsModeBefore;
    private NavigationDebugDraw3D _navigation;
    private bool _skeletons;
    private bool _paths;

    public EngineDrawTools(CasaEngineGame game)
    {
        _game = game;
    }

    public void Register(DebugToolRegistry registry)
    {
        registry.Register(new DebugChoice(
            "physics.debug_mode", "Physics drawing", "Physics", "What the physics volumes are drawn as.", PhysicsModeNames,
            () => Math.Max(0, Array.IndexOf(PhysicsModes, _game.PhysicsDebugViewRendererComponent?.DebugMode ?? default)),
            SetPhysicsMode)
        {
            Unavailable = () => _game.PhysicsDebugViewRendererComponent == null ? "The game is not initialized." : null,
        });

        Switch(registry, "draw.spatial_index", "Spatial index", "Draws the box the spatial index keeps for each entity.",
            _spatialIndex);
        Switch(registry, "draw.camera_occluders", "Camera occluders", "Draws what the camera occlusion tests.", _occluders);

        registry.Register(new DebugToggle(
            "draw.skeletons", "Skeletons", Category, "Draws the bones of the visible skinned meshes.",
            () => _skeletons, value => _skeletons = value));

        registry.Register(new DebugToggle(
            "draw.navigation", "Navigation paths", Category, "Draws the path each navigation agent follows.",
            () => _paths, value => _paths = value));

        registry.Register(new DebugReadout(
            "draw.lost_lines", "Lost lines", Category, "The debug lines the last frame could not draw.",
            () => (_game.Line3dRendererComponent?.LastFrameDroppedLineCount ?? 0).ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>Gives back what the tools changed and draws nothing more.</summary>
    public void Reset()
    {
        if (_physicsModeBefore is { } mode && _game.PhysicsDebugViewRendererComponent is { } view)
        {
            view.DebugMode = mode;
        }

        _physicsModeBefore = null;
        _spatialIndex.Release();
        _occluders.Release();
        _skeletons = false;
        _paths = false;
    }

    /// <summary>Once per frame: puts the world settings asked for on a world loaded since. Allocates nothing.</summary>
    public void Update()
    {
        var world = _game.GameManager?.CurrentWorld;
        _spatialIndex.Follow(world);
        _occluders.Follow(world);
    }

    /// <summary>The lines of the skeletons and of the paths of one view. Nothing is walked while both are off.</summary>
    public void RenderForView(RenderView view)
    {
        if ((!_skeletons && !_paths) || view.World is not { } world || _game.Line3dRendererComponent is not { } lines)
        {
            return;
        }

        if (_paths)
        {
            _navigation ??= new NavigationDebugDraw3D(lines, Application.Components.Line3dRendererComponent.MaximumLinesPerView);
            _navigation.ResetFrameBudget();
        }

        for (int i = 0; i < world.Entities.Count; i++)
        {
            Draw(world.Entities[i]);
        }
    }

    private void Draw(Entity entity)
    {
        var components = entity.ComponentList;
        for (int i = 0; i < components.Count; i++)
        {
            Draw(entity, components[i]);
        }

        if (_skeletons && entity.RootComponent is { } root)
        {
            DrawSkeletons(entity, root);
        }

        var children = entity.ChildList;
        for (int i = 0; i < children.Count; i++)
        {
            Draw(children[i]);
        }
    }

    private void Draw(Entity entity, EntityComponent component)
    {
        if (_paths && component is NavigationAgentComponent { CurrentPath: { } path })
        {
            _navigation.DrawPath(path, Color.Cyan);
        }
    }

    // The skinned meshes of an entity are in the tree of its scene components.
    private void DrawSkeletons(Entity entity, SceneComponent component)
    {
        if (component is SkinnedMeshComponent { CurrentModelPose: { } pose } mesh
            && entity.IsDrawnVisibleInHierarchy && !entity.IsGroupDrawnHidden)
        {
            SkeletonDebugVisualizer.Draw(
                _game.Line3dRendererComponent, pose, mesh.WorldMatrixWithScale, SkeletonDebugDrawOptions.Default with { ThroughWalls = true });
        }

        for (int i = 0; i < component.Children.Count; i++)
        {
            DrawSkeletons(entity, component.Children[i]);
        }
    }

    private void SetPhysicsMode(int choice)
    {
        if (_game.PhysicsDebugViewRendererComponent is not { } view)
        {
            return;
        }

        var before = _physicsModeBefore ?? view.DebugMode;
        view.DebugMode = PhysicsModes[choice];
        _physicsModeBefore = view.DebugMode == before ? null : before;
    }

    private void Switch(DebugToolRegistry registry, string id, string title, string help, WorldSwitch setting)
        => registry.Register(new DebugToggle(
            id, title, Category, help,
            () => _game.GameManager?.CurrentWorld is { } world && setting.Read(world),
            value => setting.Write(_game.GameManager?.CurrentWorld, value))
        {
            Unavailable = () => _game.GameManager?.CurrentWorld == null ? "No world is loaded." : null,
        });

    // A setting of the world the game may also write: the value asked for follows the worlds, and each world gets its own
    // value back.
    private sealed class WorldSwitch
    {
        private readonly Func<GameWorld, bool> _read;
        private readonly Action<GameWorld, bool> _write;
        private GameWorld _world;
        private bool? _asked;
        private bool _before;

        public WorldSwitch(Func<GameWorld, bool> read, Action<GameWorld, bool> write)
        {
            _read = read;
            _write = write;
        }

        public bool Read(GameWorld world) => _read(world);

        public void Write(GameWorld world, bool value)
        {
            if (world == null)
            {
                return;
            }

            Follow(world);
            bool before = _asked == null ? _read(world) : _before;
            _write(world, value);
            if (value == before)
            {
                _asked = null;
                _world = null;
            }
            else
            {
                _asked = value;
                _world = world;
                _before = before;
            }
        }

        public void Follow(GameWorld world)
        {
            if (_asked is not { } asked || ReferenceEquals(world, _world) || world == null)
            {
                return;
            }

            _write(_world, _before);
            _world = world;
            _before = _read(world);
            _write(world, asked);
        }

        public void Release()
        {
            if (_asked != null)
            {
                _write(_world, _before);
            }

            _asked = null;
            _world = null;
        }
    }
}
