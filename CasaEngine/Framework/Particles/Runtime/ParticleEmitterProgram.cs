using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Runtime;

/// <summary>What a pass reads of one step: the particles it runs over, by their slot in the emitter.</summary>
internal readonly ref struct ParticlePassContext(Particle[] particles, ReadOnlySpan<int> indices, float seconds, int stepsPerSecond)
{
    public Particle[] Particles { get; } = particles;
    public ReadOnlySpan<int> Indices { get; } = indices;
    public float Seconds { get; } = seconds;

    /// <summary>The steps per second of a stepped playback; 0 for a playback by elapsed time.</summary>
    public int StepsPerSecond { get; } = stepsPerSecond;
}

/// <summary>One piece of the work of a step over many particles: one virtual call a step, none a particle (ADR-0656).</summary>
internal abstract class ParticlePass
{
    public abstract void Run(ParticleEmitterProgram program, in ParticlePassContext context);
}

/// <summary>
/// An emitter compiled into passes (ADR-0656). A step runs: one pass per force that accelerates, into one reserved array; one
/// single loop that ages, moves, meets the ground and dies (<see cref="Advance"/>), in the order that keeps the living
/// particles and the random sequence as they were; then one pass per later piece of work over the survivors. The settings are
/// read from the definition at each step. What depends on the forces and the renderer type (force, motion, heading and mesh
/// passes) is decided once, here.
/// </summary>
internal sealed class ParticleEmitterProgram
{
    private readonly ParticleEmitterDefinition _definition;
    private readonly ParticleForceField _forces;

    /// <summary>The rotation of the mesh particles, or null for an emitter that does not use it.</summary>
    internal ParticleMeshMotion MeshMotion { get; }

    /// <summary>The motion of each particle, by slot, or null for an emitter that does not draw its particles along it.</summary>
    internal ParticleHeading[] Headings { get; }

    // The enabled modules of the stack, read once here.
    private readonly ParticleModule _particle;
    private readonly ShapeModule _shape;
    private readonly AddVelocityModule[] _velocityAdds;
    private readonly FlipModule _flip;
    private readonly MeshRotationModule _meshRotation;
    private readonly DrawModule _draw;
    private readonly FlipbookModule _flipbook;
    private readonly GravityModule[] _gravities;
    private readonly DragModule _drag;
    private readonly SpeedOverLifeModule[] _speeds;
    private readonly GroundModule _ground;
    private readonly DampingModule _damping;
    private readonly SizeOverLifeModule[] _sizes;
    private readonly ColorOverLifeModule[] _colors;
    private readonly AlphaOverLifeModule[] _alphas;

    // What a step accelerates by without a gravity: -0 on Y, as the product of the default gravity and factor of a file.
    private static readonly Vector3 NoGravity = new(0.0f, -0.0f, 0.0f);

    // Where an emitter without a shape module places its particles. Never changed.
    private static readonly ShapeModule PointShape = new();

    private readonly ParticlePass[] _forcePasses;
    private readonly ParticlePass[] _laterPasses;

    // Kept by slot between the loop and the passes: the sum of the accelerating forces, the relative ages of the step and
    // whether the particle touched the ground in it.
    private readonly Vector3[] _accelerations;
    private readonly float[] _fromLife;
    private readonly float[] _toLife;
    private readonly bool[] _touched;

    // The direction of the emission of the last particle initialized, in the space of the simulation.
    private Vector3 _emissionDirection;

    /// <param name="definition">The emitter, whose settings of its own are read while playing.</param>
    /// <param name="stack">The emitter whose modules are compiled: <paramref name="definition"/>, or the one of the instance
    /// when parameters are bound (ADR-0657).</param>
    public ParticleEmitterProgram(ParticleEmitterDefinition definition, ParticleEmitterDefinition stack = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        _definition = definition;
        stack ??= definition;
        _particle = stack.FindModule<ParticleModule>();
        _shape = stack.FindEnabled<ShapeModule>();
        _velocityAdds = stack.GetEnabled<AddVelocityModule>();
        _flip = stack.FindEnabled<FlipModule>();
        _meshRotation = stack.FindEnabled<MeshRotationModule>();
        _draw = stack.Draw;
        _flipbook = stack.FindEnabled<FlipbookModule>();
        _gravities = stack.GetEnabled<GravityModule>();
        _drag = stack.FindEnabled<DragModule>();
        _speeds = stack.GetEnabled<SpeedOverLifeModule>();
        _ground = stack.FindEnabled<GroundModule>();
        _damping = stack.FindEnabled<DampingModule>();
        _sizes = stack.GetEnabled<SizeOverLifeModule>();
        _colors = stack.GetEnabled<ColorOverLifeModule>();
        _alphas = stack.GetEnabled<AlphaOverLifeModule>();
        ForceModule[] forces = stack.GetEnabled<ForceModule>();
        if (forces.Length > 0)
        {
            _forces = new ParticleForceField(forces, definition.MaxParticles);
        }
        MeshMotion = ParticleMeshMotion.Create(definition, stack);
        if (_draw is { RenderMode: ParticleRenderMode.Mesh, MeshAlignment: ParticleMeshAlignment.Velocity }
            or { RenderMode: ParticleRenderMode.StretchedBillboard })
        {
            Headings = new ParticleHeading[definition.MaxParticles];
        }

        _fromLife = new float[definition.MaxParticles];
        _toLife = new float[definition.MaxParticles];
        _forcePasses = CompileForcePasses(forces);
        if (_forcePasses.Length > 0)
        {
            _accelerations = new Vector3[definition.MaxParticles];
        }

        if (MeshMotion != null)
        {
            _touched = new bool[definition.MaxParticles];
        }

        _laterPasses = CompileLaterPasses();
    }

    private static ParticlePass[] CompileForcePasses(ForceModule[] forces)
    {
        var passes = new List<ParticlePass>();
        for (int index = 0; index < forces.Length; index++)
        {
            if (!forces[index].IsMotion)
            {
                passes.Add(new ForcePass(index));
            }
        }

        return passes.ToArray();
    }

    // A setting that changes nothing keeps its pass, idle: it may be changed while the emitter plays.
    private ParticlePass[] CompileLaterPasses()
    {
        var passes = new List<ParticlePass>();
        if (_forces is { HasMotions: true })
        {
            passes.Add(new MotionPass());
        }

        if (_damping != null)
        {
            passes.Add(new DampingPass());
        }

        if (Headings != null)
        {
            passes.Add(new HeadingPass());
        }

        if (MeshMotion != null)
        {
            passes.Add(new MeshPass());
        }

        if (_sizes.Length > 0)
        {
            passes.Add(new SizePass());
        }

        if (_colors.Length > 0)
        {
            passes.Add(new ColorPass());
        }

        if (_alphas.Length > 0 || _colors.Length > 0)
        {
            passes.Add(new AlphaPass());
        }

        if (_flipbook != null)
        {
            passes.Add(new FlipbookPass());
        }

        return passes.ToArray();
    }

    /// <summary>Reads the parameters into the modules of the instance, at the start of a step.</summary>
    internal void ApplyParameters(ParticleModuleBinder binder) => binder.Apply(_forces);

    /// <summary>Places what a step reads from the matrix of the emitter; called once before the particles of the step.</summary>
    internal void BeginStep(Matrix worldMatrix, Quaternion? worldEmissionRotation)
    {
        if (_forces != null && _definition.SimulationSpace == ParticleSimulationSpace.World)
        {
            _forces.Place(worldMatrix, worldEmissionRotation);
        }
        else if (_forces is { HasWorldDirections: true })
        {
            _forces.PlaceWorldDirections(worldMatrix);
        }
    }

    /// <summary>Draws what is kept beside a particle, after every draw of <c>Initialize</c>, so that the older draws do not move.</summary>
    internal void DrawParallelState(int particleIndex, in Particle particle, ref ParticleRandom random)
    {
        _forces?.Draw(particleIndex, ref random);
        MeshMotion?.Initialize(particleIndex, in particle, ref random);
        if (Headings != null)
        {
            Headings[particleIndex] = new ParticleHeading { Direction = _emissionDirection };
            UpdateHeading(particleIndex, in particle, 0f);
        }
    }

    /// <summary>Reads how the particle moves from its place, its velocity and its forces at the relative age <paramref name="life"/>.</summary>
    internal void UpdateHeading(int particleIndex, in Particle particle, float life)
    {
        if (Headings == null)
        {
            return;
        }

        Vector3 velocity = particle.Velocity * SpeedFactor(life);
        if (_forces is { HasMotions: true })
        {
            Vector3 motion = _forces.GetMotionVelocity(particleIndex, particle.Position, life);
            if (particle.Grounded)
            {
                motion.Y = 0f;
            }

            velocity += motion;
        }

        Headings[particleIndex].Set(velocity);
    }

    public void Initialize(Matrix worldMatrix, ref ParticleRandom random, ref Particle particle)
        => Initialize(worldMatrix, null, ref random, ref particle);

    internal void Initialize(Matrix worldMatrix, Quaternion? worldEmissionRotation, ref ParticleRandom random, ref Particle particle)
        => Initialize(worldMatrix, worldEmissionRotation, null, ref random, ref particle);

    internal void Initialize(Matrix worldMatrix, Quaternion? worldEmissionRotation, Quaternion? worldInitialVelocityRotation,
        ref ParticleRandom random, ref Particle particle)
    {
        ParticleShapeSampler.Sample(_shape ?? PointShape, ref random, out Vector3 localPosition, out Vector3 direction);

        ParticleModule born = _particle;
        float lifetime = born.Lifetime.Sample(ref random);
        float speed = born.Speed.Sample(ref random);
        Vector2 size;
        if (born.UniformSize)
        {
            Vector2Range sizeRange = born.Size;
            size = Vector2.Lerp(sizeRange.Min, sizeRange.Max, random.NextFloat01());
        }
        else
        {
            size = born.Size.Sample(ref random);
        }

        Color startColor = born.StartColor.Evaluate(0.0f);

        Quaternion? velocityRotation = worldInitialVelocityRotation ?? worldEmissionRotation;
        if (_definition.SimulationSpace == ParticleSimulationSpace.World)
        {
            localPosition = Vector3.Transform(localPosition, worldMatrix);
            direction = velocityRotation is { } rotation
                ? Vector3.Transform(direction, rotation)
                : NormalizeOrFallback(Vector3.TransformNormal(direction, worldMatrix), direction);
        }
        _emissionDirection = direction;

        particle.Age = 0.0f;
        particle.Lifetime = MathF.Max(0.0001f, lifetime);
        particle.Position = localPosition;
        particle.InitialVelocity = direction * speed;
        particle.Velocity = particle.InitialVelocity;
        particle.StartSize = size;
        particle.Rotation = MathHelper.ToRadians(born.Rotation.Sample(ref random));
        particle.AngularVelocity = MathHelper.ToRadians(born.AngularVelocity.Sample(ref random));
        particle.StartColor = startColor;
        ApplyLifetimeCurves(ref particle, 0.0f);

        FlipbookModule flipbook = _flipbook;
        particle.FlipbookStartFrame = flipbook != null && flipbook.RandomStartFrame
            ? random.NextInt(0, flipbook.EffectiveFrameCount - 1)
            : 0;

        // Drawn last and only for a probability above 0, so an emitter without flips keeps the random sequence it always had.
        FlipModule flip = _flip;
        if (flip != null)
        {
            particle.FlipX = flip.XProbability > 0.0f && random.NextFloat01() < flip.XProbability;
            particle.FlipY = flip.YProbability > 0.0f && random.NextFloat01() < flip.YProbability;
        }

        // Keep the legacy draw order and skip the zero range unless a grid explicitly overrides an axis.
        foreach (AddVelocityModule velocity in _velocityAdds)
        {
            Vector3Range velocityAdd = velocity.Velocity;
            bool useVelocityGrid = velocity.HasGrid;
            if (velocityAdd.IsZero && !useVelocityGrid)
            {
                continue;
            }

            Vector3 added = useVelocityGrid
                ? new Vector3(
                    velocity.XGrid?.Sample(ref random) ?? random.NextFloat(velocityAdd.Min.X, velocityAdd.Max.X),
                    velocity.YGrid?.Sample(ref random) ?? random.NextFloat(velocityAdd.Min.Y, velocityAdd.Max.Y),
                    velocity.ZGrid?.Sample(ref random) ?? random.NextFloat(velocityAdd.Min.Z, velocityAdd.Max.Z))
                : velocityAdd.Sample(ref random);
            if (_definition.SimulationSpace == ParticleSimulationSpace.World)
            {
                added = velocityRotation is { } rotation
                    ? Vector3.Transform(added, rotation)
                    : RotateWithoutScale(added, worldMatrix);
            }

            particle.InitialVelocity += added;
            particle.Velocity = particle.InitialVelocity;
        }

        particle.MeshYawDegrees = _meshRotation?.YawDegrees?.Sample(ref random) ?? 0.0f;
        if (_draw.RenderMode == ParticleRenderMode.Mesh
            && _definition.SimulationSpace == ParticleSimulationSpace.World)
        {
            Quaternion emitterOrientation = worldEmissionRotation ?? ParticleMeshResources.EmitterOrientation(worldMatrix);
            // The yaw of a particle that keeps its own rotation is the start of that rotation.
            particle.WorldMeshOrientation = MeshMotion != null
                ? emitterOrientation
                : Quaternion.Concatenate(ParticleMeshResources.Yaw(particle.MeshYawDegrees), emitterOrientation);
        }

        // Drawn after every other draw (ADR-0384), so an emitter without a random row keeps the random sequence it always had.
        particle.FlipbookRow = flipbook == null || flipbook.Animation != ParticleFlipbookAnimation.SingleRow
            ? 0
            : flipbook.DrawsRandomRow ? random.NextInt(0, Math.Max(1, flipbook.Rows) - 1) : flipbook.Row;
        particle.FlipbookFrame = ParticleEmitterRuntime.ResolveFlipbookFrame(flipbook, particle.FlipbookStartFrame, particle.Age, 0.0f, particle.FlipbookRow);
    }

    /// <summary>
    /// Turns <paramref name="value"/> by the rotation part of <paramref name="matrix"/>: each row of its upper 3x3 block is
    /// normalized, which removes the scale (a row that has no length is left as the identity row).
    /// </summary>
    internal static Vector3 RotateWithoutScale(Vector3 value, Matrix matrix)
    {
        Vector3 right = NormalizeOrFallback(new Vector3(matrix.M11, matrix.M12, matrix.M13), Vector3.UnitX);
        Vector3 up = NormalizeOrFallback(new Vector3(matrix.M21, matrix.M22, matrix.M23), Vector3.UnitY);
        Vector3 backward = NormalizeOrFallback(new Vector3(matrix.M31, matrix.M32, matrix.M33), Vector3.UnitZ);
        return right * value.X + up * value.Y + backward * value.Z;
    }

    /// <summary>Sums the accelerating forces of the step of every particle, before <see cref="Advance"/> moves any.</summary>
    public void Accumulate(Particle[] particles, ReadOnlySpan<int> indices, float elapsedSeconds, int stepsPerSecond)
    {
        if (_forcePasses.Length == 0)
        {
            return;
        }

        foreach (int particleIndex in indices)
        {
            ref Particle particle = ref particles[particleIndex];
            _accelerations[particleIndex] = Vector3.Zero;
            if (stepsPerSecond > 0)
            {
                ResolveLifeSteps(ref particle, stepsPerSecond);
                int age = particle.AgeSteps + 1;
                _fromLife[particleIndex] = (age - 1f) / particle.LifeSteps;
                _toLife[particleIndex] = (float)age / particle.LifeSteps;
            }
            else
            {
                _fromLife[particleIndex] = particle.Age / particle.Lifetime;
                _toLife[particleIndex] = MathHelper.Clamp((particle.Age + elapsedSeconds) / particle.Lifetime, 0.0f, 1.0f);
            }
        }

        var context = new ParticlePassContext(particles, indices, elapsedSeconds, stepsPerSecond);
        foreach (ParticlePass pass in _forcePasses)
        {
            pass.Run(this, in context);
        }
    }

    /// <summary>Ages and moves one particle by <paramref name="elapsedSeconds"/>; false when it dies.</summary>
    public bool Advance(ref Particle particle, int particleIndex, float elapsedSeconds, ref ParticleRandom random, out ParticleGroundContact contact)
    {
        contact = default;
        float previousAge = particle.Age;
        particle.Age += elapsedSeconds;
        if (particle.Age >= particle.Lifetime)
        {
            return false;
        }

        float normalizedLifetime = MathHelper.Clamp(particle.Age / particle.Lifetime, 0.0f, 1.0f);
        _fromLife[particleIndex] = previousAge / particle.Lifetime;
        _toLife[particleIndex] = normalizedLifetime;
        return Integrate(ref particle, particleIndex, elapsedSeconds, ref random, out contact);
    }

    /// <summary>
    /// Advances a particle by one whole step of a clock of <paramref name="stepsPerSecond"/> steps per second. Its age and its
    /// life are whole numbers of steps (<c>round(life * stepsPerSecond)</c>, at least 1), so it lives for exactly
    /// <see cref="Particle.LifeSteps"/> steps; its flipbook frame is <c>floor(ageSteps * fps / stepsPerSecond)</c>.
    /// </summary>
    public bool AdvanceStep(ref Particle particle, int particleIndex, int stepsPerSecond, ref ParticleRandom random, out ParticleGroundContact contact)
    {
        contact = default;
        ResolveLifeSteps(ref particle, stepsPerSecond);

        particle.AgeSteps++;
        if (particle.AgeSteps >= particle.LifeSteps)
        {
            return false;
        }

        particle.Age = (float)(particle.AgeSteps / (double)stepsPerSecond);
        _fromLife[particleIndex] = (particle.AgeSteps - 1f) / particle.LifeSteps;
        _toLife[particleIndex] = (float)particle.AgeSteps / particle.LifeSteps;
        return Integrate(ref particle, particleIndex, 1.0f / stepsPerSecond, ref random, out contact);
    }

    /// <summary>Runs the passes that follow the move over the particles that survived it.</summary>
    public void Finish(Particle[] particles, ReadOnlySpan<int> indices, float elapsedSeconds, int stepsPerSecond)
    {
        var context = new ParticlePassContext(particles, indices, elapsedSeconds, stepsPerSecond);
        foreach (ParticlePass pass in _laterPasses)
        {
            pass.Run(this, in context);
        }
    }

    private static void ResolveLifeSteps(ref Particle particle, int stepsPerSecond)
    {
        if (particle.LifeSteps <= 0)
        {
            particle.LifeSteps = ParticleEmitterRuntime.StepsForLifetime(particle.Lifetime, stepsPerSecond);
        }
    }

    private bool Integrate(ref Particle particle, int particleIndex, float elapsedSeconds, ref ParticleRandom random,
        out ParticleGroundContact contact)
    {
        float previousNormalizedLifetime = _fromLife[particleIndex];
        float normalizedLifetime = _toLife[particleIndex];
        Vector3 acceleration = NoGravity;
        if (_gravities.Length > 0)
        {
            acceleration = _gravities[0].Acceleration;
            for (int index = 1; index < _gravities.Length; index++)
            {
                acceleration += _gravities[index].Acceleration;
            }
        }

        if (_accelerations != null)
        {
            // Kept out of the sum of the forces: g + (f1 + f2) and (g + f1) + f2 do not have the same bits.
            acceleration += _accelerations[particleIndex];
        }

        Vector3 velocityBeforeForces = particle.Velocity;
        particle.Velocity += acceleration * elapsedSeconds;

        float drag = _drag?.Drag ?? 0.0f;
        float kept = 1.0f;
        if (drag > 0.0f)
        {
            kept = MathF.Max(0.0f, 1.0f - drag * elapsedSeconds);
            particle.Velocity *= kept;
        }

        float velocityScale = SpeedFactor(normalizedLifetime);
        contact = default;
        if (_ground is not { } collision)
        {
            particle.Position += particle.Velocity * velocityScale * elapsedSeconds;
            if (_forces is { HasDirections: true })
            {
                // Not with a ground: its bounces rely on the integration of the gravity (ADR-0548).
                particle.Position -= _forces.GetDirectionalExcess(particleIndex, elapsedSeconds, previousNormalizedLifetime, normalizedLifetime)
                    * (kept * velocityScale);
            }
        }
        else if (!MoveAgainstGround(ref particle, collision, elapsedSeconds, velocityScale,
            acceleration, drag, velocityBeforeForces, ref random, out contact))
        {
            return false;
        }

        if (_touched != null)
        {
            _touched[particleIndex] = contact.Ordinal != 0;
        }

        particle.Rotation += particle.AngularVelocity * elapsedSeconds;
        return true;
    }

    /// <summary>
    /// A pass over a value a particle is born with. It is idle while its setting has never changed anything, the birth values
    /// being already right; from the first step where it does, it runs at every step, so that a setting changed back is followed.
    /// </summary>
    private abstract class LifetimePass : ParticlePass
    {
        private bool _awake;

        protected abstract bool ChangesNothing(ParticleEmitterProgram program);

        protected abstract void Apply(ParticleEmitterProgram program, in ParticlePassContext context);

        public sealed override void Run(ParticleEmitterProgram program, in ParticlePassContext context)
        {
            if (!_awake && ChangesNothing(program))
            {
                return;
            }

            _awake = true;
            Apply(program, in context);
        }
    }

    private sealed class ForcePass(int force) : ParticlePass
    {
        public override void Run(ParticleEmitterProgram program, in ParticlePassContext context)
            => program._forces.Accumulate(force, context.Particles, context.Indices, program._accelerations, program._fromLife, program._toLife);
    }

    // Orbits and radial forces, which move the particle after it moved (ADR-0548).
    private sealed class MotionPass : ParticlePass
    {
        public override void Run(ParticleEmitterProgram program, in ParticlePassContext context)
        {
            foreach (int particleIndex in context.Indices)
            {
                ref Particle particle = ref context.Particles[particleIndex];
                Vector3 moved = program._forces.Move(particleIndex, particle.Position, context.Seconds, program._fromLife[particleIndex], program._toLife[particleIndex]);
                if (program._ground is { } ground)
                {
                    // A particle on the ground slides on it; another one stops at the ground and touches it at the next step.
                    moved.Y = particle.Grounded || particle.PendingGroundImpactVelocity != null
                        ? particle.Position.Y
                        : MathF.Max(moved.Y, ground.GroundHeight);
                }

                particle.Position = moved;
            }
        }
    }

    // After the move, so a particle born with a velocity v moves by v on its first step and by v * exp(-k * dt) on the next.
    private sealed class DampingPass : ParticlePass
    {
        public override void Run(ParticleEmitterProgram program, in ParticlePassContext context)
        {
            Vector3 damping = program._damping.Damping;
            if (damping == Vector3.Zero)
            {
                return;
            }

            float x = damping.X > 0.0f ? MathF.Exp(-damping.X * context.Seconds) : 1.0f;
            float y = damping.Y > 0.0f ? MathF.Exp(-damping.Y * context.Seconds) : 1.0f;
            float z = damping.Z > 0.0f ? MathF.Exp(-damping.Z * context.Seconds) : 1.0f;
            foreach (int particleIndex in context.Indices)
            {
                ref Vector3 velocity = ref context.Particles[particleIndex].Velocity;
                velocity.X *= x;
                velocity.Y *= y;
                velocity.Z *= z;
            }
        }
    }

    private sealed class HeadingPass : ParticlePass
    {
        public override void Run(ParticleEmitterProgram program, in ParticlePassContext context)
        {
            foreach (int particleIndex in context.Indices)
            {
                program.UpdateHeading(particleIndex, in context.Particles[particleIndex], program._toLife[particleIndex]);
            }
        }
    }

    private sealed class MeshPass : ParticlePass
    {
        public override void Run(ParticleEmitterProgram program, in ParticlePassContext context)
        {
            foreach (int particleIndex in context.Indices)
            {
                ref Particle particle = ref context.Particles[particleIndex];
                program.MeshMotion.Turn(particleIndex, context.Seconds, program._fromLife[particleIndex], program._toLife[particleIndex]);
                program.MeshMotion.Touch(particleIndex, program._touched[particleIndex], rests: particle.Grounded && particle.Velocity.Y <= 0f);
            }
        }
    }

    private sealed class SizePass : LifetimePass
    {
        protected override bool ChangesNothing(ParticleEmitterProgram program)
        {
            foreach (SizeOverLifeModule size in program._sizes)
            {
                if (size.Curve is not { IsOne: true })
                {
                    return false;
                }
            }

            return true;
        }

        protected override void Apply(ParticleEmitterProgram program, in ParticlePassContext context)
        {
            float[] lives = program._toLife;
            FloatCurve curve = program._sizes[0].Curve;
            foreach (int particleIndex in context.Indices)
            {
                ref Particle particle = ref context.Particles[particleIndex];
                particle.Size = particle.StartSize * curve.Evaluate(lives[particleIndex]);
            }

            for (int module = 1; module < program._sizes.Length; module++)
            {
                curve = program._sizes[module].Curve;
                foreach (int particleIndex in context.Indices)
                {
                    context.Particles[particleIndex].Size *= curve.Evaluate(lives[particleIndex]);
                }
            }
        }
    }

    private sealed class ColorPass : LifetimePass
    {
        protected override bool ChangesNothing(ParticleEmitterProgram program)
            => program.ColorsAreWhite();

        protected override void Apply(ParticleEmitterProgram program, in ParticlePassContext context)
        {
            float startIntensity = program._particle.StartColor.EvaluateIntensity(0.0f);
            float[] lives = program._toLife;
            ColorGradient gradient = program._colors[0].Gradient;
            foreach (int particleIndex in context.Indices)
            {
                ref Particle particle = ref context.Particles[particleIndex];
                float life = lives[particleIndex];
                particle.Color = MultiplyColors(particle.StartColor, gradient.Evaluate(life));
                particle.ColorIntensity = startIntensity * gradient.EvaluateIntensity(life);
            }

            for (int module = 1; module < program._colors.Length; module++)
            {
                gradient = program._colors[module].Gradient;
                foreach (int particleIndex in context.Indices)
                {
                    ref Particle particle = ref context.Particles[particleIndex];
                    float life = lives[particleIndex];
                    particle.Color = MultiplyColors(particle.Color, gradient.Evaluate(life));
                    particle.ColorIntensity *= gradient.EvaluateIntensity(life);
                }
            }
        }
    }

    // After the colour: the opacity is the alpha of the colour times its curve.
    private sealed class AlphaPass : LifetimePass
    {
        protected override bool ChangesNothing(ParticleEmitterProgram program)
        {
            foreach (AlphaOverLifeModule alpha in program._alphas)
            {
                if (alpha.Curve is not { IsOne: true })
                {
                    return false;
                }
            }

            return program.ColorsAreWhite();
        }

        protected override void Apply(ParticleEmitterProgram program, in ParticlePassContext context)
        {
            float[] lives = program._toLife;
            // Without an alpha module the opacity is that of the colour.
            FloatCurve curve = program._alphas.Length > 0 ? program._alphas[0].Curve : null;
            foreach (int particleIndex in context.Indices)
            {
                ref Particle particle = ref context.Particles[particleIndex];
                particle.Alpha = (particle.Color.A / 255.0f) * (curve?.Evaluate(lives[particleIndex]) ?? 1.0f);
            }

            for (int module = 1; module < program._alphas.Length; module++)
            {
                curve = program._alphas[module].Curve;
                foreach (int particleIndex in context.Indices)
                {
                    context.Particles[particleIndex].Alpha *= curve.Evaluate(lives[particleIndex]);
                }
            }
        }
    }

    private sealed class FlipbookPass : LifetimePass
    {
        protected override bool ChangesNothing(ParticleEmitterProgram program)
            => program._flipbook is not { EffectiveFrameCount: > 1 };

        protected override void Apply(ParticleEmitterProgram program, in ParticlePassContext context)
        {
            FlipbookModule flipbook = program._flipbook;
            foreach (int particleIndex in context.Indices)
            {
                ref Particle particle = ref context.Particles[particleIndex];
                float life = program._toLife[particleIndex];
                particle.FlipbookFrame = context.StepsPerSecond > 0
                    ? ParticleEmitterRuntime.ResolveFlipbookFrameStep(flipbook, particle.FlipbookStartFrame, particle.AgeSteps, context.StepsPerSecond, life, particle.FlipbookRow)
                    : ParticleEmitterRuntime.ResolveFlipbookFrame(flipbook, particle.FlipbookStartFrame, particle.Age, life, particle.FlipbookRow);
            }
        }
    }

    /// <summary>
    /// The size, the colour, the intensity and the opacity of a particle at a relative age: its start values times its curves. A birth
    /// (age 0) and an update both read them here (ADR-0460).
    /// </summary>
    private void ApplyLifetimeCurves(ref Particle particle, float normalizedLifetime)
    {
        particle.Size = particle.StartSize * SizeFactor(normalizedLifetime);
        ApplyColors(ref particle, _particle.StartColor.EvaluateIntensity(0.0f), normalizedLifetime);
        particle.Alpha = (particle.Color.A / 255.0f) * AlphaFactor(normalizedLifetime);
    }

    // The curves of one type multiply; without a module the factor is 1.
    private float SpeedFactor(float life)
    {
        if (_speeds.Length == 1)
        {
            return _speeds[0].Curve.Evaluate(life);
        }

        float factor = 1.0f;
        for (int index = 0; index < _speeds.Length; index++)
        {
            factor *= _speeds[index].Curve.Evaluate(life);
        }

        return factor;
    }

    private float SizeFactor(float life)
    {
        float factor = 1.0f;
        for (int index = 0; index < _sizes.Length; index++)
        {
            factor *= _sizes[index].Curve.Evaluate(life);
        }

        return factor;
    }

    private float AlphaFactor(float life)
    {
        float factor = 1.0f;
        for (int index = 0; index < _alphas.Length; index++)
        {
            factor *= _alphas[index].Curve.Evaluate(life);
        }

        return factor;
    }

    private void ApplyColors(ref Particle particle, float startIntensity, float life)
    {
        Color color = particle.StartColor;
        float intensity = startIntensity;
        for (int index = 0; index < _colors.Length; index++)
        {
            ColorGradient gradient = _colors[index].Gradient;
            color = MultiplyColors(color, gradient.Evaluate(life));
            intensity *= gradient.EvaluateIntensity(life);
        }

        particle.Color = color;
        particle.ColorIntensity = intensity;
    }

    private bool ColorsAreWhite()
    {
        foreach (ColorOverLifeModule color in _colors)
        {
            if (color.Gradient is not { IsWhite: true })
            {
                return false;
            }
        }

        return true;
    }

    private static bool MoveAgainstGround(ref Particle particle, GroundModule collision, float elapsedSeconds,
        float velocityScale, Vector3 acceleration, float drag, Vector3 velocityBeforeForces, ref ParticleRandom random,
        out ParticleGroundContact contact)
    {
        contact = default;
        float height = collision.GroundHeight;
        if (collision.RestSpeed is { } pendingRestSpeed && particle.PendingGroundImpactVelocity is { } pendingVelocity)
        {
            particle.PendingGroundImpactVelocity = null;
            return ResolveExplicitImpact(ref particle, collision, pendingRestSpeed, particle.Position, pendingVelocity,
                elapsedSeconds, velocityScale, acceleration, drag, ref random, out contact);
        }

        Vector3 start = particle.Position;
        if (start.Y > height)
        {
            particle.Grounded = false;
        }
        start.Y = MathF.Max(start.Y, height);
        Vector3 move = particle.Velocity * velocityScale * elapsedSeconds;
        Vector3 end = start + move;
        if (end.Y > height)
        {
            particle.Grounded = false;
        }
        else if (!particle.Grounded && start.Y == height && particle.GroundContactCount > 0 && velocityBeforeForces.Y > 0f
            && collision.RestSpeed is { } takeoffRestSpeed)
        {
            // A rebound at the previous step boundary has not had time to separate yet.
            if (velocityScale == 0f)
            {
                particle.Position = start;
                particle.Velocity = velocityBeforeForces;
                return true;
            }

            double returnTime = GroundReturnTime(velocityBeforeForces.Y, acceleration.Y);
            if (returnTime <= elapsedSeconds)
            {
                Vector3 point = GroundLandingPoint(start, velocityBeforeForces, velocityScale, returnTime, acceleration);
                Vector3 impactVelocity = AccelerateHorizontally(velocityBeforeForces, acceleration, (float)returnTime);
                impactVelocity.Y = -impactVelocity.Y;
                return ResolveExplicitImpact(ref particle, collision, takeoffRestSpeed, point, impactVelocity,
                    elapsedSeconds - (float)returnTime, velocityScale, acceleration, drag, ref random, out contact);
            }

            particle.Position = AdvanceGroundFlight(start, velocityBeforeForces, velocityScale, elapsedSeconds, acceleration);
            particle.Velocity = AccelerateHorizontally(velocityBeforeForces, acceleration, elapsedSeconds);
            particle.Velocity.Y += acceleration.Y * elapsedSeconds;
            return true;
        }
        else if (particle.Grounded)
        {
            // A new impact needs separation; resting gravity must not bounce or resample jitter.
            end.Y = height;
            particle.Velocity.Y = MathF.Max(0f, particle.Velocity.Y);
        }
        else if (move.Y < 0f)
        {
            float fraction = (start.Y - height) / -move.Y;
            Vector3 point = start + move * fraction;
            point.Y = height;
            if (!RegisterGroundContact(ref particle, collision, point, out contact))
            {
                return false;
            }

            float remainingSeconds = elapsedSeconds * (1f - fraction);
            float remainingGravity = acceleration.Y * remainingSeconds;
            Vector3 impactVelocity = particle.Velocity;
            impactVelocity.Y -= remainingGravity;
            Vector3 velocity = ReflectGroundVelocity(impactVelocity, collision, ref random);
            if (collision.RestSpeed is { } restSpeed)
            {
                Vector3 remainingVelocity = velocity;
                remainingVelocity.Y += remainingGravity;
                // The horizontal velocity already holds the acceleration of the whole step: the flight starts without the rest of it.
                velocity = AccelerateHorizontally(velocity, acceleration, -remainingSeconds);
                MoveAfterExplicitBounce(ref particle, point, restSpeed, velocity, remainingVelocity,
                    remainingSeconds, velocityScale, acceleration);
                return true;
            }

            bool settles = velocity.Y <= MathF.Abs(acceleration.Y) * elapsedSeconds;
            velocity.Y = settles ? 0f : velocity.Y + remainingGravity;
            particle.Velocity = velocity;
            end = point + velocity * velocityScale * remainingSeconds;
            particle.Grounded = settles || end.Y <= height;
        }
        else if (particle.Velocity.Y == 0f)
        {
            particle.Grounded = true;
        }

        particle.Position = end;
        return true;
    }

    private static bool RegisterGroundContact(ref Particle particle, GroundModule collision, Vector3 point,
        out ParticleGroundContact contact)
    {
        if (particle.GroundContactCount < int.MaxValue)
        {
            particle.GroundContactCount++;
        }

        contact = new ParticleGroundContact(point, particle.GroundContactCount);
        if (collision.ContactLimit > 0 && contact.Ordinal == collision.ContactLimit)
        {
            particle.Position = point;
            return false;
        }

        return true;
    }

    private static Vector3 ReflectGroundVelocity(Vector3 velocity, GroundModule collision, ref ParticleRandom random)
    {
        velocity.X = velocity.X * collision.TangentialRetention + (collision.JitterX?.Sample(ref random) ?? 0f);
        velocity.Y = MathF.Max(0f, -collision.Restitution * velocity.Y + (collision.JitterY?.Sample(ref random) ?? 0f));
        velocity.Z = velocity.Z * collision.TangentialRetention + (collision.JitterZ?.Sample(ref random) ?? 0f);
        return velocity;
    }

    private static bool ResolveExplicitImpact(ref Particle particle, GroundModule collision, float restSpeed,
        Vector3 point, Vector3 impactVelocity, float remainingSeconds, float velocityScale, Vector3 acceleration, float drag,
        ref ParticleRandom random, out ParticleGroundContact contact)
    {
        particle.Velocity = impactVelocity;
        if (!RegisterGroundContact(ref particle, collision, point, out contact))
        {
            return false;
        }

        Vector3 outgoing = ReflectGroundVelocity(impactVelocity, collision, ref random);
        Vector3 remainingVelocity = outgoing + acceleration * remainingSeconds;
        if (drag > 0f)
        {
            remainingVelocity *= MathF.Max(0f, 1f - drag * remainingSeconds);
        }
        MoveAfterExplicitBounce(ref particle, point, restSpeed, outgoing, remainingVelocity,
            remainingSeconds, velocityScale, acceleration);
        return true;
    }

    private static void MoveAfterExplicitBounce(ref Particle particle, Vector3 point, float restSpeed, Vector3 outgoing,
        Vector3 remainingVelocity, float remainingSeconds, float velocityScale, Vector3 acceleration)
    {
        particle.Grounded = outgoing.Y <= restSpeed;
        if (particle.Grounded)
        {
            remainingVelocity.Y = 0f;
        }
        else if (velocityScale == 0f)
        {
            remainingVelocity.Y = outgoing.Y;
        }

        particle.Velocity = remainingVelocity;
        particle.Position = point + remainingVelocity * velocityScale * remainingSeconds;
        if (particle.Grounded || particle.Position.Y > point.Y || remainingSeconds == 0f || velocityScale == 0f)
        {
            return;
        }

        double returnTime = GroundReturnTime(outgoing.Y, acceleration.Y);
        if (returnTime <= remainingSeconds)
        {
            particle.Position = GroundLandingPoint(point, outgoing, velocityScale, returnTime, acceleration);
            outgoing = AccelerateHorizontally(outgoing, acceleration, (float)returnTime);
            // Keep the impact velocity separately so damping cannot modify the deferred contact.
            outgoing.Y = -outgoing.Y;
            particle.Velocity = outgoing;
            particle.PendingGroundImpactVelocity = outgoing;
        }
        else
        {
            particle.Position = AdvanceGroundFlight(point, outgoing, velocityScale, remainingSeconds, acceleration);
            particle.Velocity = AccelerateHorizontally(outgoing, acceleration, remainingSeconds);
            particle.Velocity.Y += acceleration.Y * remainingSeconds;
        }
    }

    private static double GroundReturnTime(float outgoingSpeed, float verticalAcceleration)
        => verticalAcceleration < 0f ? -2d * outgoingSpeed / verticalAcceleration : double.PositiveInfinity;

    /// <summary>
    /// Adds the horizontal part of an acceleration that lasts <paramref name="seconds"/>. Nothing is added without one, so a
    /// vertical gravity keeps every bit of the velocity.
    /// </summary>
    private static Vector3 AccelerateHorizontally(Vector3 velocity, Vector3 acceleration, float seconds)
    {
        if (acceleration.X != 0f || acceleration.Z != 0f)
        {
            velocity.X += acceleration.X * seconds;
            velocity.Z += acceleration.Z * seconds;
        }
        return velocity;
    }

    private static Vector3 GroundLandingPoint(Vector3 takeoff, Vector3 outgoing, float velocityScale, double seconds, Vector3 acceleration)
    {
        Vector3 point = takeoff + outgoing * velocityScale * (float)seconds;
        point.Y = takeoff.Y;
        return AccelerateHorizontally(point, acceleration, (float)(0.5d * velocityScale * seconds * seconds));
    }

    private static Vector3 AdvanceGroundFlight(Vector3 takeoff, Vector3 outgoing, float velocityScale,
        double seconds, Vector3 acceleration)
    {
        Vector3 position = GroundLandingPoint(takeoff, outgoing, velocityScale, seconds, acceleration);
        position.Y += (float)Math.Max(0d, velocityScale * seconds * (outgoing.Y + 0.5d * acceleration.Y * seconds));
        return position;
    }

    private static Color MultiplyColors(Color first, Color second)
    {
        return new Color(
            (byte)(first.R * second.R / 255),
            (byte)(first.G * second.G / 255),
            (byte)(first.B * second.B / 255),
            (byte)(first.A * second.A / 255));
    }

    private static Vector3 NormalizeOrFallback(Vector3 value, Vector3 fallback)
    {
        float lengthSquared = value.LengthSquared();
        if (lengthSquared <= 0.000001f)
        {
            return fallback;
        }

        return value / MathF.Sqrt(lengthSquared);
    }
}