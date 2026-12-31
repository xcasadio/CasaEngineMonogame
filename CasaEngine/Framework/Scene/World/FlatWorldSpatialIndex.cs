using System.Numerics;
using System.Runtime.Intrinsics;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;
using Vector3 = Microsoft.Xna.Framework.Vector3;
using Plane = Microsoft.Xna.Framework.Plane;

namespace CasaEngine.Framework.Scene.World;

/// <summary>
/// The spatial index of a world as flat arrays of box centres and half sizes, tested eight at a time (ADR-0574). It has no
/// root, no depth and no setting. An entity keeps its place in the arrays, so that <see cref="Add"/>, <see cref="Move"/> and
/// <see cref="Remove"/> search nothing and two entities that stay in the index never change order. It takes finite boxes only
/// (ADR-0573), and a query rejects a box only when it is surely outside: a volume with a plane that is not a number keeps it.
/// </summary>
public sealed class FlatWorldSpatialIndex : IWorldSpatialIndex3D
{
    private const int Lanes = 8;
    private const int InitialCapacity = 64;

    private float[] _centerX = new float[InitialCapacity];
    private float[] _centerY = new float[InitialCapacity];
    private float[] _centerZ = new float[InitialCapacity];
    private float[] _halfX = new float[InitialCapacity];
    private float[] _halfY = new float[InitialCapacity];
    private float[] _halfZ = new float[InitialCapacity];
    private Entity[] _entities = new Entity[InitialCapacity];

    // Places below _used that were left by a removal; the next additions take them.
    private int[] _freeSlots = new int[InitialCapacity];
    private int _freeCount;
    private int _used;

    /// <summary>The number of entities in the index.</summary>
    public int Count => _used - _freeCount;

    public void Clear()
    {
        for (int slot = 0; slot < _used; slot++)
        {
            Entity entity = _entities[slot];
            if (entity != null)
            {
                entity.SpatialIndex = null;
                _entities[slot] = null;
            }
        }

        _used = 0;
        _freeCount = 0;
    }

    /// <summary>Stores <paramref name="entity"/> with its box.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="entity"/> is null.</exception>
    /// <exception cref="ArgumentException">A component of <paramref name="bounds"/> is not finite, or the entity is already in
    /// this index or in another one.</exception>
    public void Add(Entity entity, BoundingBox bounds)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ThrowIfNotFinite(in bounds);

        if (entity.SpatialIndex != null)
        {
            throw new ArgumentException($"Entity '{entity.Name}' is already in a spatial index.", nameof(entity));
        }

        int slot;
        if (_freeCount > 0)
        {
            slot = _freeSlots[--_freeCount];
        }
        else
        {
            if (_used == _entities.Length)
            {
                Grow();
            }

            slot = _used++;
        }

        _entities[slot] = entity;
        entity.SpatialIndex = this;
        entity.SpatialSlot = slot;
        Write(slot, in bounds);
    }

    public bool Remove(Entity entity)
    {
        if (entity == null || !ReferenceEquals(entity.SpatialIndex, this))
        {
            return false;
        }

        int slot = entity.SpatialSlot;
        _entities[slot] = null;
        entity.SpatialIndex = null;
        _freeSlots[_freeCount++] = slot;
        return true;
    }

    /// <exception cref="ArgumentException">A component of <paramref name="newBounds"/> is not finite.</exception>
    public bool Move(Entity entity, BoundingBox newBounds)
    {
        ThrowIfNotFinite(in newBounds);

        if (entity == null || !ReferenceEquals(entity.SpatialIndex, this))
        {
            return false;
        }

        Write(entity.SpatialSlot, in newBounds);
        return true;
    }

    public void Query(BoundingFrustum frustum, List<Entity> results, Func<Entity, bool> filter = null)
    {
        ArgumentNullException.ThrowIfNull(frustum);
        ArgumentNullException.ThrowIfNull(results);

        var near = new PlaneLanes(frustum.Near);
        var far = new PlaneLanes(frustum.Far);
        var left = new PlaneLanes(frustum.Left);
        var right = new PlaneLanes(frustum.Right);
        var top = new PlaneLanes(frustum.Top);
        var bottom = new PlaneLanes(frustum.Bottom);

        for (int start = 0; start < _used; start += Lanes)
        {
            var boxes = new BoxLanes(this, start);
            Vector256<float> outside = near.Outside(in boxes) | far.Outside(in boxes) | left.Outside(in boxes)
                                       | right.Outside(in boxes) | top.Outside(in boxes) | bottom.Outside(in boxes);
            AddKept(start, outside, results, filter);
        }
    }

    public void Query(BoundingBox bounds, List<Entity> results, Func<Entity, bool> filter = null)
    {
        ArgumentNullException.ThrowIfNull(results);

        Vector256<float> minX = Vector256.Create(bounds.Min.X);
        Vector256<float> minY = Vector256.Create(bounds.Min.Y);
        Vector256<float> minZ = Vector256.Create(bounds.Min.Z);
        Vector256<float> maxX = Vector256.Create(bounds.Max.X);
        Vector256<float> maxY = Vector256.Create(bounds.Max.Y);
        Vector256<float> maxZ = Vector256.Create(bounds.Max.Z);

        for (int start = 0; start < _used; start += Lanes)
        {
            var boxes = new BoxLanes(this, start);
            Vector256<float> outside =
                Vector256.GreaterThan(boxes.CenterX - boxes.HalfX, maxX) | Vector256.LessThan(boxes.CenterX + boxes.HalfX, minX)
                | Vector256.GreaterThan(boxes.CenterY - boxes.HalfY, maxY) | Vector256.LessThan(boxes.CenterY + boxes.HalfY, minY)
                | Vector256.GreaterThan(boxes.CenterZ - boxes.HalfZ, maxZ) | Vector256.LessThan(boxes.CenterZ + boxes.HalfZ, minZ);
            AddKept(start, outside, results, filter);
        }
    }

    /// <summary>Draws the box kept for each entity, at the place the index has it.</summary>
    public void DebugDraw(Line3dRendererComponent line3dRendererComponent)
    {
        ArgumentNullException.ThrowIfNull(line3dRendererComponent);

        for (int slot = 0; slot < _used; slot++)
        {
            if (_entities[slot] != null)
            {
                var center = new Vector3(_centerX[slot], _centerY[slot], _centerZ[slot]);
                var half = new Vector3(_halfX[slot], _halfY[slot], _halfZ[slot]);
                DrawBox(line3dRendererComponent, center - half, center + half);
            }
        }
    }

    // The twelve edges: from each corner, along every axis on which it is the low one.
    private static void DrawBox(Line3dRendererComponent lines, Vector3 min, Vector3 max)
    {
        for (int corner = 0; corner < 8; corner++)
        {
            var start = new Vector3((corner & 1) == 0 ? min.X : max.X, (corner & 2) == 0 ? min.Y : max.Y, (corner & 4) == 0 ? min.Z : max.Z);

            if ((corner & 1) == 0)
            {
                lines.AddLine(start, new Vector3(max.X, start.Y, start.Z), Color.Green);
            }

            if ((corner & 2) == 0)
            {
                lines.AddLine(start, new Vector3(start.X, max.Y, start.Z), Color.Green);
            }

            if ((corner & 4) == 0)
            {
                lines.AddLine(start, new Vector3(start.X, start.Y, max.Z), Color.Green);
            }
        }
    }

    private void AddKept(int start, Vector256<float> outside, List<Entity> results, Func<Entity, bool> filter)
    {
        uint kept = ~outside.ExtractMostSignificantBits() & 0xFFu;

        while (kept != 0)
        {
            Entity entity = _entities[start + BitOperations.TrailingZeroCount(kept)];
            kept &= kept - 1;

            if (entity != null && (filter == null || filter(entity)))
            {
                results.Add(entity);
            }
        }
    }

    // Halving each corner first keeps the centre of a huge box inside the range of the numbers.
    private void Write(int slot, in BoundingBox bounds)
    {
        _centerX[slot] = bounds.Min.X * 0.5f + bounds.Max.X * 0.5f;
        _centerY[slot] = bounds.Min.Y * 0.5f + bounds.Max.Y * 0.5f;
        _centerZ[slot] = bounds.Min.Z * 0.5f + bounds.Max.Z * 0.5f;
        _halfX[slot] = CoveringHalfSize(_centerX[slot], bounds.Min.X, bounds.Max.X);
        _halfY[slot] = CoveringHalfSize(_centerY[slot], bounds.Min.Y, bounds.Max.Y);
        _halfZ[slot] = CoveringHalfSize(_centerZ[slot], bounds.Min.Z, bounds.Max.Z);
    }

    // The centre is rounded, and so is what a query computes from it: the half size grows until the edges it gives back cover
    // the box, or a query touching the very edge of a large box would miss it.
    private static float CoveringHalfSize(float center, float min, float max)
    {
        float half = MathF.Max(center - min, max - center);
        while (center - half > min || center + half < max)
        {
            half = MathF.BitIncrement(half);
        }

        return half;
    }

    // The capacity stays a multiple of the lane count, so a group of eight never reads past the arrays.
    private void Grow()
    {
        int capacity = _entities.Length * 2;
        Array.Resize(ref _centerX, capacity);
        Array.Resize(ref _centerY, capacity);
        Array.Resize(ref _centerZ, capacity);
        Array.Resize(ref _halfX, capacity);
        Array.Resize(ref _halfY, capacity);
        Array.Resize(ref _halfZ, capacity);
        Array.Resize(ref _entities, capacity);
        Array.Resize(ref _freeSlots, capacity);
    }

    private static void ThrowIfNotFinite(in BoundingBox bounds)
    {
        if (!float.IsFinite(bounds.Min.X) || !float.IsFinite(bounds.Min.Y) || !float.IsFinite(bounds.Min.Z)
            || !float.IsFinite(bounds.Max.X) || !float.IsFinite(bounds.Max.Y) || !float.IsFinite(bounds.Max.Z))
        {
            throw new ArgumentException($"The bounds {bounds} are not finite.", nameof(bounds));
        }
    }

    private readonly struct BoxLanes
    {
        public readonly Vector256<float> CenterX;
        public readonly Vector256<float> CenterY;
        public readonly Vector256<float> CenterZ;
        public readonly Vector256<float> HalfX;
        public readonly Vector256<float> HalfY;
        public readonly Vector256<float> HalfZ;

        public BoxLanes(FlatWorldSpatialIndex index, int start)
        {
            CenterX = Vector256.Create<float>(index._centerX.AsSpan(start, Lanes));
            CenterY = Vector256.Create<float>(index._centerY.AsSpan(start, Lanes));
            CenterZ = Vector256.Create<float>(index._centerZ.AsSpan(start, Lanes));
            HalfX = Vector256.Create<float>(index._halfX.AsSpan(start, Lanes));
            HalfY = Vector256.Create<float>(index._halfY.AsSpan(start, Lanes));
            HalfZ = Vector256.Create<float>(index._halfZ.AsSpan(start, Lanes));
        }
    }

    // A frustum plane, its normal pointing outwards, repeated over the lanes.
    private readonly struct PlaneLanes
    {
        private readonly Vector256<float> _normalX;
        private readonly Vector256<float> _normalY;
        private readonly Vector256<float> _normalZ;
        private readonly Vector256<float> _d;
        private readonly Vector256<float> _absoluteX;
        private readonly Vector256<float> _absoluteY;
        private readonly Vector256<float> _absoluteZ;

        public PlaneLanes(Plane plane)
        {
            _normalX = Vector256.Create(plane.Normal.X);
            _normalY = Vector256.Create(plane.Normal.Y);
            _normalZ = Vector256.Create(plane.Normal.Z);
            _d = Vector256.Create(plane.D);
            _absoluteX = Vector256.Create(MathF.Abs(plane.Normal.X));
            _absoluteY = Vector256.Create(MathF.Abs(plane.Normal.Y));
            _absoluteZ = Vector256.Create(MathF.Abs(plane.Normal.Z));
        }

        // All bits set in the lanes whose box is surely beyond the plane; a distance that is not a number is not.
        public Vector256<float> Outside(in BoxLanes boxes)
        {
            Vector256<float> distance = boxes.CenterX * _normalX + boxes.CenterY * _normalY + boxes.CenterZ * _normalZ + _d
                                        - (boxes.HalfX * _absoluteX + boxes.HalfY * _absoluteY + boxes.HalfZ * _absoluteZ);
            return Vector256.GreaterThan(distance, Vector256<float>.Zero);
        }
    }
}
