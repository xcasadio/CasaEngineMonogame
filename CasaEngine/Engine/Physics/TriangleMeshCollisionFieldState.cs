namespace CasaEngine.Engine.Physics;

/// <summary>
/// Immutable copy of the dynamic state of a <see cref="TriangleMeshCollisionField"/>, from
/// <see cref="TriangleMeshCollisionField.CaptureState"/>; restorable on any field over the same mesh (ADR-0167).
/// </summary>
public sealed class TriangleMeshCollisionFieldState
{
    private readonly bool[] _triangleInactive;
    private readonly bool[] _groupInactive;
    private readonly byte[] _masks;

    internal TriangleMeshCollisionFieldState(CollisionTriangleMesh mesh, bool[] triangleInactive, bool[] groupInactive, byte[] masks, byte maskFilter)
    {
        Mesh = mesh;
        _triangleInactive = triangleInactive;
        _groupInactive = groupInactive;
        _masks = masks;
        MaskFilter = maskFilter;
    }

    /// <summary>Mesh of the field the state was captured from.</summary>
    public CollisionTriangleMesh Mesh { get; }

    public byte MaskFilter { get; }

    public bool IsTriangleActive(int triangle) => !_triangleInactive[triangle];

    public bool IsGroupActive(int group) => !_groupInactive[group];

    public byte GetTriangleMask(int triangle) => _masks[triangle];

    internal void CopyTo(bool[] triangleInactive, bool[] groupInactive, byte[] masks)
    {
        Array.Copy(_triangleInactive, triangleInactive, _triangleInactive.Length);
        Array.Copy(_groupInactive, groupInactive, _groupInactive.Length);
        Array.Copy(_masks, masks, _masks.Length);
    }
}
