using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Runtime;

/// <summary>
/// The forces of one emitter at run time (ADR-0439): the strengths drawn for each particle, and the centre and axis of each
/// force in the space of the simulation. Allocates only when it is built.
/// </summary>
internal sealed class ParticleForceField
{
    /// <summary>Closer than this to the centre or the axis (world units), a particle has no direction to them: the force does nothing.</summary>
    private const float MinimumDistance = 1e-6f;

    private struct Placed(ForceModule force)
    {
        public readonly ParticleForceType Type = force.ForceType;
        public readonly bool FromAxis = !force.ReadsFrom || force.From == ParticleForceOrigin.Axis;
        public FloatRange Strength = force.Strength;
        public FloatCurve OverLifetime = force.OverLifetime;
        public Vector3 LocalCenter = force.Center;
        public Vector3 LocalAxis = Normalized(force.Axis);

        /// <summary>What the parameters bound to the strength and to its curve multiply them by (ADR-0657).</summary>
        public float Factor = 1.0f;

        public readonly bool IsWorldDirection = force.ForceType == ParticleForceType.Directional && force.Space == ParticleSimulationSpace.World;
    }

    private readonly Placed[] _forces;
    private readonly Vector3[] _centers;
    private readonly Vector3[] _axes;
    private readonly float[] _strengths;

    /// <summary>True when a force pushes the particles in one direction (ADR-0548).</summary>
    public bool HasDirections { get; }

    /// <summary>True when one of these directions is in the axes of the world.</summary>
    public bool HasWorldDirections { get; }

    /// <summary>True when a force moves the particles without changing their velocity (orbit, radial).</summary>
    public bool HasMotions { get; }

    public ParticleForceField(ForceModule[] forces, int capacity)
    {
        _forces = new Placed[forces.Length];
        _centers = new Vector3[forces.Length];
        _axes = new Vector3[forces.Length];
        _strengths = new float[forces.Length * capacity];
        for (int index = 0; index < _forces.Length; index++)
        {
            _forces[index] = new Placed(forces[index]);
            _centers[index] = _forces[index].LocalCenter;
            _axes[index] = _forces[index].LocalAxis;
            bool accelerates = _forces[index].Type is not (ParticleForceType.Orbit or ParticleForceType.Radial);
            HasMotions |= !accelerates;
            HasDirections |= _forces[index].Type == ParticleForceType.Directional;
            HasWorldDirections |= _forces[index].IsWorldDirection;
        }
    }

    // A parameter can give a force an axis of length zero: it then has no direction, and does nothing along it.
    private static Vector3 Normalized(Vector3 axis) => axis == Vector3.Zero ? Vector3.Zero : Vector3.Normalize(axis);

    /// <summary>Reads again a force whose module is bound to parameters, before it is placed for the coming step.</summary>
    public void Refresh(int index, ForceModule force, float factor)
    {
        ref Placed placed = ref _forces[index];
        placed.Strength = force.Strength;
        placed.OverLifetime = force.OverLifetime;
        placed.LocalCenter = force.Center;
        placed.LocalAxis = Normalized(force.Axis);
        placed.Factor = factor;
        _centers[index] = placed.LocalCenter;
        _axes[index] = placed.LocalAxis;
    }

    /// <summary>
    /// Places the forces of a world-space emitter for the coming step. The axes turn with the emission: by
    /// <paramref name="emissionRotation"/> when there is one, otherwise by the matrix without its scale.
    /// </summary>
    public void Place(Matrix worldMatrix, Quaternion? emissionRotation)
    {
        for (int index = 0; index < _forces.Length; index++)
        {
            ref readonly Placed force = ref _forces[index];
            if (force.IsWorldDirection)
            {
                continue;
            }

            _centers[index] = Vector3.Transform(force.LocalCenter, worldMatrix);
            _axes[index] = Normalized(emissionRotation is { } rotation
                ? Vector3.Transform(force.LocalAxis, rotation)
                : ParticleEmitterProgram.RotateWithoutScale(force.LocalAxis, worldMatrix));
        }
    }

    /// <summary>
    /// Brings the directions of the world into the axes of a local-space emitter for the coming step. They are not normalized: the
    /// matrix that draws the particles gives them back their length, whatever its scale and its mirror. An emitter flattened by a
    /// scale of zero has no such direction, so the force does nothing.
    /// </summary>
    public void PlaceWorldDirections(Matrix worldMatrix)
    {
        var right = new Vector3(worldMatrix.M11, worldMatrix.M12, worldMatrix.M13);
        var up = new Vector3(worldMatrix.M21, worldMatrix.M22, worldMatrix.M23);
        var backward = new Vector3(worldMatrix.M31, worldMatrix.M32, worldMatrix.M33);
        Vector3 acrossRight = Vector3.Cross(up, backward);
        Vector3 acrossUp = Vector3.Cross(backward, right);
        Vector3 acrossBackward = Vector3.Cross(right, up);
        float volume = Vector3.Dot(right, acrossRight);
        for (int index = 0; index < _forces.Length; index++)
        {
            ref readonly Placed force = ref _forces[index];
            if (force.IsWorldDirection)
            {
                Vector3 axis = new Vector3(Vector3.Dot(force.LocalAxis, acrossRight), Vector3.Dot(force.LocalAxis, acrossUp),
                    Vector3.Dot(force.LocalAxis, acrossBackward)) / volume;
                _axes[index] = float.IsFinite(axis.X) && float.IsFinite(axis.Y) && float.IsFinite(axis.Z) ? axis : Vector3.Zero;
            }
        }
    }

    /// <summary>Draws the strengths of a particle that is born; a range of one value draws nothing.</summary>
    public void Draw(int particleIndex, ref ParticleRandom random)
    {
        int first = particleIndex * _forces.Length;
        for (int index = 0; index < _forces.Length; index++)
        {
            FloatRange strength = _forces[index].Strength;
            _strengths[first + index] = strength.IsConstant ? strength.Min : strength.Sample(ref random);
        }
    }

    /// <summary>Adds the acceleration of one force, an attraction, a vortex or a directional, to that of each particle.</summary>
    public void Accumulate(int index, Particle[] particles, ReadOnlySpan<int> indices, Vector3[] accelerations, float[] fromLife, float[] toLife)
    {
        ref readonly Placed force = ref _forces[index];
        if (force.Type == ParticleForceType.Directional)
        {
            foreach (int particleIndex in indices)
            {
                accelerations[particleIndex] += _axes[index] * GetStrength(particleIndex, index, fromLife[particleIndex], toLife[particleIndex]);
            }

            return;
        }

        bool attracts = force.Type == ParticleForceType.Attraction;
        foreach (int particleIndex in indices)
        {
            Vector3 offset = GetOffset(index, particles[particleIndex].Position);
            float distance = offset.Length();
            if (distance > MinimumDistance)
            {
                Vector3 direction = attracts ? -offset : Vector3.Cross(_axes[index], offset);
                accelerations[particleIndex] += direction * (GetStrength(particleIndex, index, fromLife[particleIndex], toLife[particleIndex]) / distance);
            }
        }
    }

    /// <summary>
    /// How much further than the exact motion a step goes under the directional forces, because it moves the particle by the velocity
    /// it has at its end. Without this excess the position does not depend on the number of steps.
    /// </summary>
    public Vector3 GetDirectionalExcess(int particleIndex, float seconds, float fromLife, float toLife)
    {
        Vector3 excess = Vector3.Zero;
        for (int index = 0; index < _forces.Length; index++)
        {
            ref readonly Placed force = ref _forces[index];
            if (force.Type == ParticleForceType.Directional)
            {
                excess += _axes[index] * (_strengths[particleIndex * _forces.Length + index]
                    * force.Factor * force.OverLifetime.RampAverage(fromLife, toLife) * seconds * seconds);
            }
        }

        return excess;
    }

    /// <summary>The velocity the orbits and the radials give a particle at a position and an age: what <see cref="Move"/> adds, per second.</summary>
    public Vector3 GetMotionVelocity(int particleIndex, Vector3 position, float life)
    {
        Vector3 velocity = Vector3.Zero;
        for (int index = 0; index < _forces.Length; index++)
        {
            ref readonly Placed force = ref _forces[index];
            if (force.Type is not (ParticleForceType.Orbit or ParticleForceType.Radial))
            {
                continue;
            }

            Vector3 offset = GetOffset(index, position);
            float distance = offset.Length();
            if (distance > MinimumDistance)
            {
                float strength = GetStrength(particleIndex, index, life, life);
                velocity += force.Type == ParticleForceType.Orbit
                    ? Vector3.Cross(_axes[index], offset) * MathHelper.ToRadians(strength)
                    : offset * (strength / distance);
            }
        }

        return velocity;
    }

    /// <summary>
    /// The position after the orbits and the radials of a step. The angle and the distance are the strength times the length of the
    /// step times the exact mean of the curve, so they do not depend on the number of steps.
    /// </summary>
    public Vector3 Move(int particleIndex, Vector3 position, float seconds, float fromLife, float toLife)
    {
        for (int index = 0; index < _forces.Length; index++)
        {
            ref readonly Placed force = ref _forces[index];
            if (force.Type is not (ParticleForceType.Orbit or ParticleForceType.Radial))
            {
                continue;
            }

            Vector3 offset = GetOffset(index, position);
            float distance = offset.Length();
            if (distance <= MinimumDistance)
            {
                continue;
            }

            float amount = GetStrength(particleIndex, index, fromLife, toLife) * seconds;
            if (force.Type == ParticleForceType.Orbit)
            {
                (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(amount));
                position += offset * (cos - 1f) + Vector3.Cross(_axes[index], offset) * sin;
            }
            else if (distance + amount > MinimumDistance)
            {
                position += offset * (amount / distance);
            }
            else
            {
                position = force.FromAxis ? position - offset : _centers[index];
            }
        }

        return position;
    }

    /// <summary>From the centre to the position, or from the axis when the force is measured from it: then square to the axis.</summary>
    private Vector3 GetOffset(int index, Vector3 position)
    {
        Vector3 offset = position - _centers[index];
        return _forces[index].FromAxis ? offset - _axes[index] * Vector3.Dot(offset, _axes[index]) : offset;
    }

    private float GetStrength(int particleIndex, int index, float fromLife, float toLife)
        => _strengths[particleIndex * _forces.Length + index] * _forces[index].Factor * _forces[index].OverLifetime.Average(fromLife, toLife);
}
