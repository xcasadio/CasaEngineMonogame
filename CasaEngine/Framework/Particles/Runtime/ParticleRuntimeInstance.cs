using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;
using System.Diagnostics;

namespace CasaEngine.Framework.Particles.Runtime;

public sealed class ParticleRuntimeInstance
{
    private float _simulationSpeed = 1.0f;
    private float _emissionScale = 1.0f;
    private readonly ResolvedParticleSubEmitter[][] _subEmitterRoutes;
    private readonly ParticleEventBuffer[] _subEmitterEvents;

    public ParticleEffectAsset Asset { get; }

    public ParticleEmitterRuntime[] Emitters { get; }

    public Matrix WorldMatrix { get; set; } = Matrix.Identity;

    /// <summary>
    /// When set, replaces the camera offset (<see cref="ParticleRendererModule.CameraOffset"/>) of every emitter of the instance,
    /// in world units. It is read when the particles are extracted for drawing; it is not saved.
    /// </summary>
    public float? CameraOffsetOverride { get; set; }

    public bool HasBounds { get; private set; }

    public BoundingBox Bounds { get; private set; }

    public ParticleRuntimeMetrics Metrics { get; private set; } = ParticleRuntimeMetrics.Empty;

    /// <summary>Child births refused at capacity since construction or the last clear.</summary>
    public long RejectedSubEmitterBirthCount { get; private set; }

    public ParticlePlaybackState PlaybackState
    {
        get
        {
            bool hasPausedEmitter = false;
            for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
            {
                ParticleEmitterRuntime emitter = Emitters[emitterIndex];
                if (emitter.IsEventTarget)
                {
                    continue;
                }
                ParticlePlaybackState emitterState = emitter.PlaybackState;
                if (emitterState == ParticlePlaybackState.Playing)
                {
                    return ParticlePlaybackState.Playing;
                }

                if (emitterState == ParticlePlaybackState.Paused)
                {
                    hasPausedEmitter = true;
                }
            }

            return hasPausedEmitter ? ParticlePlaybackState.Paused : ParticlePlaybackState.Stopped;
        }
    }

    public float SimulationSpeed
    {
        get => _simulationSpeed;
        set
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Simulation speed must be finite and non-negative.");
            }

            _simulationSpeed = value;
            for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
            {
                Emitters[emitterIndex].SimulationSpeed = value;
            }
        }
    }

    public float EmissionScale
    {
        get => _emissionScale;
        set
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Emission scale must be finite and non-negative.");
            }

            _emissionScale = value;
            for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
            {
                Emitters[emitterIndex].EmissionScale = value;
            }
        }
    }

    public bool IsAlive
    {
        get
        {
            for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
            {
                if (Emitters[emitterIndex].IsAlive)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>True while a particle lives or a ribbon is still seen, whatever the playback state (ADR-0409).</summary>
    public bool HasContent => Array.Exists(Emitters, static emitter => emitter.HasContent);

    public int AliveCount
    {
        get
        {
            int aliveCount = 0;
            for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
            {
                aliveCount += Emitters[emitterIndex].AliveCount;
            }

            return aliveCount;
        }
    }

    public ParticleRuntimeInstance(ParticleEffectAsset asset, uint randomSeed = 1u)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (asset.ResolveSubEmitters(out _subEmitterRoutes, out bool[] targets) is { } subEmitterError)
        {
            throw new ArgumentException(subEmitterError, nameof(asset));
        }
        if (_subEmitterRoutes != null)
        {
            _subEmitterEvents = new ParticleEventBuffer[asset.Emitters.Count];
        }

        Asset = asset;
        Emitters = new ParticleEmitterRuntime[asset.Emitters.Count];
        for (int emitterIndex = 0; emitterIndex < asset.Emitters.Count; emitterIndex++)
        {
            uint emitterSeed = randomSeed + (uint)emitterIndex * 747796405u;
            var emitter = new ParticleEmitterRuntime(asset.Emitters[emitterIndex], emitterSeed);
            if (_subEmitterRoutes != null)
            {
                emitter.IsEventTarget = targets[emitterIndex];
                if (_subEmitterRoutes[emitterIndex] != null)
                {
                    _subEmitterEvents[emitterIndex] = new ParticleEventBuffer(emitter.Capacity);
                }
            }
            Emitters[emitterIndex] = emitter;
        }

        RefreshMetrics(0.0);
    }

    public void Clear()
    {
        for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
        {
            Emitters[emitterIndex].Clear();
        }

        HasBounds = false;
        Bounds = default;
        RejectedSubEmitterBirthCount = 0;
        RefreshMetrics(0.0);
    }

    public void Play()
    {
        for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
        {
            Emitters[emitterIndex].Play();
        }
    }

    public void Pause()
    {
        for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
        {
            Emitters[emitterIndex].Pause();
        }
    }

    public void Stop(bool clearParticles)
    {
        for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
        {
            Emitters[emitterIndex].Stop(clearParticles);
        }
        if (clearParticles)
        {
            RejectedSubEmitterBirthCount = 0;
        }

        RefreshMetrics(0.0);
    }

    public void Restart(bool clearParticles = true)
    {
        for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
        {
            Emitters[emitterIndex].Restart(clearParticles);
        }
        if (clearParticles)
        {
            RejectedSubEmitterBirthCount = 0;
        }
    }

    public int Emit(int particleCount)
    {
        int emittedCount = AdvanceEmitters(EmitterOperation.Emit, count: particleCount);
        emittedCount += DrainSubEmitterEvents();

        UpdateBounds();
        RefreshMetrics(0.0);
        return emittedCount;
    }

    public void AdvancePlayback(float elapsedSeconds)
    {
        for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
        {
            if (!Emitters[emitterIndex].IsEventTarget)
            {
                Emitters[emitterIndex].AdvancePlayback(elapsedSeconds);
            }
        }
    }

    public int UpdateEmission(float elapsedSeconds)
    {
        long startTimestamp = Stopwatch.GetTimestamp();
        int emittedCount = AdvanceEmitters(EmitterOperation.UpdateEmission, elapsedSeconds);
        int children = DrainSubEmitterEvents();
        if (children > 0)
        {
            UpdateBounds();
        }

        RefreshMetrics(GetElapsedMilliseconds(startTimestamp));
        return emittedCount + children;
    }

    public int Update(float elapsedSeconds)
    {
        long startTimestamp = Stopwatch.GetTimestamp();
        int emittedCount = AdvanceEmitters(EmitterOperation.Update, elapsedSeconds);
        emittedCount += DrainSubEmitterEvents();

        UpdateBounds();
        RefreshMetrics(GetElapsedMilliseconds(startTimestamp));
        return emittedCount;
    }

    /// <summary>
    /// Plays one whole step of a clock of <paramref name="stepsPerSecond"/> steps per second on every emitter
    /// (<see cref="ParticleEmitterRuntime.Step"/>): the particles born, aged and killed at each step do not depend on float
    /// rounding. Returns the number of particles born; allocates nothing.
    /// </summary>
    public int Step(int stepsPerSecond)
    {
        long startTimestamp = Stopwatch.GetTimestamp();
        int emittedCount = AdvanceEmitters(EmitterOperation.Step, count: stepsPerSecond);
        emittedCount += DrainSubEmitterEvents();

        UpdateBounds();
        RefreshMetrics(GetElapsedMilliseconds(startTimestamp));
        return emittedCount;
    }

    private int AdvanceEmitters(EmitterOperation operation, float elapsedSeconds = 0f, int count = 0)
    {
        int emittedCount = 0;
        for (int index = 0; index < Emitters.Length; index++)
        {
            ParticleEmitterRuntime emitter = Emitters[index];
            emitter.WorldMatrix = WorldMatrix;
            if (_subEmitterEvents?[index] is not { } captured)
            {
                emittedCount += AdvanceEmitter(emitter, operation, elapsedSeconds, count);
                continue;
            }

            captured.Clear();
            emitter.CapturedEvents = captured;
            try
            {
                emittedCount += AdvanceEmitter(emitter, operation, elapsedSeconds, count);
            }
            finally
            {
                emitter.CapturedEvents = null;
            }
        }
        return emittedCount;
    }

    private static int AdvanceEmitter(ParticleEmitterRuntime emitter, EmitterOperation operation, float elapsedSeconds, int count)
        => operation switch
        {
            EmitterOperation.Emit => emitter.Emit(count),
            EmitterOperation.UpdateEmission => emitter.UpdateEmission(elapsedSeconds),
            EmitterOperation.Update => emitter.Update(elapsedSeconds),
            EmitterOperation.Step => emitter.Step(count),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

    private int DrainSubEmitterEvents()
    {
        if (_subEmitterEvents == null)
        {
            return 0;
        }

        int emittedCount = 0;
        for (int source = 0; source < _subEmitterEvents.Length; source++)
        {
            if (_subEmitterEvents[source] is not { } captured)
            {
                continue;
            }
            foreach (ParticleEvent particleEvent in captured.Events)
            {
                foreach (ResolvedParticleSubEmitter route in _subEmitterRoutes[source])
                {
                    if (route.Event != particleEvent.Kind)
                    {
                        continue;
                    }
                    int born = Emitters[route.TargetIndex].EmitAtEvent(particleEvent.Position, route.Count);
                    emittedCount += born;
                    RejectedSubEmitterBirthCount += route.Count - born;
                }
            }
            captured.Clear();
        }
        return emittedCount;
    }

    private enum EmitterOperation
    {
        Emit,
        UpdateEmission,
        Update,
        Step,
    }

    /// <summary>
    /// Moves the live particles of every world-space emitter by <paramref name="offset"/> (ADR-0323). The bounds of the
    /// instance are translated with them.
    /// </summary>
    internal void TranslateWorldSpaceParticles(Vector3 offset)
    {
        for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
        {
            Emitters[emitterIndex].TranslateWorldSpaceParticles(offset);
        }

        if (HasBounds)
        {
            Bounds = new BoundingBox(Bounds.Min + offset, Bounds.Max + offset);
        }
    }

    public void UpdateBounds()
    {
        BoundingBox bounds = BoundingBoxHelper.Create();
        HasBounds = false;

        for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = Emitters[emitterIndex];
            emitter.UpdateBounds(WorldMatrix, CameraOffsetOverride);
            if (!emitter.HasBounds)
            {
                continue;
            }

            bounds.ExpandBy(emitter.WorldBounds);
            HasBounds = true;
        }

        Bounds = HasBounds ? bounds : default;
    }

    /// <summary>
    /// The part of <see cref="Bounds"/> that follows <see cref="WorldMatrix"/>: the emitters simulated in local space. Not valid without a
    /// living particle in one of them.
    /// </summary>
    internal BoundingBox GetLocalSpaceBounds()
    {
        BoundingBox bounds = BoundingBoxHelper.Create();
        for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = Emitters[emitterIndex];
            if (emitter.HasBounds && emitter.Definition.Simulation.SimulationSpace == ParticleSimulationSpace.Local)
            {
                bounds.ExpandBy(emitter.WorldBounds);
            }
        }

        return bounds;
    }

    private void RefreshMetrics(double simulationCpuMilliseconds)
    {
        int capacity = 0;
        int aliveCount = 0;
        int lastEmittedCount = 0;
        int lastKilledCount = 0;
        int maxAliveCountReached = 0;
        bool maxReached = false;

        for (int emitterIndex = 0; emitterIndex < Emitters.Length; emitterIndex++)
        {
            ParticleEmitterRuntime emitter = Emitters[emitterIndex];
            capacity += emitter.Capacity;
            aliveCount += emitter.AliveCount;
            lastEmittedCount += emitter.LastEmittedCount;
            lastKilledCount += emitter.LastKilledCount;
            maxAliveCountReached += emitter.MaxAliveCountReached;
            maxReached |= emitter.MaxReached;
        }

        Metrics = new ParticleRuntimeMetrics(
            capacity,
            aliveCount,
            capacity - aliveCount,
            lastEmittedCount,
            lastKilledCount,
            maxAliveCountReached,
            maxReached,
            simulationCpuMilliseconds);
    }

    private static double GetElapsedMilliseconds(long startTimestamp)
        => (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;
}

internal enum ParticleDeathCause
{
    None,
    Lifetime,
    Contact,
}

internal readonly record struct ParticleEvent(
    ParticleEventKind Kind, Vector3 Position, int ContactOrdinal = 0, ParticleDeathCause DeathCause = ParticleDeathCause.None);

internal sealed class ParticleEventBuffer
{
    private readonly ParticleEvent[] _events;
    private int _count;

    internal ParticleEventBuffer(int capacity)
    {
        // Each advance can produce at most one birth, contact and death per pool slot.
        _events = new ParticleEvent[checked(3 * capacity)];
    }

    internal ReadOnlySpan<ParticleEvent> Events => _events.AsSpan(0, _count);

    internal void Add(ParticleEvent value) => _events[_count++] = value;

    internal void Clear() => _count = 0;
}