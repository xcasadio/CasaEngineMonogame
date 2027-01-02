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

    // Reading a setting never changes the stack: a module it does not have is read as a new one, which is not added. Writing
    // goes through the Edit members, which add it.
    public List<ParticleBurst> Bursts => emitter.FindModule<BurstsModule>()?.Bursts ?? new List<ParticleBurst>();

    public List<ParticleBurst> EditBursts => emitter.GetOrAddModule<BurstsModule>().Bursts;

    public ShapeModule Shape => emitter.FindModule<ShapeModule>() ?? new ShapeModule();

    public ShapeModule EditShape => emitter.GetOrAddModule<ShapeModule>();

    /// <summary>What every particle is born with: a module every emitter has.</summary>
    public ParticleModule Particle => emitter.FindModule<ParticleModule>();

    public AddVelocityModule AddedVelocity => emitter.FindModule<AddVelocityModule>() ?? new AddVelocityModule();

    public AddVelocityModule EditAddedVelocity => emitter.GetOrAddModule<AddVelocityModule>();

    public MeshRotationModule MeshRotation => emitter.FindModule<MeshRotationModule>() ?? new MeshRotationModule();

    public MeshRotationModule EditMeshRotation => emitter.GetOrAddModule<MeshRotationModule>();

    public FlipModule Flip => emitter.FindModule<FlipModule>() ?? new FlipModule();

    public FlipModule EditFlip => emitter.GetOrAddModule<FlipModule>();

    /// <summary>How the particles are drawn: a module every emitter has.</summary>
    public DrawModule Draw => emitter.FindModule<DrawModule>();

    public FlipbookModule Flipbook => emitter.FindModule<FlipbookModule>() ?? new FlipbookModule();

    public FlipbookModule EditFlipbook => emitter.GetOrAddModule<FlipbookModule>();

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

    /// <summary>The acceleration of the gravity module, zero without one. Setting it adds the module.</summary>
    public Vector3 Gravity
    {
        get => emitter.FindModule<GravityModule>()?.Acceleration ?? Vector3.Zero;
        set => emitter.GetOrAddModule<GravityModule>().Acceleration = value;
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
        get => (emitter.FindModule<SizeOverLifeModule>() ?? new SizeOverLifeModule()).Curve;
        set => emitter.GetOrAddModule<SizeOverLifeModule>().Curve = value;
    }

    public FloatCurve AlphaOverLifetime
    {
        get => (emitter.FindModule<AlphaOverLifeModule>() ?? new AlphaOverLifeModule()).Curve;
        set => emitter.GetOrAddModule<AlphaOverLifeModule>().Curve = value;
    }

    public FloatCurve VelocityOverLifetime
    {
        get => (emitter.FindModule<SpeedOverLifeModule>() ?? new SpeedOverLifeModule()).Curve;
        set => emitter.GetOrAddModule<SpeedOverLifeModule>().Curve = value;
    }

    public ColorGradient ColorOverLifetime
    {
        get => (emitter.FindModule<ColorOverLifeModule>() ?? new ColorOverLifeModule()).Gradient;
        set => emitter.GetOrAddModule<ColorOverLifeModule>().Gradient = value;
    }

    public float MeshAngularDamping
    {
        get => emitter.FindModule<MeshRotationModule>()?.AngularDamping ?? 0.0f;
        set => emitter.GetOrAddModule<MeshRotationModule>().AngularDamping = value;
    }

    public FloatCurve MeshAngularVelocityOverLifetime
    {
        get => MeshRotation.AngularVelocityOverLife;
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
