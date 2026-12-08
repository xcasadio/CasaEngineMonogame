using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.CharacterMotion;

/// <summary>
/// A displacement that writes the position of a <see cref="CharacterControllerComponent"/> on a triangle field by itself, one
/// step of the controller at a time, in place of the walk of the controller: a <see cref="JumpMove"/> or a
/// <see cref="LadderMove"/>. While it is active the controller applies no gravity, does not look up the ground and does not
/// deflect: see <see cref="CharacterControllerComponent.BeginExternalMove"/>.
/// </summary>
/// <remarks>
/// A move is used once: it is started by <see cref="CharacterControllerComponent.BeginExternalMove"/>, advances at each
/// update of the controller (so at the fixed step of the character motion system), and is finished when
/// <see cref="IsCompleted"/> is true or when it is cancelled. The set of moves is closed: only this assembly derives from it.
/// </remarks>
public abstract class CharacterExternalMove
{
    private bool _started;

    internal CharacterExternalMove()
    {
    }

    /// <summary>True once the move has reached its end: the controller left the external mode and its triangle is the one of the end.</summary>
    public bool IsCompleted { get; private protected set; }

    internal void StartMove(CharacterControllerComponent controller, TriangleMeshCollisionField walkMesh, Vector3 position)
    {
        if (_started)
        {
            throw new InvalidOperationException($"{GetType().Name} was already started: a move is used once.");
        }

        Begin(controller, walkMesh, position);
        _started = true;
    }

    /// <summary>Validates the move against the triangle field and captures what it needs from the starting position of the character.</summary>
    private protected abstract void Begin(CharacterControllerComponent controller, TriangleMeshCollisionField walkMesh, Vector3 position);

    /// <summary>One step: writes the position and the triangle of the controller by <see cref="CharacterControllerComponent.SetExternalPlacement"/>.</summary>
    internal abstract void Step(CharacterControllerComponent controller, TriangleMeshCollisionField walkMesh, float elapsedTime);

    /// <summary>
    /// The group of the character was translated by <paramref name="offset"/> (<c>World.ShiftEntities</c>, ADR-0290): translates
    /// the positions of the move and looks the triangles it names up again at the translated positions, with the query the
    /// controller uses (<see cref="CharacterControllerComponent.TryFindWalkMeshTriangle"/>). The progress of the move is kept.
    /// Returns false, the move left as it was, when a triangle is not found: the controller then cancels the move.
    /// </summary>
    internal abstract bool Shift(Vector3 offset, CharacterControllerComponent controller, TriangleMeshCollisionField walkMesh);

    private protected static void RequireTriangle(TriangleMeshCollisionField walkMesh, int triangleId, string what)
    {
        if ((uint)triangleId >= (uint)walkMesh.Mesh.TriangleCount)
        {
            throw new ArgumentException($"The triangle field has no triangle with index {triangleId} ({what}; {walkMesh.Mesh.TriangleCount} triangles).");
        }
    }

    private protected static void RequireFinite(Vector3 value, string name)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new ArgumentOutOfRangeException(name, value, $"{name} must be finite.");
        }
    }
}
