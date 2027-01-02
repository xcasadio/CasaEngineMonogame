using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Runtime;

/// <summary>
/// The modules of one emitter as one instance plays them (ADR-0657). A module with a binding is replaced by a copy that belongs
/// to the instance and is read again from the asset, with the values of the parameters, at the start of each step: the asset is
/// never written and the loops over the particles do not know the parameters. Allocates only when it is built.
/// </summary>
internal sealed class ParticleModuleBinder
{
    private readonly struct Link(EmitterModuleSetting setting, int parameter, ParticleBindingMode mode)
    {
        public readonly EmitterModuleSetting Setting = setting;
        public readonly int Parameter = parameter;
        public readonly ParticleBindingMode Mode = mode;
        public readonly bool IsForceAmount = setting.Key is "strength" or "over_lifetime";
    }

    private sealed class Bound
    {
        public EmitterModule Source;
        public EmitterModule Copy;
        public Link[] Links;
        public FloatCurve[] Curves;
        public ColorGradient[] Gradients;

        /// <summary>The place of a force among the enabled forces, or -1.</summary>
        public int Force = -1;
    }

    private readonly ParticleParameterSet _parameters;
    private readonly Bound[] _bound;

    /// <summary>The emitter as this instance plays it: only its modules and its capacity are meant to be read.</summary>
    public ParticleEmitterDefinition Stack { get; }

    private ParticleModuleBinder(ParticleEmitterDefinition definition, ParticleParameterSet parameters, List<Bound> bound, ParticleEmitterDefinition stack)
    {
        _parameters = parameters;
        _bound = bound.ToArray();
        Stack = stack;
    }

    /// <summary>The binder of an emitter, or null when none of its modules is bound to a parameter of the instance.</summary>
    public static ParticleModuleBinder Create(ParticleEmitterDefinition definition, ParticleParameterSet parameters)
    {
        if (parameters == null || parameters.Count == 0)
        {
            return null;
        }

        var bound = new List<Bound>();
        var stack = new ParticleEmitterDefinition { MaxParticles = definition.MaxParticles, SimulationSpace = definition.SimulationSpace };
        stack.Modules.Clear();
        int forces = 0;
        foreach (EmitterModule module in definition.Modules)
        {
            int force = module is ForceModule { Enabled: true } ? forces++ : -1;
            var links = new List<Link>();
            foreach (EmitterModuleSetting setting in module.Type.Settings)
            {
                if (module.Bindings.TryGetValue(setting.Key, out ParticleParameterBinding binding)
                    && parameters.IndexOf(binding.Parameter) is var index and >= 0
                    && setting.Accepts(parameters[index].Type, binding.Mode))
                {
                    links.Add(new Link(setting, index, binding.Mode));
                }
            }

            if (links.Count == 0)
            {
                stack.Modules.Add(module);
                continue;
            }

            EmitterModule copy = module.Type.Create();
            copy.Enabled = module.Enabled;
            stack.Modules.Add(copy);
            bound.Add(new Bound
            {
                Source = module,
                Copy = copy,
                Links = links.ToArray(),
                Curves = new FloatCurve[links.Count],
                Gradients = new ColorGradient[links.Count],
                Force = force,
            });
        }

        if (bound.Count == 0)
        {
            return null;
        }

        var binder = new ParticleModuleBinder(definition, parameters, bound, stack);
        binder.Apply(null);
        return binder;
    }

    /// <summary>Reads the bound modules again; <paramref name="forces"/> is given what the parameters do to the forces.</summary>
    public void Apply(ParticleForceField forces)
    {
        for (int moduleIndex = 0; moduleIndex < _bound.Length; moduleIndex++)
        {
            Bound bound = _bound[moduleIndex];
            IReadOnlyList<EmitterModuleSetting> settings = bound.Source.Type.Settings;
            for (int index = 0; index < settings.Count; index++)
            {
                settings[index].Copy(bound.Source, bound.Copy);
            }

            float amount = 1.0f;
            for (int index = 0; index < bound.Links.Length; index++)
            {
                Link link = bound.Links[index];
                ref readonly ParticleParameterValue value = ref _parameters[link.Parameter];
                if (bound.Force >= 0 && link.IsForceAmount)
                {
                    // The strength of a force is drawn at birth: the parameter acts on what is read of it, for every particle.
                    amount *= value.Number;
                    continue;
                }

                ApplyLink(bound, index, link, in value);
            }

            if (forces != null && bound.Force >= 0)
            {
                forces.Refresh(bound.Force, (ForceModule)bound.Copy, amount);
            }
        }
    }

    private static void ApplyLink(Bound bound, int index, in Link link, in ParticleParameterValue value)
    {
        EmitterModule source = bound.Source;
        EmitterModule target = bound.Copy;
        bool replaces = link.Mode == ParticleBindingMode.Replace;
        double minimum = link.Setting.Minimum ?? double.NegativeInfinity;
        double maximum = link.Setting.Maximum ?? double.PositiveInfinity;
        switch (link.Setting)
        {
            case EmitterModuleSetting<float> number:
                number.Write(target, Limit(replaces ? value.Number : number.Read(source) * value.Number, minimum, maximum));
                break;
            case EmitterModuleSetting<float?> optional:
                float? read = optional.Read(source);
                optional.Write(target, replaces ? Limit(value.Number, minimum, maximum)
                    : read is { } present ? Limit(present * value.Number, minimum, maximum) : null);
                break;
            case EmitterModuleSetting<FloatRange> range:
                FloatRange span = range.Read(source);
                range.Write(target, new FloatRange(Limit(span.Min * value.Number, minimum, maximum), Limit(span.Max * value.Number, minimum, maximum)));
                break;
            case EmitterModuleSetting<Vector2> pair:
                Vector2 plane = pair.Read(source);
                pair.Write(target, new Vector2(Limit(plane.X * value.Number, minimum, maximum), Limit(plane.Y * value.Number, minimum, maximum)));
                break;
            case EmitterModuleSetting<Vector2Range> pairs:
                Vector2Range planes = pairs.Read(source);
                pairs.Write(target, new Vector2Range(
                    new Vector2(Limit(planes.Min.X * value.Number, minimum, maximum), Limit(planes.Min.Y * value.Number, minimum, maximum)),
                    new Vector2(Limit(planes.Max.X * value.Number, minimum, maximum), Limit(planes.Max.Y * value.Number, minimum, maximum))));
                break;
            case EmitterModuleSetting<Vector3> vector:
                vector.Write(target, Scale(replaces && value.Type == ParticleParameterType.Vector ? Vector3.One : vector.Read(source),
                    Factor(in value), minimum, maximum));
                break;
            case EmitterModuleSetting<Vector3Range> box:
                Vector3Range vectors = box.Read(source);
                Vector3 factor = Factor(in value);
                box.Write(target, new Vector3Range(Scale(vectors.Min, factor, minimum, maximum), Scale(vectors.Max, factor, minimum, maximum)));
                break;
            case EmitterModuleSetting<Color> color:
                color.Write(target, replaces ? value.Color : Multiply(color.Read(source), value.Color));
                break;
            case EmitterModuleSetting<FloatCurve> curve:
                curve.Write(target, ScaledCurve(curve.Read(source), value.Number, ref bound.Curves[index]));
                break;
            case EmitterModuleSetting<ColorGradient> gradient:
                gradient.Write(target, Tinted(gradient.Read(source), value.Color, ref bound.Gradients[index]));
                break;
        }
    }

    // A number scales every axis; a vector, each by its own.
    private static Vector3 Factor(in ParticleParameterValue value)
        => value.Type == ParticleParameterType.Vector ? value.Vector : new Vector3(value.Number);

    private static Vector3 Scale(Vector3 value, Vector3 factor, double minimum, double maximum)
        => new(Limit(value.X * factor.X, minimum, maximum), Limit(value.Y * factor.Y, minimum, maximum), Limit(value.Z * factor.Z, minimum, maximum));

    // Kept inside what the setting accepts, and finite whatever the product.
    private static float Limit(float value, double minimum, double maximum)
        => (float)Math.Clamp(Math.Clamp(value, float.MinValue, float.MaxValue), minimum, maximum);

    private static Color Multiply(Color first, Color second)
        => new((byte)(first.R * second.R / 255), (byte)(first.G * second.G / 255), (byte)(first.B * second.B / 255), (byte)(first.A * second.A / 255));

    // Written again only when the curve of the asset or the factor has changed.
    private static FloatCurve ScaledCurve(FloatCurve source, float factor, ref FloatCurve scaled)
    {
        if (source == null)
        {
            return null;
        }

        scaled ??= new FloatCurve();
        bool same = scaled.Count == source.Count;
        for (int index = 0; same && index < source.Count; index++)
        {
            FloatCurveKey key = source.Keys[index];
            same = scaled.Keys[index] == new FloatCurveKey(key.Time, Limit(key.Value * factor, double.NegativeInfinity, double.PositiveInfinity));
        }

        if (!same)
        {
            scaled.Clear();
            for (int index = 0; index < source.Count; index++)
            {
                FloatCurveKey key = source.Keys[index];
                scaled.AddKey(key.Time, Limit(key.Value * factor, double.NegativeInfinity, double.PositiveInfinity));
            }
        }

        return scaled;
    }

    private static ColorGradient Tinted(ColorGradient source, Color tint, ref ColorGradient tinted)
    {
        if (source == null)
        {
            return null;
        }

        tinted ??= new ColorGradient();
        // A gradient without a colour key is white.
        int colors = source.ColorKeys.Count;
        bool same = tinted.ColorKeys.Count == Math.Max(1, colors) && tinted.AlphaKeys.Count == source.AlphaKeys.Count;
        for (int index = 0; same && index < tinted.ColorKeys.Count; index++)
        {
            same = tinted.ColorKeys[index] == TintedKey(source, index, tint);
        }

        for (int index = 0; same && index < source.AlphaKeys.Count; index++)
        {
            same = tinted.AlphaKeys[index] == TintedAlpha(source.AlphaKeys[index], tint);
        }

        if (!same)
        {
            tinted.Clear();
            for (int index = 0; index < Math.Max(1, colors); index++)
            {
                tinted.AddColorKey(TintedKey(source, index, tint));
            }

            for (int index = 0; index < source.AlphaKeys.Count; index++)
            {
                tinted.AddAlphaKey(TintedAlpha(source.AlphaKeys[index], tint));
            }
        }

        return tinted;
    }

    private static ColorGradientKey TintedKey(ColorGradient source, int index, Color tint)
    {
        if (source.ColorKeys.Count == 0)
        {
            return new ColorGradientKey(0f, tint);
        }

        ColorGradientKey key = source.ColorKeys[index];
        return new ColorGradientKey(key.Time, Multiply(key.Color, tint), key.Intensity);
    }

    private static AlphaGradientKey TintedAlpha(AlphaGradientKey key, Color tint)
        => new(key.Time, key.Alpha * (tint.A / 255f));
}
