using CasaEngine.Framework.Particles.Runtime;

namespace CasaEngine.Framework.Particles.Rendering;

/// <summary>The mesh resources built for an emitter whose model was reloaded, to swap in once everything loaded (ADR-0515).</summary>
internal readonly record struct ParticleMeshSwap(ParticleEmitterRuntime Emitter, ParticleMeshResources Resources)
{
    public void Apply()
    {
        Emitter.MeshResources?.Dispose();
        Emitter.MeshResources = Resources;
    }
}
