namespace CasaEngine.Core.Randomization;

/// <summary>
/// Random numbers without a generator: each one is computed from a seed and its place, so that it does not depend on what was
/// drawn before it, on the frame rate or on the order of the callers.
/// </summary>
internal static class SeededDraw
{
    /// <summary>A number from 0 (included) to 1 (excluded) for each stream and each draw of a seed.</summary>
    internal static float Unit(int seed, int stream, int draw)
    {
        // The finalizer of SplitMix64: neighbouring streams get unrelated numbers without any state.
        var value = unchecked((ulong)(uint)seed * 0x9E3779B97F4A7C15UL + (((ulong)(uint)stream << 32) | (uint)draw) + 0x9E3779B97F4A7C15UL);
        value = unchecked((value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL);
        value = unchecked((value ^ (value >> 27)) * 0x94D049BB133111EBUL);
        value ^= value >> 31;
        return (value >> 40) / (float)(1 << 24);
    }
}
