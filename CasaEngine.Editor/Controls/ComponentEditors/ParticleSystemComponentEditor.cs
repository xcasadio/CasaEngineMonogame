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
    private int _shownUnused;

    private ParticleSystemComponent Particles => (ParticleSystemComponent)Component;

    public ParticleSystemComponentEditor(MGWindow window, ParticleSystemComponent component)
        : base(window, component)
    {
    }

    // A value nothing reads can be removed, and undoing brings it back: both change the rows.
    public override bool NeedsRebuild => !ReferenceEquals(_shownRuntime, Particles.RuntimeInstance) || _shownUnused != CountUnused();

    protected override void AddAdditionalSections(InspectorBuilder builder)
    {
        base.AddAdditionalSections(builder);
        _shownRuntime = Particles.RuntimeInstance;
        _shownUnused = CountUnused();

        IReadOnlyList<ParticleParameter> parameters = Particles.ParticleEffectAsset?.Parameters;
        if (parameters == null)
        {
            return;
        }

        string[] unused = Particles.ParameterOverrides
            .Where(entry => IsUnused(entry.Key, entry.Value))
            .Select(entry => entry.Key)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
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
            category.CustomRow("unused", CreateMessage($"Kept with the entity and not used by the effect: {string.Join(", ", unused)}."), spansRow: true);
            // The buttons need a window; without one (the tests) only the message is listed.
            if (Window != null)
            {
                foreach (string name in unused)
                {
                    category.CustomRow("unused_" + name, EditorPanelControls.CreateTextButton(Window, $"Remove '{name}'",
                        () => EditorWorldOperations.RemoveParticleParameter(
                            EffectiveHistoryContext, Particles, name, BuildComponentCommandDescription(name))), spansRow: true);
                }
            }
        }
    }

    private bool IsUnused(string name, ParticleParameterValue value)
        => Particles.ParticleEffectAsset.FindParameter(name)?.Type != value.Type;

    private int CountUnused()
    {
        if (Particles.ParticleEffectAsset == null)
        {
            return 0;
        }

        int count = 0;
        foreach (KeyValuePair<string, ParticleParameterValue> entry in Particles.ParameterOverrides)
        {
            if (IsUnused(entry.Key, entry.Value))
            {
                count++;
            }
        }

        return count;
    }

    private void AddParameterRow(InspectorNodeBuilder category, ParticleParameter parameter)
    {
        ParticleParameterValue declared = ParticleParameterValue.DefaultOf(parameter);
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
