using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.Application.Components.Physics;

public class PhysicsDebugViewRendererComponent : DrawableGameComponent
{
    private PhysicsDebugDrawComponent _physicsDebugRenderer;
    private readonly Dictionary<ViewId, string> _lastPhysicsWorldNamesByViewId = [];
    private readonly Dictionary<ViewId, int> _lastPhysicsObjectCountsByViewId = [];

    /// <summary>Off by default: a game turns it on, or the <c>physics.debug_draw</c> debug tool; the editor turns it on.</summary>
    public bool DisplayPhysics { get; set; }

    /// <summary>What the volumes are drawn as; the <c>physics.debug_mode</c> debug tool sets it.</summary>
    public PhysicsDebugDrawModes DebugMode { get; set; } = PhysicsDebugDrawModes.MaxDebugDrawMode;

    public PhysicsDebugViewRendererComponent(Game game) : base(game)
    {
        game.Components.Add(this);
        UpdateOrder = (int)ComponentUpdateOrder.DebugPhysics;
        DrawOrder = (int)ComponentDrawOrder.DebugPhysics;
    }

    protected override void LoadContent()
    {
        base.LoadContent();
        var line3dRendererComponent = Game.GetGameComponent<Line3dRendererComponent>();
        _physicsDebugRenderer = new PhysicsDebugDrawComponent(line3dRendererComponent);
    }

    public void RenderForView(RenderView view)
    {
        if (!DisplayPhysics)
        {
            return;
        }

        // A view can briefly reference a world with no physics context: one that was
        // cleared (world swap, play session stop) or not loaded yet. Debug rendering
        // must never fault on that transient state.
        var physicsWorld = view.World?.PhysicsWorld;
        if (physicsWorld == null)
        {
            return;
        }

        _physicsDebugRenderer.DebugMode = DebugMode;
        _physicsDebugRenderer.DrawDebugWorld(physicsWorld);
        DrawMovementObstacleProbe(view.World, _physicsDebugRenderer);
        DrawCollisionField(view.World, _physicsDebugRenderer);
        _lastPhysicsWorldNamesByViewId[view.Id] = view.World.Name;
        _lastPhysicsObjectCountsByViewId[view.Id] = physicsWorld.CollisionObjectCount;
    }

    /// <summary>
    /// Lets the <see cref="Framework.Physics.IMovementObstacleProbe"/> installed on <paramref name="world"/> draw its
    /// obstacles (ADR-0047); does nothing when the world or the probe is null.
    /// </summary>
    internal static void DrawMovementObstacleProbe(GameWorld world, IPhysicsDebugDrawer drawer)
    {
        world?.MovementObstacleProbe?.DrawDebug(drawer);
    }

    /// <summary>
    /// Draws the <see cref="TriangleMeshCollisionField"/> installed on <paramref name="world"/>, when it has one (its edges, its
    /// inactive and locked triangles and its recent moves), the solid cylinders of the world (only with that field, the only one
    /// that uses them), the trigger segments of the world and its ground regions (whatever its collision field); does nothing
    /// when the world is null.
    /// </summary>
    internal static void DrawCollisionField(GameWorld world, IPhysicsDebugDrawer drawer)
    {
        if (world == null)
        {
            return;
        }

        if (world.CollisionField is TriangleMeshCollisionField field)
        {
            field.DrawDebug(drawer);
            world.Solids.DrawDebug(drawer, field.UpAxis);
        }

        world.SegmentTriggers.DrawDebug(drawer);
        world.GroundRegions.DrawDebug(drawer);
    }

    public bool TryGetLastRenderedPhysicsWorldName(ViewId viewId, out string worldName)
    {
        return _lastPhysicsWorldNamesByViewId.TryGetValue(viewId, out worldName);
    }

    public int GetLastRenderedPhysicsObjectCount(ViewId viewId)
    {
        if (_lastPhysicsObjectCountsByViewId.TryGetValue(viewId, out int count))
        {
            return count;
        }

        return -1;
    }

    public override void Draw(GameTime gameTime)
    {
    }
}