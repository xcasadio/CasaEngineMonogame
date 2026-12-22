namespace CasaEngine.Engine.Physics;

/// <summary>
/// Immutable copy of the dynamic state of a <see cref="TriangleMeshCollisionField"/>, from
/// <see cref="TriangleMeshCollisionField.CaptureState"/>; restorable on any field over the same mesh (ADR-0167).
/// </summary>
public sealed class TriangleMeshCollisionFieldState
{
    private readonly bool[] _triangleInactive;
    private readonly bool[] _groupInactive;
    private readonly bool[] _groupCollisionDisabled;
    private readonly bool[] _triangleFallback;
    private readonly byte[] _fallbackEdges;
    private readonly byte[] _masks;

    internal TriangleMeshCollisionFieldState(CollisionTriangleMesh mesh, bool[] triangleInactive, bool[] groupInactive, bool[] groupCollisionDisabled, bool[] triangleFallback, byte[] fallbackEdges, byte[] masks, byte maskFilter, bool[] entryLocks)
    {
        Mesh = mesh;
        _triangleInactive = triangleInactive;
        _groupInactive = groupInactive;
        _groupCollisionDisabled = groupCollisionDisabled;
        _triangleFallback = triangleFallback;
        _fallbackEdges = fallbackEdges;
        _masks = masks;
        MaskFilter = maskFilter;
        EntryLocks = entryLocks;
    }

    internal bool[] EntryLocks { get; }

    /// <summary>Mesh of the field the state was captured from.</summary>
    public CollisionTriangleMesh Mesh { get; }

    public byte MaskFilter { get; }

    public bool IsTriangleActive(int triangle) => !_triangleInactive[triangle];

    public bool IsGroupActive(int group) => !_groupInactive[group];

    /// <summary>Whether the collision of a group was enabled (<see cref="TriangleMeshCollisionField.SetGroupCollisionEnabled"/>).</summary>
    public bool IsGroupCollisionEnabled(int group) => !_groupCollisionDisabled[group];

    /// <summary>Whether a triangle was a fallback of the nearest floor query (<see cref="TriangleMeshCollisionField.SetTriangleFallback"/>).</summary>
    public bool IsTriangleFallback(int triangle) => _triangleFallback[triangle];

    /// <summary>The fallback edges of a triangle (<see cref="TriangleMeshCollisionField.SetTriangleFallbackEdges"/>, ADR-0332).</summary>
    public CollisionTriangleEdges GetTriangleFallbackEdges(int triangle) => (CollisionTriangleEdges)_fallbackEdges[triangle];

    public byte GetTriangleMask(int triangle) => _masks[triangle];

    /// <summary>Whether the entry of a triangle was locked (<see cref="TriangleMeshLocator.SetEntryLocked"/>).</summary>
    public bool IsEntryLocked(int triangle) => EntryLocks[triangle];

    internal void CopyTo(bool[] triangleInactive, bool[] groupInactive, bool[] groupCollisionDisabled, bool[] triangleFallback, byte[] fallbackEdges, byte[] masks)
    {
        Array.Copy(_triangleInactive, triangleInactive, _triangleInactive.Length);
        Array.Copy(_groupInactive, groupInactive, _groupInactive.Length);
        Array.Copy(_groupCollisionDisabled, groupCollisionDisabled, _groupCollisionDisabled.Length);
        Array.Copy(_triangleFallback, triangleFallback, _triangleFallback.Length);
        Array.Copy(_fallbackEdges, fallbackEdges, _fallbackEdges.Length);
        Array.Copy(_masks, masks, _masks.Length);
    }
}
