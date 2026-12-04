using System.ComponentModel;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Core.Serialization;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Installs a <see cref="WalkMeshAsset"/> in its world (ADR-0267): when the entity enters the world, the component builds a
/// <see cref="WalkMeshCollisionField"/> from the asset and sets it as <see cref="GameWorld.CollisionField"/>, and it loads the
/// segments and the points of the asset into <see cref="GameWorld.SegmentTriggers"/>, each segment with its own <c>active</c> flag.
/// When the entity leaves the world, and when the world is cleared, the component removes what it installed, and only that:
/// the field only if it is still the world's field, each segment and point only if it is still the one it loaded.
/// <para/>
/// A world has one collision field. If the world already has one, set by code or by another walk mesh component, or if a
/// segment or point id of the asset is already used in the world, the component reports it with its context (the world logs it
/// and does not add the entity) and replaces nothing.
/// <para/>
/// JSON: <c>walk_mesh</c>, the name or the id of a catalogued <c>walkmesh</c> asset, resolved by
/// <see cref="InitializeWithWorld"/>. The debug view of the physics draws the triangles, the walls, the locked triangles and
/// the segments.
/// </summary>
[DisplayName("Walk Mesh")]
public class WalkMeshComponent : EntityComponent, IDisposable, IEntityExtentSource
{
    private static readonly string WalkMeshAssetType = Constants.FileNameExtensions.WalkMesh.TrimStart('.');

    private AssetHandle<WalkMeshAsset> _assetHandle;
    private WalkMeshAsset _asset;
    private WalkMeshCollisionField _field;
    private GameWorld _world;
    private SegmentTrigger[] _segments = [];
    private WalkMeshPoint[] _points = [];
    private BoundingBox _renderExtent;
    private bool _hasRenderExtent;

    /// <summary>Name or id of the catalogued <c>walkmesh</c> asset. Resolved by <see cref="InitializeWithWorld"/>.</summary>
    [SerializedProperty("walk_mesh")]
    public string WalkMesh { get; set; } = string.Empty;

    /// <summary>The field this component installed in its world, or null when it is not installed.</summary>
    public WalkMeshCollisionField Field => _field;

    /// <summary>The loaded asset, or null when the component is not initialized in a world.</summary>
    public WalkMeshAsset Asset => _asset;

    /// <summary>
    /// The box of the vertices of the walk mesh in render space (ADR-0274), computed once when the component is installed: false
    /// when it is not installed. The entity counts it in its bounds, so the editor frames and picks the walk mesh where it is.
    /// </summary>
    public bool TryGetRenderExtent(out BoundingBox extent)
    {
        extent = _renderExtent;
        return _hasRenderExtent;
    }

    public WalkMeshComponent()
    {
    }

    public WalkMeshComponent(WalkMeshComponent other) : base(other)
    {
        WalkMesh = other.WalkMesh;
    }

    public override WalkMeshComponent Clone()
    {
        return new WalkMeshComponent(this);
    }

    /// <exception cref="InvalidDataException">The asset is not named, not catalogued, not a walk mesh, or cannot be loaded.</exception>
    /// <exception cref="InvalidOperationException">The world already has a collision field, or uses an id of the asset.</exception>
    public override void InitializeWithWorld(GameWorld world)
    {
        base.InitializeWithWorld(world);

        Release();
        AcquireAsset(world.Game.AssetContentManager);
        try
        {
            Install(world);
        }
        catch
        {
            Release();
            throw;
        }
    }

    public override void Detach()
    {
        Release();
        base.Detach();
    }

    /// <summary>Removes what the component installed and releases the asset. Safe to call more than once.</summary>
    public void Dispose()
    {
        Release();
    }

    private void Install(GameWorld world)
    {
        var existing = world.CollisionField;
        if (existing != null)
        {
            throw CreateFailure(
                $"world '{world.Name}' already has a collision field ({existing.GetType().Name}), set by code or by another walk mesh component; a world has one collision field and nothing was replaced.");
        }

        var segmentTriggers = world.SegmentTriggers;
        var segments = _asset.Segments;
        for (var i = 0; i < segments.Length; i++)
        {
            if (segmentTriggers.ContainsSegment(segments[i].Id))
            {
                throw CreateFailure($"world '{world.Name}' already has a segment {segments[i].Id}, which the walk mesh also declares.");
            }
        }

        var points = _asset.Points;
        for (var i = 0; i < points.Length; i++)
        {
            if (segmentTriggers.ContainsPoint(points[i].Id))
            {
                throw CreateFailure($"world '{world.Name}' already has a point {points[i].Id}, which the walk mesh also declares.");
            }
        }

        _field = new WalkMeshCollisionField(_asset);
        _world = world;
        world.CollisionField = _field;

        _segments = new SegmentTrigger[segments.Length];
        for (var i = 0; i < segments.Length; i++)
        {
            _segments[i] = segmentTriggers.Add(segments[i]);
        }

        _points = new WalkMeshPoint[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            _points[i] = points[i];
            segmentTriggers.AddPoint(points[i]);
        }

        ComputeRenderExtent(world);
        Owner?.RootComponent?.MarkBoundingBoxDirty();
    }

    /// <summary>
    /// The box of the vertices, whose eight corners go through the render position of the space policy of the world, as the
    /// render projection does for the root of an entity: the policy maps a position linearly, so the box of the corners holds
    /// every mapped vertex.
    /// </summary>
    private void ComputeRenderExtent(GameWorld world)
    {
        var vertices = _asset.Vertices;
        if (vertices.Length == 0)
        {
            return;
        }

        var min = vertices[0];
        var max = vertices[0];
        for (var i = 1; i < vertices.Length; i++)
        {
            min = Vector3.Min(min, vertices[i]);
            max = Vector3.Max(max, vertices[i]);
        }

        var policy = world.PhysicsWorld?.SpacePolicy ?? PhysicsSystemComponent.ResolveSpacePolicy(world);
        var simulationBox = new BoundingBox(min, max);
        var extent = BoundingBoxHelper.Create();
        for (uint corner = 0; corner < 8; corner++)
        {
            extent.ExpandBy(policy.DeriveRenderPosition(simulationBox.Corner(corner)));
        }

        _renderExtent = extent;
        _hasRenderExtent = true;
    }

    private void Uninstall()
    {
        var world = _world;
        if (world != null)
        {
            if (ReferenceEquals(world.CollisionField, _field))
            {
                world.CollisionField = null;
            }

            var segmentTriggers = world.SegmentTriggers;
            for (var i = 0; i < _segments.Length; i++)
            {
                if (segmentTriggers.TryGetSegment(_segments[i].Id, out var current) && ReferenceEquals(current, _segments[i]))
                {
                    segmentTriggers.Remove(_segments[i].Id);
                }
            }

            for (var i = 0; i < _points.Length; i++)
            {
                if (segmentTriggers.TryGetPoint(_points[i].Id, out var current) && ReferenceEquals(current, _points[i]))
                {
                    segmentTriggers.RemovePoint(_points[i].Id);
                }
            }
        }

        var hadExtent = _hasRenderExtent;
        _world = null;
        _field = null;
        _segments = [];
        _points = [];
        _renderExtent = default;
        _hasRenderExtent = false;

        if (hadExtent)
        {
            Owner?.RootComponent?.MarkBoundingBoxDirty();
        }
    }

    /// <summary>
    /// Acquires the asset. On a failure nothing stays held and an <see cref="InvalidDataException"/> naming the component, the
    /// field and the value is thrown, as the camera track component does.
    /// </summary>
    private void AcquireAsset(AssetContentManager assetContentManager)
    {
        if (string.IsNullOrEmpty(WalkMesh))
        {
            throw CreateInvalidData("no walk mesh is named.", null);
        }

        var assetInfo = Guid.TryParse(WalkMesh, out var assetId) ? AssetCatalog.Get(assetId) : AssetCatalog.Get(WalkMesh);
        if (assetInfo == null)
        {
            throw CreateInvalidData("it is not in the asset catalog.", null);
        }

        if (!string.Equals(assetInfo.AssetType, WalkMeshAssetType, StringComparison.OrdinalIgnoreCase))
        {
            throw CreateInvalidData($"asset '{assetInfo.Name}' ({assetInfo.Id}) is a '{assetInfo.AssetType}' asset, not a walk mesh.", null);
        }

        try
        {
            _assetHandle = assetContentManager.Acquire<WalkMeshAsset>(assetInfo.Id);
        }
        catch (Exception exception)
        {
            throw CreateInvalidData($"the asset '{assetInfo.Name}' ({assetInfo.Id}) cannot be loaded: {exception.Message}", exception);
        }

        _asset = _assetHandle.Asset;
    }

    private InvalidDataException CreateInvalidData(string reason, Exception innerException)
    {
        return new InvalidDataException(
            $"{nameof(WalkMeshComponent)} '{Name}' of entity '{Owner?.Name}': invalid 'walk_mesh' '{WalkMesh}': {reason}", innerException);
    }

    private InvalidOperationException CreateFailure(string reason)
    {
        return new InvalidOperationException(
            $"{nameof(WalkMeshComponent)} '{Name}' of entity '{Owner?.Name}', walk mesh '{WalkMesh}': {reason}");
    }

    private void Release()
    {
        Uninstall();
        _asset = null;
        _assetHandle?.Dispose();
        _assetHandle = null;
    }
}
