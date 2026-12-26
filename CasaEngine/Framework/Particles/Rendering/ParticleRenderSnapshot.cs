using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Rendering;

/// <summary>
/// The living particles of every emitter of an instance at one committed step, kept to be drawn later (ADR-0378): the
/// particles and the order of their indices, so that the packets come out as the logic would extract them. The buffers are
/// allocated once, at the capacity of each emitter; capturing copies the living particles only and allocates nothing.
/// </summary>
internal sealed class ParticleRenderSnapshot
{
    private readonly Particle[][] _particles;
    private readonly ParticleMeshState[][] _meshStates;
    private readonly ParticleHeading[][] _headings;
    private readonly int[][] _aliveIndices;
    private readonly int[] _aliveCounts;
    private readonly RibbonState[] _ribbons;

    public ParticleRenderSnapshot(ParticleRuntimeInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ParticleEmitterRuntime[] emitters = instance.Emitters;
        _particles = new Particle[emitters.Length][];
        _meshStates = new ParticleMeshState[emitters.Length][];
        _headings = new ParticleHeading[emitters.Length][];
        _aliveIndices = new int[emitters.Length][];
        _aliveCounts = new int[emitters.Length];
        _ribbons = new RibbonState[emitters.Length];
        for (int index = 0; index < emitters.Length; index++)
        {
            _particles[index] = new Particle[emitters[index].Capacity];
            _meshStates[index] = emitters[index].MeshStates != null ? new ParticleMeshState[emitters[index].Capacity] : null;
            _headings[index] = emitters[index].Headings != null ? new ParticleHeading[emitters[index].Capacity] : null;
            _aliveIndices[index] = new int[emitters[index].Capacity];
            _ribbons[index].Items = emitters[index].Trails is { } trails ? new ParticleRibbon[trails.Capacity] : null;
        }
    }

    /// <summary>The number of emitters the snapshot keeps.</summary>
    public int EmitterCount => _particles.Length;

    /// <summary>Copies the living particles of every emitter of <paramref name="instance"/>, the instance it was built for.</summary>
    public void Capture(ParticleRuntimeInstance instance)
    {
        ParticleEmitterRuntime[] emitters = instance.Emitters;
        for (int emitterIndex = 0; emitterIndex < _particles.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = emitters[emitterIndex];
            ReadOnlySpan<int> alive = emitter.AliveParticleIndices;
            Particle[] source = emitter.Particles;
            Particle[] particles = _particles[emitterIndex];
            ParticleMeshState[] meshSource = emitter.MeshStates;
            ParticleMeshState[] meshStates = _meshStates[emitterIndex];
            ParticleHeading[] headingSource = emitter.Headings;
            ParticleHeading[] headings = _headings[emitterIndex];
            int[] indices = _aliveIndices[emitterIndex];
            for (int aliveIndex = 0; aliveIndex < alive.Length; aliveIndex++)
            {
                int particleIndex = alive[aliveIndex];
                indices[aliveIndex] = particleIndex;
                particles[particleIndex] = source[particleIndex];
                if (meshStates != null)
                {
                    meshStates[particleIndex] = meshSource[particleIndex];
                }
                if (headings != null)
                {
                    headings[particleIndex] = headingSource[particleIndex];
                }
            }

            _aliveCounts[emitterIndex] = alive.Length;
            if (emitter.Trails is { } trails)
            {
                ref RibbonState ribbons = ref _ribbons[emitterIndex];
                ribbons.Count = trails.CopyRibbons(alive, ribbons.Items);
                ribbons.Time = trails.Time;
                ribbons.Shift = trails.Shift;
            }
        }
    }

    /// <summary>The indices of the living particles of an emitter, in the order of the logic.</summary>
    public ReadOnlySpan<int> AliveParticleIndices(int emitterIndex) => _aliveIndices[emitterIndex].AsSpan(0, _aliveCounts[emitterIndex]);

    /// <summary>The particles of an emitter, read at the indices of <see cref="AliveParticleIndices"/>.</summary>
    public Particle[] Particles(int emitterIndex) => _particles[emitterIndex];

    /// <summary>The own rotations of the mesh particles of an emitter, by the same indices, or null for an emitter without them.</summary>
    public ParticleMeshState[] MeshStates(int emitterIndex) => _meshStates[emitterIndex];

    /// <summary>The motions of the particles of an emitter, by the same indices, or null for an emitter that does not read them.</summary>
    public ParticleHeading[] Headings(int emitterIndex) => _headings[emitterIndex];

    /// <summary>The ribbons of an emitter that has some (ADR-0409): their points stay in the rings of the emitter, which keeps those of the step before.</summary>
    public ParticleRibbons Ribbons(int emitterIndex)
    {
        ref readonly RibbonState state = ref _ribbons[emitterIndex];
        return new ParticleRibbons(state.Items.AsSpan(0, state.Count), state.Time, state.Shift);
    }

    /// <summary>
    /// Grows <paramref name="bounds"/> by the kept particles that follow the matrix of the instance, those of the emitters simulated in
    /// local space, where <paramref name="worldMatrix"/> places them. The matrix may have no volume. Allocates nothing.
    /// </summary>
    public void ExpandByLocalSpace(ref BoundingBox bounds, ParticleRuntimeInstance instance, Matrix worldMatrix)
    {
        for (int emitterIndex = 0; emitterIndex < _particles.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = instance.Emitters[emitterIndex];
            if (emitter.Definition.Simulation.SimulationSpace != ParticleSimulationSpace.Local)
            {
                continue;
            }

            BoundingBox line = emitter.Trails != null ? emitter.Trails.GetLineBounds(Ribbons(emitterIndex)) : BoundingBoxHelper.Create();
            if (emitter.TryMeasureBounds(_particles[emitterIndex], AliveParticleIndices(emitterIndex), _headings[emitterIndex], line, worldMatrix,
                instance.CameraOffsetOverride, out _, out BoundingBox world))
            {
                bounds.ExpandBy(world);
            }
        }
    }

    private struct RibbonState
    {
        public ParticleRibbon[] Items;
        public int Count;
        public double Time;
        public Vector3 Shift;
    }
}
