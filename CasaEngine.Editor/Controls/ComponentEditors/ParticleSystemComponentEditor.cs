using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>A particle component: its properties, then the values it gives the parameters of its effect (ADR-0657).</summary>
public sealed class ParticleSystemComponentEditor : TransformComponentEditor
{
    private ParticleRuntimeInstance _shownRuntime;

    private ParticleSystemComponent Particles => (ParticleSystemComponent)Component;

    public ParticleSystemComponentEditor(MGWindow window, ParticleSystemComponent component)
        : base(window, component)
    {
    }

    public override bool NeedsRebuild => !ReferenceEquals(_shownRuntime, Particles.RuntimeInstance);

    protected override void AddAdditionalSections(InspectorBuilder builder)
    {
        base.AddAdditionalSections(builder);
        _shownRuntime = Particles.RuntimeInstance;

        IReadOnlyList<ParticleParameter> parameters = Particles.ParticleEffectAsset?.Parameters;
        if (parameters == null)
        {
            return;
        }

        string unused = string.Join(", ", Particles.ParameterOverrides
            .Where(entry => Particles.ParticleEffectAsset.FindParameter(entry.Key)?.Type != entry.Value.Type)
            .Select(entry => entry.Key)
            .OrderBy(name => name, StringComparer.Ordinal));
        if (parameters.Count == 0 && unused.Length == 0)
        {
            return;
        }

        InspectorNodeBuilder category = builder.Category("parameters", "Parameters");
        foreach (ParticleParameter parameter in parameters)
        {
            AddParameterRow(category, parameter);
        }

        if (unused.Length > 0)
        {
            category.CustomRow("unused", CreateMessage($"Kept with the entity and not used by the effect: {unused}."), spansRow: true);
        }
    }

    private void AddParameterRow(InspectorNodeBuilder category, ParticleParameter parameter)
    {
        ParticleParameterValue declared = EditorParticleParameterOverrides.DefaultOf(parameter);
        switch (parameter.Type)
        {
            case ParticleParameterType.Number:
                category.Property(parameter.Name, CreateParameterProperty(
                            parameter,
                            () => EditorParticleParameterOverrides.ValueOf(Particles, parameter).Number,
                            ParticleParameterValue.From)
                        .WithDefaultValue(declared.Number)
                        .WithMetadata(new InspectorPropertyMetadata { Minimum = parameter.Minimum, Maximum = parameter.Maximum }),
                    parameter.Name);
                break;
            case ParticleParameterType.Vector:
                category.Property(parameter.Name, CreateParameterProperty(
                            parameter,
                            () => EditorParticleParameterOverrides.ValueOf(Particles, parameter).Vector,
                            ParticleParameterValue.From)
                        .WithDefaultValue(declared.Vector),
                    parameter.Name);
                break;
            default:
                category.Property(parameter.Name, CreateParameterProperty(
                            parameter,
                            () => EditorParticleParameterOverrides.ValueOf(Particles, parameter).Color,
                            ParticleParameterValue.From)
                        .WithDefaultValue(declared.Color),
                    parameter.Name);
                break;
        }
    }

    // Not CreateProperty: undoing has to give back whether the entity had a value of its own.
    private InspectorProperty<T> CreateParameterProperty<T>(ParticleParameter parameter, Func<T> getter, Func<T, ParticleParameterValue> toValue)
        => new(getter, value => EditorWorldOperations.SetParticleParameter(
            EffectiveHistoryContext,
            Particles,
            parameter,
            toValue(value),
            BuildComponentCommandDescription(parameter.Name)));
}
