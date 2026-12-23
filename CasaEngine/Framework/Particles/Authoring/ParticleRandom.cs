namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>
/// Small deterministic pseudo-random generator for particle sampling.
/// </summary>
public struct ParticleRandom
{
    private const uint FallbackSeed = 0x6D2B79F5u;
    private uint _state;

    public ParticleRandom(uint seed)
    {
        _state = seed == 0u ? FallbackSeed : seed;
    }

    public uint State => _state;

    public uint NextUInt()
    {
        uint state = _state;
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        _state = state == 0u ? FallbackSeed : state;
        return _state;
    }

    public float NextFloat01()
        => (NextUInt() & 0x00FFFFFFu) * (1.0f / 16777216.0f);

    public float NextFloat(float min, float max)
    {
        if (float.IsNaN(min) || float.IsInfinity(min))
        {
            throw new ArgumentOutOfRangeException(nameof(min), min, "Particle random ranges require finite values.");
        }

        if (float.IsNaN(max) || float.IsInfinity(max))
        {
            throw new ArgumentOutOfRangeException(nameof(max), max, "Particle random ranges require finite values.");
        }

        if (min == max)
        {
            return min;
        }

        float normalizedMin = MathF.Min(min, max);
        float normalizedMax = MathF.Max(min, max);
        return normalizedMin + (normalizedMax - normalizedMin) * NextFloat01();
    }

    public int NextInt(int minInclusive, int maxInclusive)
    {
        if (maxInclusive < minInclusive)
        {
            int previousMin = minInclusive;
            minInclusive = maxInclusive;
            maxInclusive = previousMin;
        }

        uint range = (uint)(maxInclusive - minInclusive + 1);
        return minInclusive + (int)(NextUInt() % range);
    }

    internal int NextUniformIndex(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        if (count == 1)
        {
            return 0;
        }

        uint range = (uint)count;
        // Xorshift visits 1..uint.MaxValue. Shift that domain down before mapping equal-sized residue classes.
        uint limit = uint.MaxValue - uint.MaxValue % range;
        uint sample;
        do
        {
            sample = NextUInt() - 1u;
        }
        while (sample >= limit);

        return (int)(sample % range);
    }
}