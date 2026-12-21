using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Materials.Runtime;

/// <summary>
/// Texture coordinate offsets set by the game per material slot (ADR-0324, D5). An offset set for a slot replaces the animated
/// offset of the material of that slot; the scale stays the one of the material. Stored in arrays indexed by slot, grown when a
/// higher slot is set: reading an offset at draw time allocates nothing.
/// </summary>
public sealed class MaterialUvOffsetOverrides
{
    private Vector2[] _offsets = Array.Empty<Vector2>();
    private bool[] _isSet = Array.Empty<bool>();
    private int _count;

    /// <summary>Number of slots that have an offset.</summary>
    public int Count => _count;

    /// <summary>Sets the offset of <paramref name="slotIndex"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="slotIndex"/> is negative.</exception>
    /// <exception cref="ArgumentException"><paramref name="offset"/> is not finite.</exception>
    public void Set(int slotIndex, Vector2 offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slotIndex);
        if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y))
        {
            throw new ArgumentException($"The texture coordinate offset of slot {slotIndex} is not finite: {offset}.", nameof(offset));
        }

        if (slotIndex >= _offsets.Length)
        {
            int length = Math.Max(slotIndex + 1, _offsets.Length * 2);
            Array.Resize(ref _offsets, length);
            Array.Resize(ref _isSet, length);
        }

        if (!_isSet[slotIndex])
        {
            _isSet[slotIndex] = true;
            _count++;
        }

        _offsets[slotIndex] = offset;
    }

    /// <summary>Removes the offset of <paramref name="slotIndex"/>; returns false when it had none.</summary>
    public bool Clear(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= _isSet.Length || !_isSet[slotIndex])
        {
            return false;
        }

        _isSet[slotIndex] = false;
        _offsets[slotIndex] = Vector2.Zero;
        _count--;
        return true;
    }

    /// <summary>Removes every offset.</summary>
    public void ClearAll()
    {
        Array.Clear(_isSet);
        Array.Clear(_offsets);
        _count = 0;
    }

    /// <summary>The offset of <paramref name="slotIndex"/>, when one is set. A negative slot has none.</summary>
    public bool TryGet(int slotIndex, out Vector2 offset)
    {
        if (slotIndex >= 0 && slotIndex < _isSet.Length && _isSet[slotIndex])
        {
            offset = _offsets[slotIndex];
            return true;
        }

        offset = Vector2.Zero;
        return false;
    }
}
