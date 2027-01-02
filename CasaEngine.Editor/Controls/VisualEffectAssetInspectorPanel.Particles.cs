#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls;

// ADR-0657: what a particles element gives the parameters of its particle effect.
internal sealed partial class VisualEffectAssetInspectorPanel
{
    internal enum ParticleGivenSource
    {
        Default,
        Constant,
        EffectParameter,
    }

    private static readonly string[] VectorComponents = { "X", "Y", "Z" };
    private static readonly string[] ColorComponents = { "R", "G", "B", "A" };

    private void BuildParticleParameterRows(InspectorNodeBuilder group, int index)
    {
        if (ElementAt<VisualEffectParticlesElement>(index) is not { } element)
        {
            return;
        }

        // Read when the rows are built, not at each refresh of them.
        ParticleEffectAsset? particle = EditorParticleParameterOverrides.TryReadEffect(element.ParticleAssetId);
        if (particle == null)
        {
            return;
        }

        List<string> unknown = element.Parameters.Keys
            .Where(name => particle.FindParameter(name) == null)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
        if (particle.Parameters.Count == 0 && unknown.Count == 0)
        {
            return;
        }

        InspectorNodeBuilder parameters = group.Group("parameters", "Particle parameters");
        foreach (ParticleParameter parameter in particle.Parameters)
        {
            BuildParticleParameterRow(parameters, index, element, parameter);
        }

        foreach (string name in unknown)
        {
            parameters.Property(
                $"unknown_{name}",
                new InspectorProperty<bool>(
                    () => ElementAt<VisualEffectParticlesElement>(index)?.Parameters.ContainsKey(name) == true,
                    keep => keep || SetParticleGiven(index, name, null)),
                $"{name} (unknown)",
                "The particle effect declares no parameter of this name: the effect does not start. Clear the box to remove it.");
        }
    }

    private void BuildParticleParameterRow(InspectorNodeBuilder group, int index, VisualEffectParticlesElement element, ParticleParameter parameter)
    {
        string name = parameter.Name;
        int length = parameter.Type switch { ParticleParameterType.Number => 1, ParticleParameterType.Vector => 3, _ => 4 };
        group.Property(
            $"given_{name}",
            new InspectorProperty<ParticleGivenSource>(
                    () => SourceOf(index, name),
                    source => SetParticleSource(index, parameter, source))
                .WithDefaultValue(ParticleGivenSource.Default),
            name,
            "Default: the value of the particle effect. Constant: a value of this element. EffectParameter: parameters of this visual effect.");

        if (!element.Parameters.TryGetValue(name, out VisualEffectParticleParameter? given))
        {
            return;
        }

        if (given.Value is { } constant && constant.Length == length)
        {
            BuildParticleConstantRow(group, index, parameter);
        }
        else if (length == 1 && given.Parameter != null)
        {
            group.Property(
                $"from_{name}",
                new InspectorProperty<string>(
                    () => ElementAt<VisualEffectParticlesElement>(index)?.Parameters.GetValueOrDefault(name)?.Parameter ?? string.Empty,
                    value => SetParticleNumberSource(index, name, value.Trim())),
                $"{name}: effect parameter");
        }
        else if (given.Parameters is { } names && names.Length == length && length > 1)
        {
            string[] labels = length == 3 ? VectorComponents : ColorComponents;
            for (int component = 0; component < length; component++)
            {
                int slot = component;
                group.Property(
                    $"from_{name}_{labels[slot]}",
                    new InspectorProperty<string>(
                        () => ElementAt<VisualEffectParticlesElement>(index)?.Parameters.GetValueOrDefault(name)?.Parameters is { } current
                            && slot < current.Length ? current[slot] : string.Empty,
                        value => SetParticleComponentSource(index, name, slot, value.Trim())),
                    $"{name} {labels[slot]}: effect parameter",
                    "Empty: this component keeps the default of the particle effect.");
            }
        }
        else
        {
            group.Property(
                $"mismatch_{name}",
                new InspectorProperty<string>(() => "Does not fit the type of the parameter: choose the source again."),
                $"{name}: problem");
        }
    }

    private void BuildParticleConstantRow(InspectorNodeBuilder group, int index, ParticleParameter parameter)
    {
        string name = parameter.Name;
        float[] Read() => ElementAt<VisualEffectParticlesElement>(index)?.Parameters.GetValueOrDefault(name)?.Value ?? ComponentsOf(parameter);
        bool Write(float[] value) => SetParticleGiven(index, name, new VisualEffectParticleParameter { Value = value });

        switch (parameter.Type)
        {
            case ParticleParameterType.Number:
                group.Property(
                    $"value_{name}",
                    new InspectorProperty<float>(() => Read()[0], value => Write(new[] { parameter.Limit(value) }))
                        .WithMetadata(new InspectorPropertyMetadata { Minimum = parameter.Minimum, Maximum = parameter.Maximum }),
                    $"{name}: value");
                break;
            case ParticleParameterType.Vector:
                group.Property(
                    $"value_{name}",
                    new InspectorProperty<Vector3>(
                        () => Read() is { Length: 3 } v ? new Vector3(v[0], v[1], v[2]) : Vector3.Zero,
                        value => Write(new[] { value.X, value.Y, value.Z })),
                    $"{name}: value");
                break;
            default:
                group.Property(
                    $"value_{name}",
                    new InspectorProperty<Color>(
                        () => Read() is { Length: 4 } c ? new Color(new Vector4(c[0], c[1], c[2], c[3])) : Color.White,
                        value =>
                        {
                            Vector4 color = value.ToVector4();
                            return Write(new[] { color.X, color.Y, color.Z, color.W });
                        }),
                    $"{name}: value");
                break;
        }
    }

    private static float[] ComponentsOf(ParticleParameter parameter)
    {
        ParticleParameterValue value = EditorParticleParameterOverrides.DefaultOf(parameter);
        Vector4 color = value.Color.ToVector4();
        return parameter.Type switch
        {
            ParticleParameterType.Number => new[] { value.Number },
            ParticleParameterType.Vector => new[] { value.Vector.X, value.Vector.Y, value.Vector.Z },
            _ => new[] { color.X, color.Y, color.Z, color.W },
        };
    }

    private ParticleGivenSource SourceOf(int index, string name)
        => ElementAt<VisualEffectParticlesElement>(index)?.Parameters.GetValueOrDefault(name) switch
        {
            null => ParticleGivenSource.Default,
            { Value: not null } => ParticleGivenSource.Constant,
            _ => ParticleGivenSource.EffectParameter,
        };

    private bool SetParticleSource(int index, ParticleParameter parameter, ParticleGivenSource source)
    {
        if (SourceOf(index, parameter.Name) == source && source == ParticleGivenSource.Default)
        {
            return true;
        }

        VisualEffectParticleParameter? given = null;
        if (source == ParticleGivenSource.Constant)
        {
            given = new VisualEffectParticleParameter { Value = ComponentsOf(parameter) };
        }
        else if (source == ParticleGivenSource.EffectParameter)
        {
            if (parameter.Type != ParticleParameterType.Number)
            {
                given = new VisualEffectParticleParameter { Parameters = Enumerable.Repeat(string.Empty, parameter.Type == ParticleParameterType.Vector ? 3 : 4).ToArray() };
            }
            else if (_asset?.Parameters.Count > 0)
            {
                given = new VisualEffectParticleParameter { Parameter = _asset.Parameters[0].Name };
            }
            else
            {
                SetStatus("The visual effect declares no parameter: add one first.");
                return false;
            }
        }

        return SetParticleGiven(index, parameter.Name, given, rebuild: true);
    }

    private bool SetParticleNumberSource(int index, string name, string source)
    {
        if (!DeclaresParameter(source))
        {
            SetStatus($"The visual effect declares no parameter '{source}'.");
            return false;
        }

        return SetParticleGiven(index, name, new VisualEffectParticleParameter { Parameter = source });
    }

    private bool SetParticleComponentSource(int index, string name, int slot, string source)
    {
        if (source.Length > 0 && !DeclaresParameter(source))
        {
            SetStatus($"The visual effect declares no parameter '{source}'.");
            return false;
        }

        if (ElementAt<VisualEffectParticlesElement>(index)?.Parameters.GetValueOrDefault(name)?.Parameters is not { } current
            || slot >= current.Length)
        {
            return false;
        }

        string[] names = (string[])current.Clone();
        names[slot] = source;
        return SetParticleGiven(index, name, new VisualEffectParticleParameter { Parameters = names });
    }

    private bool DeclaresParameter(string name) => _asset?.Parameters.Exists(parameter => parameter.Name == name) == true;

    private bool SetParticleGiven(int index, string name, VisualEffectParticleParameter? given, bool rebuild = false)
        => TryEdit(
            $"Particle parameter {name}",
            () =>
            {
                if (ElementAt<VisualEffectParticlesElement>(index) is not { } element)
                {
                    return "There is no such element.";
                }

                if (given == null)
                {
                    element.Parameters.Remove(name);
                }
                else
                {
                    element.Parameters[name] = given;
                }

                return null;
            },
            rebuild || given == null);
}
