using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Runtime;

/// <summary>What a mesh particle that turns or is aligned (ADR-0408) keeps beside it, so that <see cref="Particle"/> does not grow.</summary>
internal struct ParticleMeshState
{
    /// <summary>The own rotation of the model, in the axes of its base orientation; the yaw and the start rotation are in it.</summary>
    public Quaternion Spin;

    /// <summary>In radians per second, in the axes of the base orientation: they do not turn with the model.</summary>
    public Vector3 AngularVelocity;
}

/// <summary>
/// The own rotation of the mesh particles of one emitter (ADR-0408), built only for an emitter that uses one of its settings.
/// Allocates only when it is built.
/// </summary>
internal sealed class ParticleMeshMotion
{
    private readonly ParticleEmitterDefinition _definition;
    private readonly MeshRotationModule _rotation;
    private readonly GroundModule _ground;

    /// <summary>One state per slot of the emitter; that of a dead particle is not read.</summary>
    public ParticleMeshState[] States { get; }

    private ParticleMeshMotion(ParticleEmitterDefinition definition)
    {
        _definition = definition;
        _rotation = definition.FindEnabled<MeshRotationModule>();
        _ground = definition.FindEnabled<GroundModule>();
        States = new ParticleMeshState[definition.MaxParticles];
    }

    /// <param name="definition">The emitter as the asset says it.</param>
    /// <param name="stack">The emitter whose modules are played: <paramref name="definition"/>, or the one of the instance when
    /// parameters are bound (ADR-0657).</param>
    public static ParticleMeshMotion Create(ParticleEmitterDefinition definition, ParticleEmitterDefinition stack)
        => stack.Draw.RenderMode == ParticleRenderMode.Mesh
            && (stack.FirstMeshRotationKey != null || definition.FindEnabled<MeshRotationModule>() is { Bindings.Count: > 0 })
            ? new ParticleMeshMotion(stack)
            : null;

    /// <summary>Draws the rotation of a particle that is born: the start angles X, Y, Z, then the angular velocity X, Y, Z.</summary>
    public void Initialize(int particleIndex, in Particle particle, ref ParticleRandom random)
    {
        ref ParticleMeshState state = ref States[particleIndex];
        state = default;
        Vector3 start = (_rotation?.RotationDegrees ?? default).Sample(ref random);
        state.Spin = Quaternion.Concatenate(ParticleMeshResources.Yaw(particle.MeshYawDegrees), VisualEffectRuntime.ComposeRotation(start));
        state.AngularVelocity = (_rotation?.AngularVelocity ?? default).Sample(ref random) * (MathHelper.Pi / 180f);
    }

    /// <summary>
    /// Turns a particle for one step, then damps its angular velocity. The angle is the rate times the length of the step times the
    /// exact mean of the curve over it, so without a damping it does not depend on the number of steps.
    /// </summary>
    public void Turn(int particleIndex, float seconds, float fromLife, float toLife)
    {
        ref ParticleMeshState state = ref States[particleIndex];
        float rate = state.AngularVelocity.Length();
        if (rate == 0f)
        {
            return;
        }

        float angle = rate * seconds * (_rotation?.AngularVelocityOverLife.Average(fromLife, toLife) ?? 1f);
        state.Spin = Quaternion.Normalize(Quaternion.Concatenate(state.Spin, Quaternion.CreateFromAxisAngle(state.AngularVelocity / rate, angle)));
        if (_rotation is { AngularDamping: > 0f })
        {
            state.AngularVelocity *= MathF.Exp(-_rotation.AngularDamping * seconds);
        }
    }

    /// <summary>
    /// What a contact with the ground leaves of the angular velocity, after the turn of its step; a particle at rest stops turning.
    /// </summary>
    public void Touch(int particleIndex, bool touched, bool rests)
    {
        ref ParticleMeshState state = ref States[particleIndex];
        if (rests)
        {
            state.AngularVelocity = Vector3.Zero;
        }
        else if (touched)
        {
            state.AngularVelocity *= _ground.AngularRetention;
        }
    }

    /// <summary>The orientation a model is drawn with: its own rotation, then the orientation it is based on.</summary>
    /// <param name="emitterRotation">The current orientation of the emitter, read in Local space only.</param>
    /// <param name="direction">The direction of the motion in world space, read for <see cref="ParticleMeshAlignment.Velocity"/> only.</param>
    /// <param name="cameraRotation">The orientation of the camera of the view, read for <see cref="ParticleMeshAlignment.CameraPlane"/> only.</param>
    public static Quaternion GetOrientation(in ParticleMeshState state, in Particle particle, ParticleMeshAlignment alignment, bool localSpace,
        Quaternion emitterRotation, Vector3 direction, Quaternion cameraRotation)
        => Quaternion.Concatenate(state.Spin, alignment switch
        {
            ParticleMeshAlignment.Velocity => LookAlong(direction),
            ParticleMeshAlignment.CameraPlane => cameraRotation,
            _ => localSpace ? emitterRotation : particle.WorldMeshOrientation,
        });

    /// <summary>
    /// The orientation whose front (-Z) is <paramref name="direction"/>, a vector of length 1, and whose top is as close to world Y
    /// as it can be. Straight up or down, its right side is world X.
    /// </summary>
    internal static Quaternion LookAlong(Vector3 direction)
    {
        var right = new Vector3(-direction.Z, 0f, direction.X);
        float length = right.Length();
        right = length > 1e-5f ? right / length : Vector3.UnitX;
        Matrix basis = Matrix.Identity;
        basis.Right = right;
        basis.Up = Vector3.Normalize(Vector3.Cross(right, direction));
        basis.Backward = Vector3.Cross(right, basis.Up);
        return Quaternion.CreateFromRotationMatrix(basis);
    }
}
