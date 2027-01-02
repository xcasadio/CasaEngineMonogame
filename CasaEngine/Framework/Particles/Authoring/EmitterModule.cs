namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>Where a module stands in the stack of an emitter (ADR-0656). The groups run in the order of the values.</summary>
public enum EmitterModuleGroup
{
    Emission,
    Birth,
    Forces,
    Move,
    AfterMove,
    Look,
    Drawing,
}

/// <summary>What a module type is: its key in a file, its name in the editor, its group and how many an emitter takes.</summary>
public sealed class EmitterModuleType
{
    private EmitterModuleType(string key, string label, EmitterModuleGroup group, bool allowsMany, bool isFixed, Func<EmitterModule> create, EmitterModuleSetting[] settings)
    {
        Key = key;
        Label = label;
        Group = group;
        AllowsMany = allowsMany;
        IsFixed = isFixed;
        Create = create;
        Settings = settings;
    }

    public string Key { get; }

    public string Label { get; }

    public EmitterModuleGroup Group { get; }

    public bool AllowsMany { get; }

    /// <summary>True for a module every emitter has once, and that cannot be removed, switched off or moved.</summary>
    public bool IsFixed { get; }

    /// <summary>A new module of this type, with its defaults.</summary>
    public Func<EmitterModule> Create { get; }

    /// <summary>The settings of a module of this type, in the order a file writes them.</summary>
    public IReadOnlyList<EmitterModuleSetting> Settings { get; }

    public static EmitterModuleType Rate { get; } = new("rate", "Rate", EmitterModuleGroup.Emission, true, false, static () => new RateModule(), EmitterModuleSettings.Rate);

    public static EmitterModuleType Bursts { get; } = new("bursts", "Bursts", EmitterModuleGroup.Emission, true, false, static () => new BurstsModule(), EmitterModuleSettings.Bursts);

    public static EmitterModuleType Particle { get; } = new("particle", "Particle", EmitterModuleGroup.Birth, false, true, static () => new ParticleModule(), EmitterModuleSettings.Particle);

    public static EmitterModuleType Shape { get; } = new("shape", "Shape", EmitterModuleGroup.Birth, false, false, static () => new ShapeModule(), EmitterModuleSettings.Shape);

    public static EmitterModuleType AddVelocity { get; } = new("add_velocity", "Add Velocity", EmitterModuleGroup.Birth, true, false, static () => new AddVelocityModule(), EmitterModuleSettings.AddVelocity);

    public static EmitterModuleType Flip { get; } = new("flip", "Flip", EmitterModuleGroup.Birth, false, false, static () => new FlipModule(), EmitterModuleSettings.Flip);

    public static EmitterModuleType Gravity { get; } = new("gravity", "Gravity", EmitterModuleGroup.Forces, true, false, static () => new GravityModule(), EmitterModuleSettings.Gravity);

    public static EmitterModuleType Attraction { get; } = new("attraction", "Attraction", EmitterModuleGroup.Forces, true, false, static () => new AttractionModule(), EmitterModuleSettings.ForceFromPointOrAxis);

    public static EmitterModuleType Vortex { get; } = new("vortex", "Vortex", EmitterModuleGroup.Forces, true, false, static () => new VortexModule(), EmitterModuleSettings.ForceAroundAxis);

    public static EmitterModuleType Directional { get; } = new("directional", "Directional", EmitterModuleGroup.Forces, true, false, static () => new DirectionalModule(), EmitterModuleSettings.Directional);

    public static EmitterModuleType Drag { get; } = new("drag", "Drag", EmitterModuleGroup.Forces, false, false, static () => new DragModule(), EmitterModuleSettings.Drag);

    public static EmitterModuleType Move { get; } = new("move", "Move", EmitterModuleGroup.Move, false, true, static () => new MoveModule(), EmitterModuleSettings.Move);

    public static EmitterModuleType SpeedOverLife { get; } = new("speed_over_life", "Speed over Life", EmitterModuleGroup.Move, true, false, static () => new SpeedOverLifeModule(), EmitterModuleSettings.SpeedOverLife);

    public static EmitterModuleType Ground { get; } = new("ground", "Ground Collision", EmitterModuleGroup.Move, false, false, static () => new GroundModule(), EmitterModuleSettings.Ground);

    public static EmitterModuleType Orbit { get; } = new("orbit", "Orbit", EmitterModuleGroup.AfterMove, true, false, static () => new OrbitModule(), EmitterModuleSettings.ForceAroundAxis);

    public static EmitterModuleType Radial { get; } = new("radial", "Radial", EmitterModuleGroup.AfterMove, true, false, static () => new RadialModule(), EmitterModuleSettings.ForceFromPointOrAxis);

    public static EmitterModuleType Damping { get; } = new("damping", "Damping", EmitterModuleGroup.AfterMove, false, false, static () => new DampingModule(), EmitterModuleSettings.Damping);

    public static EmitterModuleType SizeOverLife { get; } = new("size_over_life", "Size over Life", EmitterModuleGroup.Look, true, false, static () => new SizeOverLifeModule(), EmitterModuleSettings.SizeOverLife);

    public static EmitterModuleType AlphaOverLife { get; } = new("alpha_over_life", "Alpha over Life", EmitterModuleGroup.Look, true, false, static () => new AlphaOverLifeModule(), EmitterModuleSettings.AlphaOverLife);

    public static EmitterModuleType ColorOverLife { get; } = new("color_over_life", "Color over Life", EmitterModuleGroup.Look, true, false, static () => new ColorOverLifeModule(), EmitterModuleSettings.ColorOverLife);

    public static EmitterModuleType MeshRotation { get; } = new("mesh_rotation", "Mesh Rotation", EmitterModuleGroup.Birth, false, false, static () => new MeshRotationModule(), EmitterModuleSettings.MeshRotation);

    public static EmitterModuleType Draw { get; } = new("draw", "Draw", EmitterModuleGroup.Drawing, false, true, static () => new DrawModule(), EmitterModuleSettings.Draw);

    public static EmitterModuleType Flipbook { get; } = new("flipbook", "Flipbook", EmitterModuleGroup.Drawing, false, false, static () => new FlipbookModule(), EmitterModuleSettings.Flipbook);

    public static EmitterModuleType Ribbon { get; } = new("ribbon", "Ribbon", EmitterModuleGroup.Drawing, false, false, static () => new RibbonModule(), EmitterModuleSettings.Ribbon);

    /// <summary>Every type, in the order of the groups. The list is closed: a plugin cannot add one.</summary>
    public static IReadOnlyList<EmitterModuleType> All { get; } =
    [
        Rate, Bursts, Particle, Shape, AddVelocity, Flip, MeshRotation, Gravity, Attraction, Vortex, Directional, Drag, Move, SpeedOverLife, Ground, Orbit, Radial, Damping,
        SizeOverLife, AlphaOverLife, ColorOverLife, Draw, Flipbook, Ribbon,
    ];
}

/// <summary>
/// One module of the stack of an emitter (ADR-0656). Which modules a stack holds, their order and whether they are enabled are
/// read when the runtime of the emitter is built; the settings of a module are read at each step, unless it says otherwise.
/// </summary>
public abstract class EmitterModule
{
    public abstract EmitterModuleType Type { get; }

    /// <summary>A disabled module keeps its settings and behaves as if it were not in the stack.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>The settings bound to a parameter of the effect, by the key of the setting (ADR-0657).</summary>
    public Dictionary<string, ParticleParameterBinding> Bindings { get; } = new(StringComparer.Ordinal);

    internal virtual void Validate(List<string> errors, string label)
    {
    }
}
