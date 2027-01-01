using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Particles;

/// <summary>
/// The settings of an emitter as the current format and inspector hold them, one value of each, over its module stack
/// (ADR-0656). It goes when the format and the editor hold the stack. Reading a value adds nothing, except what is edited in
/// place (a curve, a gradient, a list or the settings of a module): its module is added, with a neutral value.
/// </summary>
public sealed class ParticleEmitterSettings(ParticleEmitterDefinition emitter)
{
    private static readonly Vector3 DefaultGravity = new(0.0f, -9.81f, 0.0f);

    public float RateOverTime
    {
        get => emitter.FindModule<RateModule>()?.Rate ?? 0.0f;
        set
        {
            if (emitter.FindModule<RateModule>() is { } rate)
            {
                rate.Rate = value;
            }
            else
            {
                emitter.Modules.Add(new RateModule { Rate = value });
            }
        }
    }

    public List<ParticleBurst> Bursts => emitter.GetOrAddModule<BurstsModule>().Bursts;

    public ShapeModule Shape => emitter.GetOrAddModule<ShapeModule>();

    /// <summary>What every particle is born with: a module every emitter has.</summary>
    public ParticleModule Particle => emitter.FindModule<ParticleModule>();

    public AddVelocityModule AddedVelocity => emitter.GetOrAddModule<AddVelocityModule>();

    public MeshRotationModule MeshRotation => emitter.GetOrAddModule<MeshRotationModule>();

    public FlipModule Flip => emitter.GetOrAddModule<FlipModule>();

    /// <summary>How the particles are drawn: a module every emitter has.</summary>
    public DrawModule Draw => emitter.FindModule<DrawModule>();

    public FlipbookModule Flipbook => emitter.GetOrAddModule<FlipbookModule>();

    /// <summary>The ribbon of each particle, or null for none.</summary>
    public RibbonModule Ribbon
    {
        get => emitter.FindModule<RibbonModule>();
        set
        {
            emitter.Modules.RemoveAll(static module => module is RibbonModule);
            if (value != null)
            {
                emitter.Modules.Add(value);
            }
        }
    }

    public Vector3 Gravity
    {
        get => emitter.FindModule<GravityModule>()?.Vector ?? DefaultGravity;
        set => GetOrAddGravity().Vector = value;
    }

    public float GravityScale
    {
        get => emitter.FindModule<GravityModule>()?.Factor ?? 0.0f;
        set => GetOrAddGravity().Factor = value;
    }

    public float Drag
    {
        get => emitter.FindModule<DragModule>()?.Drag ?? 0.0f;
        set => emitter.GetOrAddModule<DragModule>().Drag = value;
    }

    public Vector3 Damping
    {
        get => emitter.FindModule<DampingModule>()?.Damping ?? Vector3.Zero;
        set => emitter.GetOrAddModule<DampingModule>().Damping = value;
    }

    public FloatCurve SizeOverLifetime
    {
        get => emitter.GetOrAddModule<SizeOverLifeModule>().Curve;
        set => emitter.GetOrAddModule<SizeOverLifeModule>().Curve = value;
    }

    public FloatCurve AlphaOverLifetime
    {
        get => emitter.GetOrAddModule<AlphaOverLifeModule>().Curve;
        set => emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = value;
    }

    public FloatCurve VelocityOverLifetime
    {
        get => emitter.GetOrAddModule<SpeedOverLifeModule>().Curve;
        set => emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = value;
    }

    public ColorGradient ColorOverLifetime
    {
        get => emitter.GetOrAddModule<ColorOverLifeModule>().Gradient;
        set => emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = value;
    }

    public float MeshAngularDamping
    {
        get => emitter.FindModule<MeshRotationModule>()?.AngularDamping ?? 0.0f;
        set => emitter.GetOrAddModule<MeshRotationModule>().AngularDamping = value;
    }

    public FloatCurve MeshAngularVelocityOverLifetime
    {
        get => emitter.GetOrAddModule<MeshRotationModule>().AngularVelocityOverLife;
        set => emitter.GetOrAddModule<MeshRotationModule>().AngularVelocityOverLife = value;
    }

    /// <summary>The forces of the stack, in its order. A copy of the list: changes go through the methods.</summary>
    public IReadOnlyList<ForceModule> Forces => emitter.Modules.OfType<ForceModule>().ToList();

    public void AddForce(ForceModule force) => emitter.Modules.Add(force);

    public void RemoveForceAt(int index) => emitter.Modules.RemoveAt(StackIndexOfForce(index));

    /// <summary>Exchanges two forces, each taking the place of the other in the stack; the other modules do not move.</summary>
    public void SwapForces(int first, int second)
    {
        int firstIndex = StackIndexOfForce(first);
        int secondIndex = StackIndexOfForce(second);
        (emitter.Modules[firstIndex], emitter.Modules[secondIndex]) = (emitter.Modules[secondIndex], emitter.Modules[firstIndex]);
    }

    /// <summary>Replaces a force by one of another type at the same place, with the same settings.</summary>
    public void SetForceType(int index, ParticleForceType type)
    {
        int stackIndex = StackIndexOfForce(index);
        var old = (ForceModule)emitter.Modules[stackIndex];
        ForceModule force = ForceModule.Create(type);
        force.Enabled = old.Enabled;
        force.Center = old.Center;
        force.Axis = old.Axis;
        force.Space = old.Space;
        force.From = old.From;
        force.Strength = old.Strength;
        force.OverLifetime = old.OverLifetime;
        emitter.Modules[stackIndex] = force;
    }

    private GravityModule GetOrAddGravity()
    {
        if (emitter.FindModule<GravityModule>() is { } found)
        {
            return found;
        }

        var gravity = new GravityModule { Factor = 0.0f };
        emitter.Modules.Add(gravity);
        return gravity;
    }

    private int StackIndexOfForce(int forceIndex)
    {
        int seen = 0;
        for (int index = 0; index < emitter.Modules.Count; index++)
        {
            if (emitter.Modules[index] is ForceModule && seen++ == forceIndex)
            {
                return index;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(forceIndex), forceIndex, "The emitter has no force at this index.");
    }
}
