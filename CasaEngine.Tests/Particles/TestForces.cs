using CasaEngine.Framework.Particles.Authoring;

namespace CasaEngine.Tests.Particles;

internal static class TestForces
{
    /// <summary>A force of a type only known at run time, with its settings.</summary>
    public static ForceModule Of(ParticleForceType type, Action<ForceModule> set)
    {
        ForceModule force = ForceModule.Create(type);
        set(force);
        return force;
    }
}
