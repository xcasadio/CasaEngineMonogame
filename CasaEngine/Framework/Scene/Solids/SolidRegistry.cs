using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Solids;

/// <summary>How the radius of the mover and the radius of a solid make up the distance under which they touch.</summary>
public enum SolidRadiusRule
{
    /// <summary>The mean of the two radii: two bodies touch when their centres are closer than (rA + rB) / 2.</summary>
    Average,

    /// <summary>The sum of the two radii: two bodies touch when their centres are closer than rA + rB.</summary>
    Sum,
}

/// <summary>
/// The solid cylinders of a world (<see cref="World.World.Solids"/>), in the order they entered it. A
/// <see cref="SolidCylinderComponent"/> adds itself when its entity enters the world and removes itself when it leaves;
/// <c>World.Clear</c> and <c>World.ClearEntities</c> empty it. It is consulted only by a character controller in walk mesh
/// mode (ADR-0269). It is not serialized.
/// </summary>
public sealed class SolidRegistry
{
    private const int DebugSegments = 24;

    private static readonly Color SolidColor = new(255, 160, 0);
    private static readonly Color NonSolidColor = new(110, 110, 110);
    private static readonly Color InteractiveColor = new(200, 100, 255);

    private readonly List<SolidCylinderComponent> _solids = [];

    /// <summary>
    /// The rule that sets when a mover and a solid touch. <see cref="SolidRadiusRule.Average"/> by default. Not to be changed while
    /// characters are being stepped.
    /// </summary>
    public SolidRadiusRule RadiusRule { get; set; } = SolidRadiusRule.Average;

    /// <summary>Number of solids.</summary>
    public int Count => _solids.Count;

    /// <summary>The solid at <paramref name="index"/>, in the order of entry in the world.</summary>
    public SolidCylinderComponent this[int index] => _solids[index];

    /// <summary>Adds <paramref name="solid"/> at the end; does nothing if it is already there.</summary>
    public void Add(SolidCylinderComponent solid)
    {
        ArgumentNullException.ThrowIfNull(solid);
        if (!_solids.Contains(solid))
        {
            _solids.Add(solid);
        }
    }

    /// <summary>Removes <paramref name="solid"/>; does nothing if it is not there. The order of the others does not change.</summary>
    public bool Remove(SolidCylinderComponent solid)
    {
        return solid != null && _solids.Remove(solid);
    }

    public void Clear()
    {
        _solids.Clear();
    }

    /// <summary>
    /// Whether a mover of radius <paramref name="moverRadius"/> centred at <paramref name="point"/> touches a solid: the horizontal
    /// distance (on the two axes that follow <paramref name="upAxis"/>, whose indices are 0 = X, 1 = Y, 2 = Z) from the point to
    /// the root of the solid is under the reach of <see cref="RadiusRule"/>, and the up distance is within the half height of the
    /// solid. The solid of <paramref name="mover"/> and the solids with <see cref="SolidCylinderComponent.IsSolid"/> false are
    /// ignored. Every solid touched is added, once, to <paramref name="touched"/> (when given) in registry order. No allocation
    /// once the list has its capacity.
    /// </summary>
    internal bool Touches(Entity mover, in Vector3 point, float moverRadius, int upAxis, List<Entity> touched)
    {
        var axisA = (upAxis + 1) % 3;
        var axisB = (upAxis + 2) % 3;
        var pointA = Get(point, axisA);
        var pointB = Get(point, axisB);
        var pointUp = Get(point, upAxis);
        var any = false;
        for (var i = 0; i < _solids.Count; i++)
        {
            var solid = _solids[i];
            var owner = solid.Owner;
            if (!solid.IsSolid || owner == null || ReferenceEquals(owner, mover) || owner.RootComponent == null)
            {
                continue;
            }

            var center = owner.RootComponent.Position;
            var da = pointA - Get(center, axisA);
            var db = pointB - Get(center, axisB);
            var reach = RadiusRule == SolidRadiusRule.Sum ? moverRadius + solid.Radius : (moverRadius + solid.Radius) * 0.5f;
            if (da * da + db * db >= reach * reach || MathF.Abs(pointUp - Get(center, upAxis)) > solid.HalfHeight)
            {
                continue;
            }

            any = true;
            if (touched == null)
            {
                return true;
            }

            var known = false;
            for (var j = 0; j < touched.Count; j++)
            {
                if (ReferenceEquals(touched[j], owner))
                {
                    known = true;
                    break;
                }
            }

            if (!known)
            {
                touched.Add(owner);
            }
        }

        return any;
    }

    /// <summary>
    /// Finds the entity <paramref name="entity"/> can talk to: among the solids with
    /// <see cref="SolidCylinderComponent.IsInteractive"/> (whether or not they are solid, the entity itself excluded), the one whose
    /// centre is the closest in angle to the heading of the entity. A candidate must be inside the cone of half angle
    /// <paramref name="coneHalfAngle"/> around that heading, on the horizontal plane of the walk mesh; at a horizontal distance
    /// under <paramref name="range"/> plus the radius of the entity (the radius of its <see cref="SolidCylinderComponent"/>, else
    /// <see cref="CharacterControllerSettings.Radius"/>); and at most <paramref name="maxVerticalGap"/> above or below the
    /// entity (bound included). A candidate exactly on the entity has no direction and counts as straight ahead. Two candidates at
    /// the same angle: the first in registry order.
    /// <para/>
    /// The heading is <see cref="CharacterControllerComponent.CurrentHeading"/>, and the axes and the sense of the heading (that of the
    /// winding) are those of the walk mesh of the world: with no character controller on the entity, no root, or no walk mesh in its world, nothing is found. No allocation.
    /// </summary>
    /// <param name="entity">The entity that looks for a target.</param>
    /// <param name="range">Reach, in world units, beyond the radius of the entity. Zero or more.</param>
    /// <param name="coneHalfAngle">Half angle of the cone, in radians, from 0 to pi.</param>
    /// <param name="maxVerticalGap">Largest up distance between the roots of the entity and of the target. Zero or more.</param>
    /// <param name="target">The entity found, else null.</param>
    /// <returns>Whether a target was found.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A parameter is out of the range given above, or not finite.</exception>
    public bool TryFindInteractionTarget(Entity entity, float range, float coneHalfAngle, float maxVerticalGap, out Entity target)
    {
        ArgumentNullException.ThrowIfNull(entity);
        if (!(range >= 0f) || float.IsInfinity(range))
        {
            throw new ArgumentOutOfRangeException(nameof(range), range, "The range must be finite and not negative.");
        }

        if (!(coneHalfAngle >= 0f) || coneHalfAngle > MathF.PI)
        {
            throw new ArgumentOutOfRangeException(nameof(coneHalfAngle), coneHalfAngle, "The half angle of the cone must be between 0 and pi.");
        }

        if (!(maxVerticalGap >= 0f) || float.IsInfinity(maxVerticalGap))
        {
            throw new ArgumentOutOfRangeException(nameof(maxVerticalGap), maxVerticalGap, "The vertical gap must be finite and not negative.");
        }

        target = null;
        var controller = entity.GetComponent<CharacterControllerComponent>();
        if (controller == null || entity.RootComponent == null || entity.World?.CollisionField is not WalkMeshCollisionField walkMesh)
        {
            return false;
        }

        var upAxis = walkMesh.UpAxis;
        var axisA = walkMesh.HorizontalAxisA;
        var axisB = walkMesh.HorizontalAxisB;
        var origin = entity.RootComponent.Position;
        var originA = Get(origin, axisA);
        var originB = Get(origin, axisB);
        var originUp = Get(origin, upAxis);
        var entityRadius = entity.GetComponent<SolidCylinderComponent>()?.Radius ?? controller.Settings.Radius;
        var reach = range + entityRadius;
        var reachSquared = reach * reach;
        var minCosine = MathF.Cos(coneHalfAngle);
        var heading = controller.CurrentHeading;
        walkMesh.GetHeadingDirection(heading, out var facingA, out var facingB);

        var bestCosine = float.NegativeInfinity;
        for (var i = 0; i < _solids.Count; i++)
        {
            var solid = _solids[i];
            var owner = solid.Owner;
            if (!solid.IsInteractive || owner == null || ReferenceEquals(owner, entity) || owner.RootComponent == null)
            {
                continue;
            }

            var center = owner.RootComponent.Position;
            if (MathF.Abs(Get(center, upAxis) - originUp) > maxVerticalGap)
            {
                continue;
            }

            var da = Get(center, axisA) - originA;
            var db = Get(center, axisB) - originB;
            var distanceSquared = da * da + db * db;
            if (distanceSquared >= reachSquared)
            {
                continue;
            }

            var cosine = distanceSquared > 0f ? (da * facingA + db * facingB) / MathF.Sqrt(distanceSquared) : 1f;
            if (cosine < minCosine || cosine <= bestCosine)
            {
                continue;
            }

            bestCosine = cosine;
            target = owner;
        }

        return target != null;
    }

    /// <summary>
    /// Draws every solid with <paramref name="drawer"/>: the circle at the bottom and at the top of its vertical window and four
    /// lines between them, in orange (violet when <see cref="SolidCylinderComponent.IsInteractive"/>, else grey when <see cref="SolidCylinderComponent.IsSolid"/> is false), on the plane that follows
    /// <paramref name="upAxis"/> (0 = X, 1 = Y, 2 = Z). No allocation.
    /// </summary>
    public void DrawDebug(IPhysicsDebugDrawer drawer, int upAxis)
    {
        var axisA = (upAxis + 1) % 3;
        var axisB = (upAxis + 2) % 3;
        for (var i = 0; i < _solids.Count; i++)
        {
            var solid = _solids[i];
            if (solid.Owner?.RootComponent == null)
            {
                continue;
            }

            var center = solid.Owner.RootComponent.Position;
            var color = solid.IsInteractive ? InteractiveColor : solid.IsSolid ? SolidColor : NonSolidColor;
            var rootUp = Get(center, upAxis);
            for (var level = -1; level <= 1; level += 2)
            {
                var up = rootUp + level * solid.HalfHeight;
                var previous = Ring(center, axisA, axisB, upAxis, up, solid.Radius, 0);
                for (var segment = 1; segment <= DebugSegments; segment++)
                {
                    var next = Ring(center, axisA, axisB, upAxis, up, solid.Radius, segment);
                    drawer.DrawLine(ref previous, ref next, color);
                    previous = next;
                }
            }

            for (var segment = 0; segment < DebugSegments; segment += DebugSegments / 4)
            {
                var bottom = Ring(center, axisA, axisB, upAxis, rootUp - solid.HalfHeight, solid.Radius, segment);
                var top = Ring(center, axisA, axisB, upAxis, rootUp + solid.HalfHeight, solid.Radius, segment);
                drawer.DrawLine(ref bottom, ref top, color);
            }
        }
    }

    private static Vector3 Ring(Vector3 center, int axisA, int axisB, int upAxis, float up, float radius, int segment)
    {
        var angle = segment * MathHelper.TwoPi / DebugSegments;
        var point = center;
        Set(ref point, axisA, Get(center, axisA) + MathF.Cos(angle) * radius);
        Set(ref point, axisB, Get(center, axisB) + MathF.Sin(angle) * radius);
        Set(ref point, upAxis, up);
        return point;
    }

    private static float Get(in Vector3 value, int axis) => axis switch
    {
        0 => value.X,
        1 => value.Y,
        _ => value.Z,
    };

    private static void Set(ref Vector3 value, int axis, float component)
    {
        switch (axis)
        {
            case 0:
                value.X = component;
                break;
            case 1:
                value.Y = component;
                break;
            default:
                value.Z = component;
                break;
        }
    }
}
