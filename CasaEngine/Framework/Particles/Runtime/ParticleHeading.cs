using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Runtime;

/// <summary>
/// How a particle really moves, in the space of the simulation: its velocity times its curve, plus its orbits and its radial
/// forces (ADR-0408). Kept beside the particles of an emitter that draws them along their motion.
/// </summary>
internal struct ParticleHeading
{
    /// <summary>Slower than this (world units per second), a particle has no direction of its own and keeps the last one.</summary>
    private const float MinimumSpeed = 1e-6f;

    public Vector3 Velocity;

    /// <summary>The last direction of <see cref="Velocity"/>, of length 1; the direction of the emission until the particle moves.</summary>
    public Vector3 Direction;

    public void Set(Vector3 velocity)
    {
        Velocity = velocity;
        float speed = velocity.Length();
        if (speed > MinimumSpeed)
        {
            Direction = velocity / speed;
        }
    }

    /// <summary><see cref="Direction"/> in world space: that of a Local particle turns and is skewed with its emitter.</summary>
    public readonly Vector3 GetWorldDirection(bool localSpace, Matrix worldMatrix)
    {
        if (!localSpace)
        {
            return Direction;
        }

        Vector3 direction = Vector3.TransformNormal(Direction, worldMatrix);
        float length = direction.Length();
        return length > 0f ? direction / length : Direction;
    }

    /// <summary>The speed in world space: that of a Local particle in its emitter, scaled with it, without the motion of the emitter.</summary>
    public readonly float GetWorldSpeed(bool localSpace, Matrix worldMatrix)
        => (localSpace ? Vector3.TransformNormal(Velocity, worldMatrix) : Velocity).Length();
}
