using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Particles;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Effects;

public static class ParticlePreviewOpening
{
    public const int StepsPerSecond = 60;
    public const int MaxSteps = 2 * StepsPerSecond;

    public static bool TryFindFirstFrame(ParticleRuntimeInstance instance, Action<float> advance, out int steps)
    {
        steps = 0;
        while (steps < MaxSteps && instance.PlaybackState == ParticlePlaybackState.Playing)
        {
            advance(1f / StepsPerSecond);
            steps++;
            if (TryGetVisibleBounds(instance, out _))
            {
                instance.Pause();
                return true;
            }
        }

        return false;
    }

    public static bool TryGetVisibleBounds(ParticleRuntimeInstance instance, out BoundingBox bounds)
    {
        bounds = default;
        if (instance == null || !instance.HasBounds)
        {
            return false;
        }

        foreach (var emitter in instance.Emitters)
        {
            if (emitter.Trails is { } trails && trails.GetLineBounds(emitter.AliveParticleIndices) is var line
                && Vector3.DistanceSquared(line.Min, line.Max) is > 0f and < float.PositiveInfinity)
            {
                bounds = instance.Bounds;
                return IsUsable(bounds);
            }

            if (emitter.Definition.FindModule<RibbonModule>() is { Enabled: true, DrawParticle: false })
            {
                continue;
            }

            foreach (int index in emitter.AliveParticleIndices)
            {
                ref var particle = ref emitter.GetParticle(index);
                if (particle.Alpha > 0f && particle.Size.X > 0f && particle.Size.Y > 0f)
                {
                    bounds = instance.Bounds;
                    return IsUsable(bounds);
                }
            }
        }

        return false;
    }

    public static bool IsUsable(BoundingBox bounds)
    {
        Vector3 size = bounds.Max - bounds.Min;
        return float.IsFinite(size.X) && float.IsFinite(size.Y) && float.IsFinite(size.Z)
            && size.X >= 0f && size.Y >= 0f && size.Z >= 0f && size.LengthSquared() > 1e-8f;
    }
}
