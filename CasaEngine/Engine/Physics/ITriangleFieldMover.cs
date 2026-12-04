using Microsoft.Xna.Framework;

namespace CasaEngine.Engine.Physics;

/// <summary>
/// Stateful move query of a triangle field (ADR-0165): the caller keeps the index of the triangle it
/// stands on and passes it back on the next query, so that a query starts from where the previous
/// one ended instead of searching the whole field.
/// </summary>
public interface ITriangleFieldMover
{
    /// <summary>Up axis of the field.</summary>
    Vector3 Up { get; }

    /// <summary>
    /// Index of the triangle under the horizontal coordinates of <paramref name="worldPosition"/>, or
    /// -1 when the position is off the field. <paramref name="hintTriangle"/> (or -1) is where the
    /// search starts; when it contains the position it is kept, even on an edge shared with a lower
    /// index. Without a hint that holds the position, among stacked floors it is the triangle whose plane is the
    /// nearest at or below the position (ADR-0282). Allocation-free.
    /// </summary>
    int Locate(in Vector3 worldPosition, int hintTriangle);

    /// <summary>
    /// Moves horizontally from the start towards the target: an edge is crossed when the triangle
    /// behind it may be entered by the actor class of the request, otherwise the rest of the move
    /// slides along the edge. Bounded and allocation-free.
    /// </summary>
    TriangleFieldMoveResult Move(in TriangleFieldMoveRequest request);
}
