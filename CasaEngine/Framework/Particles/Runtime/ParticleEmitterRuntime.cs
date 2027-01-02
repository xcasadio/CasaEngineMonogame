using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Runtime;

public sealed class ParticleEmitterRuntime
{
    /// <summary>A time closer than this to a step of the clock (seconds) counts as that step.</summary>
    private const double StepSnapSeconds = 1e-6;

    private readonly int[] _aliveParticleIndices;
    private readonly int[] _freeParticleIndices;
    private readonly int[] _aliveSlotsByParticleIndex;
    private readonly uint _randomSeed;
    private int _aliveCount;
    private int _freeCount;
    private float _simulationSpeed = 1.0f;
    private float _emissionScale = 1.0f;
    private float _emissionAccumulator;
    private int _stepsPerSecond;
    private int _stepIndex = -1;
    private ParticleRandom _random;
    private readonly ParticleEmitterProgram _program;
    private readonly ParticleModuleBinder _binder;

    /// <summary>The ribbons of the particles (ADR-0409), or null for an emitter without them.</summary>
    internal ParticleTrails Trails { get; }

    public ParticleEmitterDefinition Definition { get; }

    /// <summary>The state of the random generator of the emitter, read by the tests that prove a draw sequence is unchanged.</summary>
    internal uint RandomState => _random.State;

    public Particle[] Particles { get; }

    public int Capacity => Particles.Length;

    public int AliveCount => _aliveCount;

    public int DeadCount => Capacity - _aliveCount;

    public int LastEmittedCount { get; private set; }

    public int LastKilledCount { get; private set; }

    public int MaxAliveCountReached { get; private set; }

    public bool MaxReached => _aliveCount >= Capacity;

    public ReadOnlySpan<int> AliveParticleIndices => _aliveParticleIndices.AsSpan(0, _aliveCount);

    public ParticlePlaybackState PlaybackState { get; private set; } = ParticlePlaybackState.Stopped;

    public bool Looping { get; set; }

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
        }
    }

    public float PlaybackTime { get; private set; }

    /// <summary>
    /// The steps per second of the stepped playback (<see cref="Step"/>) that drives this emitter; 0 while it is advanced by
    /// elapsed time only.
    /// </summary>
    public int StepsPerSecond => _stepsPerSecond;

    /// <summary>The index of the last step played by <see cref="Step"/>, 0 for the first; -1 before any.</summary>
    public int StepIndex => _stepIndex;

    public float CycleTime { get; private set; }

    public int CycleIndex { get; private set; }

    public bool HasStarted => PlaybackTime >= Definition.StartDelay;

    /// <summary>True while a particle lives or a ribbon that outlives its particle is still seen (ADR-0409).</summary>
    public bool HasContent => _aliveCount > 0 || Trails is { FadingCount: > 0 };

    /// <summary>True once a ribbon was shortened by the number of its points, since the last clear (ADR-0409).</summary>
    public bool IsTrailCutByMaxPoints => Trails is { IsCutByMaxPoints: true };

    public bool IsAlive => HasContent || (!IsEventTarget && PlaybackState != ParticlePlaybackState.Stopped);

    public bool AlwaysVisible => Draw.AlwaysVisible;

    // The drawing modules of the stack, read once, when the runtime is built.
    internal DrawModule Draw { get; }

    internal FlipbookModule Flipbook { get; }

    internal RibbonModule Ribbon { get; }

    public Matrix WorldMatrix { get; set; } = Matrix.Identity;

    internal Quaternion? WorldEmissionRotation { get; set; }

    internal Quaternion? WorldInitialVelocityRotation { get; set; }

    internal bool IsEventTarget { get; set; }

    internal ParticleEventBuffer CapturedEvents { private get; set; }

    public bool HasBounds { get; private set; }

    public BoundingBox LocalBounds { get; private set; }

    public BoundingBox WorldBounds { get; private set; }

    // The enabled emission modules of the stack, read once, when the runtime is built.
    private readonly RateModule[] _rates;
    private readonly BurstsModule[] _bursts;

    public ParticleEmitterRuntime(ParticleEmitterDefinition definition, uint randomSeed = 1u)
        : this(definition, randomSeed, null)
    {
    }

    internal ParticleEmitterRuntime(ParticleEmitterDefinition definition, uint randomSeed, ParticleParameterSet parameters)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.MaxParticles <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(definition), "Emitter max particles must be greater than zero.");
        }

        if (definition.GetStackError() is { } stackError)
        {
            throw new ArgumentException($"Emitter '{definition.Name}' {stackError}", nameof(definition));
        }

        if (definition.GetCollisionConfigurationError() is { } collisionError)
        {
            throw new ArgumentException($"Emitter '{definition.Name}' collision: {collisionError}", nameof(definition));
        }

        if (ForceModule.GetConfigurationError(definition.GetEnabled<ForceModule>()) is { } forceError)
        {
            throw new ArgumentException($"Emitter '{definition.Name}' {forceError}", nameof(definition));
        }

        if ((definition.GetMeshRotationConfigurationError() ?? definition.Draw.GetStretchConfigurationError()) is { } renderError)
        {
            throw new ArgumentException($"Emitter '{definition.Name}': {renderError}", nameof(definition));
        }

        if (definition.FindEnabled<RibbonModule>()?.GetConfigurationError(definition.MaxParticles) is { } trailError)
        {
            throw new ArgumentException($"Emitter '{definition.Name}' trail.{trailError}", nameof(definition));
        }

        Definition = definition;
        _binder = ParticleModuleBinder.Create(definition, parameters);
        ParticleEmitterDefinition stack = _binder?.Stack ?? definition;
        Draw = stack.Draw;
        Flipbook = stack.FindEnabled<FlipbookModule>();
        Ribbon = stack.FindEnabled<RibbonModule>();
        _rates = stack.GetEnabled<RateModule>();
        _bursts = stack.GetEnabled<BurstsModule>();
        _program = new ParticleEmitterProgram(definition, stack);
        _randomSeed = randomSeed == 0u ? 1u : randomSeed;
        _random = new ParticleRandom(_randomSeed);
        Trails = Ribbon is { } trail ? new ParticleTrails(trail, definition.MaxParticles, _randomSeed) : null;
        Looping = definition.Looping;
        Particles = new Particle[definition.MaxParticles];
        _aliveParticleIndices = new int[definition.MaxParticles];
        _freeParticleIndices = new int[definition.MaxParticles];
        _aliveSlotsByParticleIndex = new int[definition.MaxParticles];

        ResetFreeList();
        ResetBounds();
    }

    // The values of the parameters are read once, at the start of a step or of an emission (ADR-0657).
    private void ReadParameters()
    {
        if (_binder != null)
        {
            _program.ApplyParameters(_binder);
        }
    }

    public ref Particle GetParticle(int index)
    {
        if ((uint)index >= (uint)Particles.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return ref Particles[index];
    }

    public bool TrySpawn(out int particleIndex)
    {
        if (_freeCount == 0)
        {
            particleIndex = -1;
            return false;
        }

        _freeCount--;
        particleIndex = _freeParticleIndices[_freeCount];

        int aliveSlot = _aliveCount;
        _aliveCount++;
        if (_aliveCount > MaxAliveCountReached)
        {
            MaxAliveCountReached = _aliveCount;
        }

        _aliveParticleIndices[aliveSlot] = particleIndex;
        _aliveSlotsByParticleIndex[particleIndex] = aliveSlot;

        ref Particle particle = ref Particles[particleIndex];
        particle = default;
        particle.IsAlive = true;
        particle.Alpha = 1.0f;
        return true;
    }

    public int UpdateEmission(float elapsedSeconds)
    {
        ReadParameters();
        LastEmittedCount = 0;
        if (IsEventTarget || PlaybackState != ParticlePlaybackState.Playing || elapsedSeconds <= 0.0f || _simulationSpeed <= 0.0f)
        {
            return 0;
        }

        float previousPlaybackTime = PlaybackTime;
        AdvancePlayback(elapsedSeconds);

        float previousActiveTime = previousPlaybackTime - Definition.StartDelay;
        float currentActiveTime = PlaybackTime - Definition.StartDelay;
        int emittedCount = EmitContinuous(previousActiveTime, currentActiveTime);
        emittedCount += EmitBursts(previousActiveTime, currentActiveTime);
        LastEmittedCount = emittedCount;
        return emittedCount;
    }

    public int Emit(int particleCount)
    {
        ReadParameters();
        LastEmittedCount = IsEventTarget ? 0 : EmitParticles(particleCount);
        return LastEmittedCount;
    }

    internal int EmitAtEvent(Vector3 position, int count)
    {
        int born = Math.Min(count, _freeCount);
        for (int index = 0; index < born; index++)
        {
            TrySpawn(out int particleIndex);
            InitializeParticle(particleIndex);
            Particles[particleIndex].Position = position;
            _program.UpdateHeading(particleIndex, in Particles[particleIndex], 0f);
            Trails?.Begin(particleIndex, in Particles[particleIndex]);
        }
        LastEmittedCount += born;
        return born;
    }

    private int EmitParticles(int particleCount)
    {
        // A disabled emitter keeps its place and its clock, so sub-emitter indices do not move, but gives birth to nothing
        // (ADR-0584).
        if (!Definition.Enabled)
        {
            return 0;
        }

        int emittedCount = 0;
        for (int particleIndex = 0; particleIndex < particleCount; particleIndex++)
        {
            if (!TrySpawn(out int bornIndex))
            {
                break;
            }

            InitializeParticle(bornIndex);
            Trails?.Begin(bornIndex, in Particles[bornIndex]);
            emittedCount++;
        }

        return emittedCount;
    }

    public int Update(float elapsedSeconds)
    {
        ReadParameters();
        LastKilledCount = 0;
        if (elapsedSeconds <= 0.0f || _simulationSpeed <= 0.0f)
        {
            LastEmittedCount = 0;
            return 0;
        }

        int emittedCount = UpdateEmission(elapsedSeconds);
        if (PlaybackState != ParticlePlaybackState.Paused && (_aliveCount > 0 || Trails != null))
        {
            SimulateParticles(elapsedSeconds * _simulationSpeed);
        }

        return emittedCount;
    }

    /// <summary>
    /// Plays one whole step of a clock of <paramref name="stepsPerSecond"/> steps per second, exactly: time and age are whole
    /// numbers of steps (<c>step / stepsPerSecond</c> as a double), so what is born and what dies at each step does not depend
    /// on float rounding. The particles alive are aged and integrated by one step first (one that has lived its
    /// <see cref="Particle.LifeSteps"/> dies), then the emitter, if it is playing, emits what its step owes: with
    /// <c>r</c> particles per second, the particles of step <c>k</c> (counted from the end of the start delay) are
    /// <c>floor((k + 1) * r / c) - floor(k * r / c)</c> while <c>k</c> is below <c>duration * c</c>; a burst at time <c>t</c> leaves at
    /// step <c>round(t * c)</c>, a burst at 0 at the first step. A particle born at step <c>k</c> is alive, at age 0, at step <c>k</c>
    /// and dies at the step where its age reaches <c>round(life * c)</c> (at least 1). Times within 1e-6 s of a step count as that step.
    /// Simulation speed and the elapsed time do not take part. Returns the number of particles born; allocates nothing.
    /// </summary>
    public int Step(int stepsPerSecond)
    {
        ReadParameters();
        if (stepsPerSecond <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(stepsPerSecond), stepsPerSecond, "A stepped playback needs a positive number of steps per second.");
        }

        LastEmittedCount = 0;
        LastKilledCount = 0;
        if (PlaybackState == ParticlePlaybackState.Paused || (PlaybackState == ParticlePlaybackState.Stopped && !HasContent))
        {
            return 0;
        }

        _stepsPerSecond = stepsPerSecond;
        if (_aliveCount > 0 || Trails != null)
        {
            SimulateStep(stepsPerSecond);
        }

        if (IsEventTarget || PlaybackState != ParticlePlaybackState.Playing)
        {
            return 0;
        }

        _stepIndex++;
        PlaybackTime = (float)(_stepIndex / (double)stepsPerSecond);
        LastEmittedCount = EmitStep(_stepIndex, stepsPerSecond);
        return LastEmittedCount;
    }

    public void Play()
    {
        if (PlaybackState == ParticlePlaybackState.Playing)
        {
            return;
        }

        PlaybackState = ParticlePlaybackState.Playing;
    }

    public void Pause()
    {
        if (PlaybackState == ParticlePlaybackState.Playing)
        {
            PlaybackState = ParticlePlaybackState.Paused;
        }
    }

    public void Stop(bool clearParticles)
    {
        PlaybackState = ParticlePlaybackState.Stopped;
        PlaybackTime = 0.0f;
        CycleTime = 0.0f;
        CycleIndex = 0;
        ResetEmissionState();

        if (clearParticles)
        {
            Clear();
        }
    }

    public void Restart(bool clearParticles = true)
    {
        Stop(clearParticles);
        Play();
    }

    public bool AdvancePlayback(float elapsedSeconds)
    {
        if (IsEventTarget || PlaybackState != ParticlePlaybackState.Playing || elapsedSeconds <= 0.0f || _simulationSpeed <= 0.0f)
        {
            return false;
        }

        float scaledElapsedSeconds = elapsedSeconds * _simulationSpeed;
        PlaybackTime += scaledElapsedSeconds;

        float startDelay = Definition.StartDelay;
        if (PlaybackTime < startDelay)
        {
            CycleTime = 0.0f;
            return false;
        }

        float duration = Definition.Duration;
        float activeTime = PlaybackTime - startDelay;
        if (Looping)
        {
            if (duration <= 0.0f)
            {
                CycleTime = 0.0f;
                CycleIndex = 0;
                return true;
            }

            CycleIndex = (int)MathF.Floor(activeTime / duration);
            CycleTime = activeTime - CycleIndex * duration;
            return true;
        }

        if (activeTime >= duration)
        {
            CycleTime = duration;
            PlaybackState = ParticlePlaybackState.Stopped;
            return false;
        }

        CycleIndex = 0;
        CycleTime = activeTime;
        return true;
    }

    public bool Kill(int particleIndex)
    {
        if ((uint)particleIndex >= (uint)Particles.Length || !Particles[particleIndex].IsAlive)
        {
            return false;
        }

        int removedSlot = _aliveSlotsByParticleIndex[particleIndex];
        int lastAliveSlot = _aliveCount - 1;
        int lastParticleIndex = _aliveParticleIndices[lastAliveSlot];

        _aliveParticleIndices[removedSlot] = lastParticleIndex;
        _aliveSlotsByParticleIndex[lastParticleIndex] = removedSlot;
        _aliveParticleIndices[lastAliveSlot] = 0;
        _aliveSlotsByParticleIndex[particleIndex] = -1;
        _aliveCount--;
        LastKilledCount++;
        Trails?.Release(particleIndex, Particles[particleIndex].Position);
        Particles[particleIndex] = default;
        _freeParticleIndices[_freeCount] = particleIndex;
        _freeCount++;
        return true;
    }

    public void Clear()
    {
        for (int aliveIndex = 0; aliveIndex < _aliveCount; aliveIndex++)
        {
            int particleIndex = _aliveParticleIndices[aliveIndex];
            Particles[particleIndex] = default;
        }

        Trails?.Clear();
        ResetFreeList();
        ResetBounds();
        LastEmittedCount = 0;
        LastKilledCount = 0;
        MaxAliveCountReached = 0;
    }

    internal ParticleMeshResources MeshResources { get; set; }

    /// <summary>The own rotation of each mesh particle, by slot (ADR-0408), or null for an emitter that does not use it.</summary>
    internal ParticleMeshState[] MeshStates => _program.MeshMotion?.States;

    /// <summary>How each particle moves, by slot, or null for an emitter that does not draw its particles along their motion.</summary>
    internal ParticleHeading[] Headings => _program.Headings;

    public void UpdateBounds(Matrix worldMatrix) => UpdateBounds(worldMatrix, null);

    internal void UpdateBounds(Matrix worldMatrix, float? cameraOffsetOverride)
    {
        WorldMatrix = worldMatrix;
        BoundingBox line = Trails != null ? Trails.GetLineBounds(AliveParticleIndices) : BoundingBoxHelper.Create();
        HasBounds = TryMeasureBounds(Particles, AliveParticleIndices, Headings, line, worldMatrix, cameraOffsetOverride, out BoundingBox local, out BoundingBox world);
        LocalBounds = local;
        WorldBounds = world;
    }

    /// <summary>
    /// The box of particles of this emitter, the living ones or those kept from another step, with their ribbons, where
    /// <paramref name="worldMatrix"/> places them. False, with empty boxes, when there is nothing to hold.
    /// </summary>
    /// <param name="line">The box of the lines of their ribbons in the space of the simulation, not valid without one.</param>
    internal bool TryMeasureBounds(Particle[] particles, ReadOnlySpan<int> aliveIndices, ParticleHeading[] headings, BoundingBox line,
        Matrix worldMatrix, float? cameraOffsetOverride, out BoundingBox local, out BoundingBox world)
    {
        bool hasBounds = TryMeasureParticles(particles, aliveIndices, headings, worldMatrix, cameraOffsetOverride, out local, out world);
        if (!line.Valid())
        {
            return hasBounds;
        }

        float extent = Trails.GetExtent();
        BoundingBox localBounds = Inflate(line, extent);
        BoundingBox worldLine = Definition.SimulationSpace == ParticleSimulationSpace.Local ? line.Transform(worldMatrix) : line;
        BoundingBox worldBounds = Inflate(worldLine, extent + MathF.Abs(cameraOffsetOverride ?? Draw.CameraOffset));
        local = hasBounds ? BoundingBox.CreateMerged(local, localBounds) : localBounds;
        world = hasBounds ? BoundingBox.CreateMerged(world, worldBounds) : worldBounds;
        return true;
    }

    private static BoundingBox Inflate(BoundingBox box, float extent)
        => new(box.Min - new Vector3(extent), box.Max + new Vector3(extent));

    private bool TryMeasureParticles(Particle[] particles, ReadOnlySpan<int> aliveIndices, ParticleHeading[] headings, Matrix worldMatrix,
        float? cameraOffsetOverride, out BoundingBox measuredLocal, out BoundingBox measuredWorld)
    {
        measuredLocal = default;
        measuredWorld = default;
        if (aliveIndices.Length == 0)
        {
            return false;
        }

        BoundingBox bounds = BoundingBoxHelper.Create();
        if (Draw.RenderMode == ParticleRenderMode.Mesh)
        {
            if (MeshResources == null)
            {
                return false;
            }

            bool local = Definition.SimulationSpace == ParticleSimulationSpace.Local;
            BoundingBox localBounds = BoundingBoxHelper.Create();
            Quaternion rotation = local ? ParticleMeshResources.EmitterOrientation(worldMatrix) : Quaternion.Identity;
            bool turns = MeshStates != null;
            for (int i = 0; i < aliveIndices.Length; i++)
            {
                ref readonly Particle particle = ref particles[aliveIndices[i]];
                Vector3 worldPosition = local ? Vector3.Transform(particle.Position, worldMatrix) : particle.Position;
                if (turns)
                {
                    // The sphere that holds the model in any orientation.
                    var extent = new Vector3(MeshResources.ModelRadius * MathF.Abs(particle.Size.X));
                    bounds.ExpandBy(new BoundingBox(worldPosition - extent, worldPosition + extent));
                    if (local)
                    {
                        localBounds.ExpandBy(new BoundingBox(particle.Position - extent, particle.Position + extent));
                    }
                    continue;
                }
                Quaternion yaw = local ? ParticleMeshResources.Yaw(particle.MeshYawDegrees) : particle.WorldMeshOrientation;
                Quaternion orientation = local ? Quaternion.Concatenate(yaw, rotation) : yaw;
                bounds.ExpandBy(MeshResources.ModelBounds.Transform(ParticleMeshResources.Transform(worldPosition, orientation, particle.Size.X)));
                if (local)
                {
                    localBounds.ExpandBy(MeshResources.ModelBounds.Transform(ParticleMeshResources.Transform(particle.Position, yaw, particle.Size.X)));
                }
            }
            if (!bounds.Valid())
            {
                return false;
            }
            var cameraExtent = new Vector3(MathF.Abs(cameraOffsetOverride ?? Draw.CameraOffset));
            bounds.Min -= cameraExtent;
            bounds.Max += cameraExtent;
            measuredWorld = bounds;
            measuredLocal = local ? localBounds : bounds;
            return true;
        }

        Vector2 pivot = Draw.BillboardPivot;
        DrawModule renderer = Draw;
        bool stretched = renderer.RenderMode == ParticleRenderMode.StretchedBillboard;
        bool hasOwnWorldBounds = pivot != Vector2.Zero || stretched;
        bool localSimulation = Definition.SimulationSpace == ParticleSimulationSpace.Local;
        float cameraBias = hasOwnWorldBounds ? MathF.Abs(cameraOffsetOverride ?? Draw.CameraOffset) : 0f;
        BoundingBox billboardWorldBounds = BoundingBoxHelper.Create();
        for (int aliveIndex = 0; aliveIndex < aliveIndices.Length; aliveIndex++)
        {
            Particle particle = particles[aliveIndices[aliveIndex]];
            ParticleHeading heading = stretched ? headings[aliveIndices[aliveIndex]] : default;
            float radius = stretched
                ? float.Hypot(particle.Size.X, MathF.Max(particle.Size.Y, ParticleStretchedQuad.GetLength(renderer, particle.Size.Y, heading.Velocity.Length()))) * 0.5f
                : MathF.Max(particle.Size.X, particle.Size.Y) * 0.5f;
            Vector3 extent = new(radius, radius, radius);
            bounds.ExpandBy(particle.Position - extent);
            bounds.ExpandBy(particle.Position + extent);
            if (hasOwnWorldBounds)
            {
                Vector3 worldPosition = localSimulation ? Vector3.Transform(particle.Position, worldMatrix) : particle.Position;
                float halfWidth = (0.5f + MathF.Abs(pivot.X)) * particle.Size.X;
                float height = stretched
                    ? MathF.Max(particle.Size.Y, ParticleStretchedQuad.GetLength(renderer, particle.Size.Y, heading.GetWorldSpeed(localSimulation, worldMatrix)))
                    : particle.Size.Y;
                float halfHeight = (0.5f + MathF.Abs(pivot.Y)) * height;
                Vector3 worldExtent = new(float.Hypot(halfWidth, halfHeight) + cameraBias);
                billboardWorldBounds.ExpandBy(worldPosition - worldExtent);
                billboardWorldBounds.ExpandBy(worldPosition + worldExtent);
            }
        }

        if (!bounds.Valid())
        {
            return false;
        }

        measuredLocal = bounds;
        measuredWorld = hasOwnWorldBounds ? billboardWorldBounds : localSimulation ? bounds.Transform(worldMatrix) : bounds;
        return true;
    }

    /// <summary>
    /// Moves the live particles and the bounds of a world-space emitter by <paramref name="offset"/>, as part of an origin
    /// change (ADR-0323): velocities, ages and every other state are kept. A local-space emitter is left alone, because its
    /// particles follow <see cref="WorldMatrix"/>.
    /// </summary>
    internal void TranslateWorldSpaceParticles(Vector3 offset)
    {
        if (Definition.SimulationSpace != ParticleSimulationSpace.World)
        {
            return;
        }

        for (int aliveIndex = 0; aliveIndex < _aliveCount; aliveIndex++)
        {
            Particles[_aliveParticleIndices[aliveIndex]].Position += offset;
        }
        Trails?.Translate(offset);

        if (HasBounds)
        {
            LocalBounds = Translate(LocalBounds, offset);
            WorldBounds = Translate(WorldBounds, offset);
        }
    }

    private static BoundingBox Translate(BoundingBox box, Vector3 offset)
    {
        return new BoundingBox(box.Min + offset, box.Max + offset);
    }

    private void ResetFreeList()
    {
        _aliveCount = 0;
        _freeCount = Particles.Length;

        for (int index = 0; index < Particles.Length; index++)
        {
            _aliveParticleIndices[index] = 0;
            _freeParticleIndices[index] = Particles.Length - 1 - index;
            _aliveSlotsByParticleIndex[index] = -1;
        }
    }

    private int EmitContinuous(float previousActiveTime, float currentActiveTime)
    {
        float activeDeltaSeconds = GetActiveDeltaSeconds(previousActiveTime, currentActiveTime);
        float scaledRate = SummedRate() * _emissionScale;
        if (activeDeltaSeconds <= 0.0f || scaledRate <= 0.0f)
        {
            return 0;
        }

        _emissionAccumulator += activeDeltaSeconds * scaledRate;
        int particlesToEmit = (int)_emissionAccumulator;
        if (particlesToEmit <= 0)
        {
            return 0;
        }

        _emissionAccumulator -= particlesToEmit;
        return EmitParticles(particlesToEmit);
    }

    private int EmitBursts(float previousActiveTime, float currentActiveTime)
    {
        if (_bursts.Length == 0 || currentActiveTime < 0.0f)
        {
            return 0;
        }

        if (Looping)
        {
            float duration = Definition.Duration;
            if (duration <= 0.0f)
            {
                return 0;
            }

            int emittedCount = 0;
            float lastActiveTime = MathF.Max(0.0f, currentActiveTime);
            int firstCycleIndex = previousActiveTime <= 0.0f ? 0 : (int)MathF.Floor(previousActiveTime / duration);
            int lastCycleIndex = (int)MathF.Floor(lastActiveTime / duration);
            for (int cycleIndex = firstCycleIndex; cycleIndex <= lastCycleIndex; cycleIndex++)
            {
                emittedCount += EmitBurstsForCycle(previousActiveTime, lastActiveTime, cycleIndex * duration, duration);
            }

            return emittedCount;
        }

        float clampedCurrentTime = MathHelper.Clamp(currentActiveTime, 0.0f, Definition.Duration);
        return EmitBurstsForCycle(previousActiveTime, clampedCurrentTime, 0.0f, Definition.Duration);
    }

    private int EmitBurstsForCycle(float previousActiveTime, float currentActiveTime, float cycleStartTime, float duration)
    {
        int emittedCount = 0;
        foreach (BurstsModule module in _bursts)
        {
            List<ParticleBurst> bursts = module.Bursts;
            for (int burstIndex = 0; burstIndex < bursts.Count; burstIndex++)
            {
                ParticleBurst burst = bursts[burstIndex];
                if (burst.Time < 0.0f || burst.Time > duration)
                {
                    continue;
                }

                float triggerTime = cycleStartTime + burst.Time;
                if (!ShouldTriggerBurst(previousActiveTime, currentActiveTime, triggerTime))
                {
                    continue;
                }

                int scaledCount = (int)(burst.SampleCount(ref _random) * _emissionScale);
                if (scaledCount > 0)
                {
                    emittedCount += EmitParticles(scaledCount);
                }
            }
        }

        return emittedCount;
    }

    private float SummedRate()
    {
        float rate = 0.0f;
        foreach (RateModule module in _rates)
        {
            rate += module.Rate;
        }

        return rate;
    }

    private float GetActiveDeltaSeconds(float previousActiveTime, float currentActiveTime)
    {
        float previousTime = MathF.Max(0.0f, previousActiveTime);
        float currentTime = MathF.Max(0.0f, currentActiveTime);
        if (!Looping)
        {
            previousTime = MathHelper.Clamp(previousTime, 0.0f, Definition.Duration);
            currentTime = MathHelper.Clamp(currentTime, 0.0f, Definition.Duration);
        }

        return currentTime - previousTime;
    }

    private static bool ShouldTriggerBurst(float previousActiveTime, float currentActiveTime, float triggerTime)
    {
        if (triggerTime == 0.0f && previousActiveTime <= 0.0f)
        {
            return currentActiveTime >= 0.0f;
        }

        return triggerTime > previousActiveTime && triggerTime <= currentActiveTime;
    }

    private int EmitStep(int stepIndex, int stepsPerSecond)
    {
        int activeStep = stepIndex - (int)Math.Round(StepsOf(Definition.StartDelay, stepsPerSecond), MidpointRounding.AwayFromZero);
        if (activeStep < 0)
        {
            CycleTime = 0.0f;
            return 0;
        }

        double durationSteps = StepsOf(Definition.Duration, stepsPerSecond);
        int cycleStep = activeStep;
        int cycleLength = 0;
        if (Looping)
        {
            cycleLength = (int)Math.Max(1.0, Math.Round(durationSteps, MidpointRounding.AwayFromZero));
            CycleIndex = activeStep / cycleLength;
            cycleStep = activeStep % cycleLength;
        }
        else
        {
            CycleIndex = 0;
        }

        CycleTime = (float)(cycleStep / (double)stepsPerSecond);

        int emittedCount = 0;
        if (Looping || activeStep < durationSteps)
        {
            emittedCount += EmitContinuousStep(activeStep, stepsPerSecond);
        }

        // The last step a burst can leave at is round(duration * c), which can lie past the step the emitter stops at when the
        // duration is not on the step grid.
        if (Looping || activeStep <= Math.Round(durationSteps, MidpointRounding.AwayFromZero))
        {
            emittedCount += EmitBurstsStep(cycleStep, cycleLength, stepsPerSecond);
        }

        if (!Looping && activeStep >= durationSteps)
        {
            PlaybackState = ParticlePlaybackState.Stopped;
        }

        return emittedCount;
    }

    private int EmitContinuousStep(int activeStep, int stepsPerSecond)
    {
        double rate = SummedRate() * (double)_emissionScale;
        if (rate <= 0.0)
        {
            return 0;
        }

        double born = FloorNear((activeStep + 1) * rate / stepsPerSecond) - FloorNear(activeStep * rate / stepsPerSecond);
        return born <= 0.0 ? 0 : EmitParticles((int)Math.Min(born, int.MaxValue));
    }

    /// <param name="cycleLength">The number of steps of a cycle of a looping emitter, 0 when it does not loop.</param>
    private int EmitBurstsStep(int cycleStep, int cycleLength, int stepsPerSecond)
    {
        int emittedCount = 0;
        foreach (BurstsModule module in _bursts)
        {
            List<ParticleBurst> bursts = module.Bursts;
            for (int burstIndex = 0; burstIndex < bursts.Count; burstIndex++)
            {
                ParticleBurst burst = bursts[burstIndex];
                if (burst.Time < 0.0f || burst.Time > Definition.Duration)
                {
                    continue;
                }

                double burstStep = Math.Round(burst.Time * (double)stepsPerSecond, MidpointRounding.AwayFromZero);
                if (cycleLength > 0 && (burst.Time == Definition.Duration || burstStep >= cycleLength))
                {
                    // A burst at the cycle boundary still belongs to the cycle that ends there.
                    burstStep = cycleLength - 1;
                }

                if (burstStep != cycleStep)
                {
                    continue;
                }

                int scaledCount = (int)(burst.SampleCount(ref _random) * _emissionScale);
                if (scaledCount > 0)
                {
                    emittedCount += EmitParticles(scaledCount);
                }
            }
        }

        return emittedCount;
    }

    private void SimulateStep(int stepsPerSecond)
    {
        Trails?.AdvanceTime(1.0 / stepsPerSecond);
        _program.BeginStep(WorldMatrix, WorldEmissionRotation);
        float elapsedSeconds = 1.0f / stepsPerSecond;
        _program.Accumulate(Particles, AliveParticleIndices, elapsedSeconds, stepsPerSecond);
        int aliveIndex = 0;
        while (aliveIndex < _aliveCount)
        {
            int particleIndex = _aliveParticleIndices[aliveIndex];
            ref Particle particle = ref Particles[particleIndex];
            bool alive = _program.AdvanceStep(ref particle, particleIndex, stepsPerSecond, ref _random, out var contact);
            if (CapturedEvents is { } captured)
            {
                CaptureSimulationEvents(captured, particle.Position, alive, contact);
            }
            if (alive)
            {
                aliveIndex++;
                continue;
            }

            Kill(particleIndex);
        }
        FinishSimulation(elapsedSeconds, stepsPerSecond);
    }

    private void FinishSimulation(float elapsedSeconds, int stepsPerSecond)
    {
        _program.Finish(Particles, AliveParticleIndices, elapsedSeconds, stepsPerSecond);
        if (Trails == null)
        {
            return;
        }

        // Last, from where every pass left the particles, and in the order of the living ones.
        foreach (int particleIndex in AliveParticleIndices)
        {
            Trails.Follow(particleIndex, in Particles[particleIndex]);
        }
        Trails.DropFaded();
    }

    /// <summary>A duration in seconds as a number of steps, moved to the whole step it lies within 1e-6 s of.</summary>
    private static double StepsOf(float seconds, int stepsPerSecond)
    {
        double steps = seconds * (double)stepsPerSecond;
        double nearest = Math.Round(steps, MidpointRounding.AwayFromZero);
        return Math.Abs(steps - nearest) < StepSnapSeconds * stepsPerSecond ? nearest : steps;
    }

    private static double FloorNear(double value)
    {
        double nearest = Math.Round(value, MidpointRounding.AwayFromZero);
        return Math.Abs(value - nearest) < 1e-9 ? nearest : Math.Floor(value);
    }

    /// <summary>The number of steps a particle of <paramref name="lifetime"/> seconds lives: <c>round(lifetime * c)</c>, at least 1.</summary>
    internal static int StepsForLifetime(float lifetime, int stepsPerSecond)
    {
        double steps = Math.Round(lifetime * (double)stepsPerSecond, MidpointRounding.AwayFromZero);
        return (int)Math.Clamp(steps, 1.0, int.MaxValue);
    }

    private void ResetEmissionState()
    {
        _stepsPerSecond = 0;
        _stepIndex = -1;
        _emissionAccumulator = 0.0f;
        _random = new ParticleRandom(_randomSeed);
    }

    private void InitializeParticle(int particleIndex)
    {
        ref Particle particle = ref Particles[particleIndex];
        _program.Initialize(WorldMatrix, WorldEmissionRotation, WorldInitialVelocityRotation, ref _random, ref particle);
        if (Headings != null)
        {
            // Its orbits and radial forces give the motion of a particle from its birth: their centres must be in place.
            _program.BeginStep(WorldMatrix, WorldEmissionRotation);
        }
        _program.DrawParallelState(particleIndex, in particle, ref _random);
        if (_stepsPerSecond > 0)
        {
            particle.LifeSteps = StepsForLifetime(particle.Lifetime, _stepsPerSecond);
        }
        if (CapturedEvents is { } captured)
        {
            captured.Add(new ParticleEvent(ParticleEventKind.Birth, ToWorld(particle.Position)));
        }
    }

    private void SimulateParticles(float elapsedSeconds)
    {
        Trails?.AdvanceTime(elapsedSeconds);
        _program.BeginStep(WorldMatrix, WorldEmissionRotation);
        _program.Accumulate(Particles, AliveParticleIndices, elapsedSeconds, 0);
        int aliveIndex = 0;
        while (aliveIndex < _aliveCount)
        {
            int particleIndex = _aliveParticleIndices[aliveIndex];
            if (SimulateParticle(particleIndex, elapsedSeconds))
            {
                aliveIndex++;
            }
        }
        FinishSimulation(elapsedSeconds, 0);
    }

    private bool SimulateParticle(int particleIndex, float elapsedSeconds)
    {
        ref Particle particle = ref Particles[particleIndex];
        bool alive = _program.Advance(ref particle, particleIndex, elapsedSeconds, ref _random, out var contact);
        if (CapturedEvents is { } captured)
        {
            CaptureSimulationEvents(captured, particle.Position, alive, contact);
        }
        if (!alive)
        {
            Kill(particleIndex);
            return false;
        }
        return true;
    }

    private void CaptureSimulationEvents(ParticleEventBuffer captured, Vector3 position, bool alive, ParticleGroundContact contact)
    {
        if (contact.Ordinal != 0)
        {
            captured.Add(new ParticleEvent(ParticleEventKind.Contact, contact.Position, contact.Ordinal));
        }
        if (!alive)
        {
            var cause = contact.Ordinal == 0 ? ParticleDeathCause.Lifetime : ParticleDeathCause.Contact;
            captured.Add(new ParticleEvent(ParticleEventKind.Death, ToWorld(position), DeathCause: cause));
        }
    }

    private Vector3 ToWorld(Vector3 position)
        => Definition.SimulationSpace == ParticleSimulationSpace.World ? position : Vector3.Transform(position, WorldMatrix);

    /// <summary>
    /// The cell of the sheet a particle shows at <paramref name="ageSeconds"/>: the frame of the sequence, after
    /// <paramref name="row"/> whole rows in a single row animation (ADR-0384).
    /// </summary>
    internal static int ResolveFlipbookFrame(FlipbookModule flipbook, int startFrame, float ageSeconds, float normalizedLifetime, int row = 0)
        => RowCell(flipbook, row, ResolveSequenceFrame(flipbook, startFrame, ageSeconds, normalizedLifetime));

    private static int ResolveSequenceFrame(FlipbookModule flipbook, int startFrame, float ageSeconds, float normalizedLifetime)
    {
        if (flipbook == null)
        {
            return 0;
        }

        int frameCount = flipbook.EffectiveFrameCount;
        if (frameCount <= 1)
        {
            return 0;
        }

        int startFrameOffset = NormalizeFrame(startFrame, frameCount);
        if (flipbook.FramesPerSecond > 0.0f)
        {
            float safeAgeSeconds = float.IsNaN(ageSeconds) || float.IsInfinity(ageSeconds)
                ? 0.0f
                : MathF.Max(0.0f, ageSeconds);
            int frameAdvance = (int)MathF.Floor(safeAgeSeconds * flipbook.FramesPerSecond);
            return NormalizeFrame(startFrameOffset + frameAdvance, frameCount);
        }

        return ResolveFlipbookFrameFromCurve(flipbook, frameCount, startFrameOffset, normalizedLifetime);
    }

    /// <summary>
    /// The flipbook frame of a particle that has lived <paramref name="ageSteps"/> whole steps of a clock of
    /// <paramref name="stepsPerSecond"/>: with frames per second, <c>floor(ageSteps * fps / stepsPerSecond)</c> frames after the
    /// first (to 1e-9), otherwise the frame curve at the normalized lifetime; after <paramref name="row"/> whole rows in a single
    /// row animation (ADR-0384).
    /// </summary>
    internal static int ResolveFlipbookFrameStep(FlipbookModule flipbook, int startFrame, int ageSteps, int stepsPerSecond, float normalizedLifetime, int row = 0)
        => RowCell(flipbook, row, ResolveSequenceFrameStep(flipbook, startFrame, ageSteps, stepsPerSecond, normalizedLifetime));

    private static int ResolveSequenceFrameStep(FlipbookModule flipbook, int startFrame, int ageSteps, int stepsPerSecond, float normalizedLifetime)
    {
        if (flipbook == null)
        {
            return 0;
        }

        int frameCount = flipbook.EffectiveFrameCount;
        if (frameCount <= 1)
        {
            return 0;
        }

        int startFrameOffset = NormalizeFrame(startFrame, frameCount);
        if (flipbook.FramesPerSecond > 0.0f)
        {
            double frameAdvance = FloorNear(ageSteps * (double)flipbook.FramesPerSecond / stepsPerSecond);
            return NormalizeFrame(startFrameOffset + (int)(frameAdvance % frameCount), frameCount);
        }

        return ResolveFlipbookFrameFromCurve(flipbook, frameCount, startFrameOffset, normalizedLifetime);
    }

    // A single row plays the frames of one row: the cell is row × columns + frame. The whole sheet ignores the row.
    private static int RowCell(FlipbookModule flipbook, int row, int frame)
        => flipbook?.Animation == ParticleFlipbookAnimation.SingleRow
            ? Math.Clamp(row, 0, Math.Max(1, flipbook.Rows) - 1) * Math.Max(1, flipbook.Columns) + frame
            : frame;

    private static int ResolveFlipbookFrameFromCurve(FlipbookModule flipbook, int frameCount, int startFrameOffset, float normalizedLifetime)
    {
        float curveValue = flipbook.FrameOverLifetime?.Evaluate(normalizedLifetime) ?? 0.0f;
        if (float.IsNaN(curveValue) || float.IsInfinity(curveValue))
        {
            curveValue = 0.0f;
        }

        int curveFrame = (int)MathF.Floor(MathHelper.Clamp(curveValue, 0.0f, 1.0f) * frameCount);
        if (curveFrame >= frameCount)
        {
            curveFrame = frameCount - 1;
        }

        return Math.Clamp(startFrameOffset + curveFrame, 0, frameCount - 1);
    }

    private static int NormalizeFrame(int frame, int frameCount)
    {
        int normalizedFrame = frame % frameCount;
        return normalizedFrame < 0 ? normalizedFrame + frameCount : normalizedFrame;
    }

    private void ResetBounds()
    {
        HasBounds = false;
        LocalBounds = default;
        WorldBounds = default;
    }
}