namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>How a character controller moves against <see cref="World.CollisionField"/> (ADR-0168, ADR-0283).</summary>
public enum CharacterFieldMoveMode
{
    /// <summary>The four corners of the footprint sample the field, axis by axis, with the step height (ADR-0045).</summary>
    Footprint = 0,

    /// <summary>
    /// The field moves the character as a circle of the controller radius through its stateful
    /// <see cref="CasaEngine.Engine.Physics.ITriangleFieldMover"/> query; the ground is sampled
    /// under the centre. Falls back to <see cref="Footprint"/> when the field does not offer that query.
    /// </summary>
    TriangleMover = 1,

    /// <summary>
    /// The controller walks a <see cref="CasaEngine.Engine.Physics.TriangleMeshCollisionField"/> by a heading: the foot rests on the
    /// plane of the triangle under the centre, a step is deflected away from the walls and obstacles by three probes, and the
    /// controller keeps its triangle (ADR-0268, ADR-0283). Falls back to <see cref="Footprint"/> when the field of the world is not a
    /// <see cref="CasaEngine.Engine.Physics.TriangleMeshCollisionField"/>.
    /// </summary>
    HeadingDeflect = 2,
}
