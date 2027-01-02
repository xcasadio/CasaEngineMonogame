using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>
/// One setting of a module type, described once (ADR-0656): its key in a file, its name in an editor, the type of its value and
/// the bounds an editor offers. Its default is the value a new module of the type holds.
/// </summary>
public class EmitterModuleSetting
{
    private readonly Func<EmitterModule, object> _get;
    private readonly Action<EmitterModule, object> _set;

    private protected EmitterModuleSetting(string key, string label, Type valueType, Func<EmitterModule, object> get, Action<EmitterModule, object> set)
    {
        Key = key;
        Label = label;
        ValueType = valueType;
        _get = get;
        _set = set;
    }

    public string Key { get; }

    public string Label { get; }

    public Type ValueType { get; }

    /// <summary>The lowest value an editor offers, or null. The validation of the module stays the authority.</summary>
    public double? Minimum { get; private init; }

    /// <summary>The highest value an editor offers, or null.</summary>
    public double? Maximum { get; private init; }

    /// <summary>The names of the values of a closed list, as a file writes them, or null for any other type.</summary>
    public IReadOnlyList<(string Name, object Value)> Choices { get; private init; }

    /// <summary>True when the setting can hold no value: a file then leaves its key out.</summary>
    public bool IsOptional => Nullable.GetUnderlyingType(ValueType) != null || !ValueType.IsValueType && ValueType != typeof(FloatCurve)
        && ValueType != typeof(ColorGradient) && ValueType != typeof(List<ParticleBurst>);

    /// <summary>
    /// True for a setting that may be bound to a parameter. Whole numbers, switches, choices and assets size memory or choose the
    /// drawing and are not; a grid of values is not, changing it while playing would allocate; the camera offset is not, <c>camera_offset_parameter</c> of a visual effect setting it already.
    /// </summary>
    public bool IsBindable => Choices == null && Key != "camera_offset"
        && (Accepts(ParticleParameterType.Number, ParticleBindingMode.Multiply) || Accepts(ParticleParameterType.Color, ParticleBindingMode.Multiply));

    /// <summary>True when a parameter of <paramref name="type"/> may be used on this setting in <paramref name="mode"/>.</summary>
    public bool Accepts(ParticleParameterType type, ParticleBindingMode mode)
    {
        if (Choices != null || Key == "camera_offset")
        {
            return false;
        }

        Type value = Nullable.GetUnderlyingType(ValueType) ?? ValueType;
        if (mode == ParticleBindingMode.Replace)
        {
            // Only a plain setting of the same type takes the value of the parameter: not a range, a curve or a gradient.
            return type switch
            {
                ParticleParameterType.Number => value == typeof(float),
                ParticleParameterType.Vector => value == typeof(Vector3),
                ParticleParameterType.Color => value == typeof(Color),
                _ => false,
            };
        }

        return type switch
        {
            ParticleParameterType.Number => value == typeof(float) || value == typeof(FloatRange) || value == typeof(Vector2)
                || value == typeof(Vector2Range) || value == typeof(Vector3) || value == typeof(Vector3Range)
                || value == typeof(FloatCurve),
            ParticleParameterType.Vector => value == typeof(Vector3) || value == typeof(Vector3Range),
            ParticleParameterType.Color => value == typeof(Color) || value == typeof(ColorGradient),
            _ => false,
        };
    }

    // Gives one module the value another holds, without boxing it.
    internal virtual void Copy(EmitterModule source, EmitterModule target) => _set(target, _get(source));

    public object GetValue(EmitterModule module) => _get(module);

    public void SetValue(EmitterModule module, object value) => _set(module, value);

    internal static EmitterModuleSetting Of<TModule, TValue>(
        string key, string label, Func<TModule, TValue> get, Action<TModule, TValue> set, double? minimum = null, double? maximum = null)
        where TModule : EmitterModule
        => new EmitterModuleSetting<TValue>(key, label, module => get((TModule)module), (module, value) => set((TModule)module, value))
        {
            Minimum = minimum,
            Maximum = maximum,
        };

    internal static EmitterModuleSetting Of<TModule, TValue>(
        string key, string label, Func<TModule, TValue> get, Action<TModule, TValue> set, (string Name, TValue Value)[] choices)
        where TModule : EmitterModule
        => new EmitterModuleSetting<TValue>(key, label, module => get((TModule)module), (module, value) => set((TModule)module, value))
        {
            Choices = Array.ConvertAll(choices, static choice => (choice.Name, (object)choice.Value)),
        };
}

// A setting that is read and written with its own type, so that the runtime can give it a value without allocating.
internal sealed class EmitterModuleSetting<TValue> : EmitterModuleSetting
{
    public EmitterModuleSetting(string key, string label, Func<EmitterModule, TValue> read, Action<EmitterModule, TValue> write)
        : base(key, label, typeof(TValue), module => read(module), (module, value) => write(module, (TValue)value))
    {
        Read = read;
        Write = write;
    }

    public Func<EmitterModule, TValue> Read { get; }

    public Action<EmitterModule, TValue> Write { get; }

    internal override void Copy(EmitterModule source, EmitterModule target) => Write(target, Read(source));
}
