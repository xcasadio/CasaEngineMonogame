using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Runtime;

internal interface IParticleEmitterInitializeModule
{
    void Initialize(Matrix worldMatrix, ref ParticleRandom random, ref Particle particle);
}

internal interface IParticleEmitterUpdateModule
{
    bool Update(ref Particle particle, float elapsedSeconds, ref ParticleRandom random, out ParticleGroundContact contact);
}

internal sealed class FixedParticleEmitterRuntimeModules : IParticleEmitterInitializeModule, IParticleEmitterUpdateModule
{
    private readonly ParticleEmitterDefinition _definition;

    public FixedParticleEmitterRuntimeModules(ParticleEmitterDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        _definition = definition;
    }

    public void Initialize(Matrix worldMatrix, ref ParticleRandom random, ref Particle particle)
        => Initialize(worldMatrix, null, ref random, ref particle);

    internal void Initialize(Matrix worldMatrix, Quaternion? worldEmissionRotation, ref ParticleRandom random, ref Particle particle)
        => Initialize(worldMatrix, worldEmissionRotation, null, ref random, ref particle);

    internal void Initialize(Matrix worldMatrix, Quaternion? worldEmissionRotation, Quaternion? worldInitialVelocityRotation,
        ref ParticleRandom random, ref Particle particle)
    {
        ParticleShapeSampler.Sample(_definition.Shape, ref random, out Vector3 localPosition, out Vector3 direction);

        float lifetime = _definition.Initial.Lifetime.Sample(ref random);
        float speed = _definition.Initial.Speed.Sample(ref random);
        Vector2 size;
        if (_definition.Initial.UniformSize)
        {
            Vector2Range sizeRange = _definition.Initial.Size;
            size = Vector2.Lerp(sizeRange.Min, sizeRange.Max, random.NextFloat01());
        }
        else
        {
            size = _definition.Initial.Size.Sample(ref random);
        }

        Color startColor = _definition.Initial.StartColor.Evaluate(0.0f);

        Quaternion? velocityRotation = worldInitialVelocityRotation ?? worldEmissionRotation;
        if (_definition.Simulation.SimulationSpace == ParticleSimulationSpace.World)
        {
            localPosition = Vector3.Transform(localPosition, worldMatrix);
            direction = velocityRotation is { } rotation
                ? Vector3.Transform(direction, rotation)
                : NormalizeOrFallback(Vector3.TransformNormal(direction, worldMatrix), direction);
        }

        particle.Age = 0.0f;
        particle.Lifetime = MathF.Max(0.0001f, lifetime);
        particle.Position = localPosition;
        particle.InitialVelocity = direction * speed;
        particle.Velocity = particle.InitialVelocity;
        particle.StartSize = size;
        particle.Size = size;
        particle.Rotation = MathHelper.ToRadians(_definition.Initial.Rotation.Sample(ref random));
        particle.AngularVelocity = MathHelper.ToRadians(_definition.Initial.AngularVelocity.Sample(ref random));
        particle.StartColor = startColor;
        particle.Color = startColor;
        particle.Alpha = startColor.A / 255.0f;

        ParticleFlipbookModule flipbook = _definition.Renderer.Flipbook;
        particle.FlipbookStartFrame = flipbook != null && flipbook.RandomStartFrame
            ? random.NextInt(0, flipbook.EffectiveFrameCount - 1)
            : 0;
        particle.FlipbookFrame = ParticleEmitterRuntime.ResolveFlipbookFrame(flipbook, particle.FlipbookStartFrame, particle.Age, 0.0f);

        // Drawn last and only for a probability above 0, so an emitter without flips keeps the random sequence it always had.
        ParticleFlipModule flip = _definition.Flip;
        if (flip != null)
        {
            particle.FlipX = flip.XProbability > 0.0f && random.NextFloat01() < flip.XProbability;
            particle.FlipY = flip.YProbability > 0.0f && random.NextFloat01() < flip.YProbability;
        }

        // Keep the legacy draw order and skip the zero range unless a grid explicitly overrides an axis.
        ParticleInitialModule initial = _definition.Initial;
        Vector3Range velocityAdd = initial.VelocityAdd;
        bool useVelocityGrid = initial.HasVelocityAddGrid;
        if (!velocityAdd.IsZero || useVelocityGrid)
        {
            Vector3 added = useVelocityGrid
                ? new Vector3(
                    initial.VelocityAddXGrid?.Sample(ref random) ?? random.NextFloat(velocityAdd.Min.X, velocityAdd.Max.X),
                    initial.VelocityAddYGrid?.Sample(ref random) ?? random.NextFloat(velocityAdd.Min.Y, velocityAdd.Max.Y),
                    initial.VelocityAddZGrid?.Sample(ref random) ?? random.NextFloat(velocityAdd.Min.Z, velocityAdd.Max.Z))
                : velocityAdd.Sample(ref random);
            if (_definition.Simulation.SimulationSpace == ParticleSimulationSpace.World)
            {
                added = velocityRotation is { } rotation
                    ? Vector3.Transform(added, rotation)
                    : RotateWithoutScale(added, worldMatrix);
            }

            particle.InitialVelocity += added;
            particle.Velocity = particle.InitialVelocity;
        }

        particle.MeshYawDegrees = initial.MeshYawDegrees?.Sample(ref random) ?? 0.0f;
        if (_definition.Renderer.RenderMode == ParticleRenderMode.Mesh
            && _definition.Simulation.SimulationSpace == ParticleSimulationSpace.World)
        {
            particle.WorldMeshOrientation = Quaternion.Concatenate(
                ParticleMeshResources.Yaw(particle.MeshYawDegrees), worldEmissionRotation ?? ParticleMeshResources.EmitterOrientation(worldMatrix));
        }
    }

    /// <summary>
    /// Turns <paramref name="value"/> by the rotation part of <paramref name="matrix"/>: each row of its upper 3x3 block is
    /// normalized, which removes the scale (a row that has no length is left as the identity row).
    /// </summary>
    private static Vector3 RotateWithoutScale(Vector3 value, Matrix matrix)
    {
        Vector3 right = NormalizeOrFallback(new Vector3(matrix.M11, matrix.M12, matrix.M13), Vector3.UnitX);
        Vector3 up = NormalizeOrFallback(new Vector3(matrix.M21, matrix.M22, matrix.M23), Vector3.UnitY);
        Vector3 backward = NormalizeOrFallback(new Vector3(matrix.M31, matrix.M32, matrix.M33), Vector3.UnitZ);
        return right * value.X + up * value.Y + backward * value.Z;
    }

    public bool Update(ref Particle particle, float elapsedSeconds, ref ParticleRandom random, out ParticleGroundContact contact)
    {
        contact = default;
        particle.Age += elapsedSeconds;
        if (particle.Age >= particle.Lifetime)
        {
            return false;
        }

        float normalizedLifetime = MathHelper.Clamp(particle.Age / particle.Lifetime, 0.0f, 1.0f);
        if (!Integrate(ref particle, elapsedSeconds, normalizedLifetime, ref random, out contact))
        {
            return false;
        }
        particle.FlipbookFrame = ParticleEmitterRuntime.ResolveFlipbookFrame(_definition.Renderer.Flipbook, particle.FlipbookStartFrame, particle.Age, normalizedLifetime);
        return true;
    }

    /// <summary>
    /// Advances a particle by one whole step of a clock of <paramref name="stepsPerSecond"/> steps per second. Its age and its
    /// life are whole numbers of steps (<c>round(life * stepsPerSecond)</c>, at least 1), so it lives for exactly
    /// <see cref="Particle.LifeSteps"/> steps; its flipbook frame is <c>floor(ageSteps * fps / stepsPerSecond)</c>.
    /// </summary>
    public bool UpdateStep(ref Particle particle, int stepsPerSecond, ref ParticleRandom random, out ParticleGroundContact contact)
    {
        contact = default;
        if (particle.LifeSteps <= 0)
        {
            particle.LifeSteps = ParticleEmitterRuntime.StepsForLifetime(particle.Lifetime, stepsPerSecond);
        }

        particle.AgeSteps++;
        if (particle.AgeSteps >= particle.LifeSteps)
        {
            return false;
        }

        particle.Age = (float)(particle.AgeSteps / (double)stepsPerSecond);
        float normalizedLifetime = (float)particle.AgeSteps / particle.LifeSteps;
        if (!Integrate(ref particle, 1.0f / stepsPerSecond, normalizedLifetime, ref random, out contact))
        {
            return false;
        }
        particle.FlipbookFrame = ParticleEmitterRuntime.ResolveFlipbookFrameStep(_definition.Renderer.Flipbook, particle.FlipbookStartFrame, particle.AgeSteps, stepsPerSecond, normalizedLifetime);
        return true;
    }

    private bool Integrate(ref Particle particle, float elapsedSeconds, float normalizedLifetime,
        ref ParticleRandom random, out ParticleGroundContact contact)
    {
        Vector3 acceleration = _definition.Simulation.Gravity * _definition.Simulation.GravityScale;
        particle.Velocity += acceleration * elapsedSeconds;

        float drag = _definition.Simulation.Drag;
        if (drag > 0.0f)
        {
            particle.Velocity *= MathF.Max(0.0f, 1.0f - drag * elapsedSeconds);
        }

        float velocityScale = _definition.Simulation.VelocityOverLifetime.Evaluate(normalizedLifetime);
        contact = default;
        if (_definition.Collision is not { } collision)
        {
            particle.Position += particle.Velocity * velocityScale * elapsedSeconds;
        }
        else if (!MoveAgainstGround(ref particle, collision, elapsedSeconds, velocityScale, acceleration.Y, ref random, out contact))
        {
            return false;
        }

        // After the move, so a particle born with a velocity v moves by v on its first step and by v * exp(-k * dt) on the next.
        Vector3 damping = _definition.Simulation.Damping;
        if (damping != Vector3.Zero)
        {
            Vector3 velocity = particle.Velocity;
            if (damping.X > 0.0f)
            {
                velocity.X *= MathF.Exp(-damping.X * elapsedSeconds);
            }

            if (damping.Y > 0.0f)
            {
                velocity.Y *= MathF.Exp(-damping.Y * elapsedSeconds);
            }

            if (damping.Z > 0.0f)
            {
                velocity.Z *= MathF.Exp(-damping.Z * elapsedSeconds);
            }

            particle.Velocity = velocity;
        }

        particle.Rotation += particle.AngularVelocity * elapsedSeconds;
        particle.Size = particle.StartSize * _definition.Simulation.SizeOverLifetime.Evaluate(normalizedLifetime);
        particle.Color = MultiplyColors(particle.StartColor, _definition.Simulation.ColorOverLifetime.Evaluate(normalizedLifetime));
        particle.Alpha = (particle.Color.A / 255.0f) * _definition.Simulation.AlphaOverLifetime.Evaluate(normalizedLifetime);
        return true;
    }

    private static bool MoveAgainstGround(ref Particle particle, ParticleGroundCollisionModule collision, float elapsedSeconds,
        float velocityScale, float verticalAcceleration, ref ParticleRandom random, out ParticleGroundContact contact)
    {
        contact = default;
        float height = collision.GroundHeight;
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

            float remainingSeconds = elapsedSeconds * (1f - fraction);
            float remainingGravity = verticalAcceleration * remainingSeconds;
            Vector3 velocity = particle.Velocity;
            float impactVelocityY = velocity.Y - remainingGravity;
            velocity.X = velocity.X * collision.TangentialRetention + (collision.JitterX?.Sample(ref random) ?? 0f);
            velocity.Y = MathF.Max(0f, -collision.Restitution * impactVelocityY + (collision.JitterY?.Sample(ref random) ?? 0f));
            velocity.Z = velocity.Z * collision.TangentialRetention + (collision.JitterZ?.Sample(ref random) ?? 0f);
            bool settles = velocity.Y <= MathF.Abs(verticalAcceleration) * elapsedSeconds;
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