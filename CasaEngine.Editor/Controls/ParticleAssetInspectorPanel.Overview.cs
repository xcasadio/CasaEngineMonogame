using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles.Authoring;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls;

// System Overview: the module stack of each emitter by section and group, and the list of the modules that can be added.
public partial class ParticleAssetInspectorPanel
{
    /// <summary>The sections of a stack and the groups of each, in the order they run.</summary>
    private static readonly (string Label, EmitterModuleGroup[] Groups)[] Sections =
    [
        ("Emission", [EmitterModuleGroup.Emission]),
        ("Birth", [EmitterModuleGroup.Birth]),
        ("Update", [EmitterModuleGroup.Forces, EmitterModuleGroup.Move, EmitterModuleGroup.AfterMove, EmitterModuleGroup.Look]),
        ("Drawing", [EmitterModuleGroup.Drawing]),
    ];

    private static string GroupLabel(EmitterModuleGroup group) => group switch
    {
        EmitterModuleGroup.AfterMove => "After the move",
        _ => group.ToString(),
    };

    private SystemOverviewCanvas.Row[] BuildOverviewRows(int emitterIndex)
    {
        ParticleEmitterDefinition emitter = _particleAsset.Emitters[emitterIndex];
        var rows = new List<SystemOverviewCanvas.Row>();
        var ordinals = new Dictionary<EmitterModuleType, int>();
        var emitterId = GetEmitterId(emitterIndex);
        for (int section = 0; section < Sections.Length; section++)
        {
            var (label, groups) = Sections[section];
            int shown = section;
            rows.Add(new SystemOverviewCanvas.Row(emitterId, label)
            {
                Kind = SystemOverviewCanvas.RowKind.Section,
                Add = position => CreateAddModuleMenu(emitterIndex, shown).TryOpenContextMenu(position),
            });
            foreach (EmitterModuleGroup group in groups)
            {
                bool headed = groups.Length == 1;
                for (int moduleIndex = 0; moduleIndex < emitter.Modules.Count; moduleIndex++)
                {
                    EmitterModule module = emitter.Modules[moduleIndex];
                    if (module.Type.Group != group)
                    {
                        continue;
                    }

                    if (!headed)
                    {
                        headed = true;
                        rows.Add(new SystemOverviewCanvas.Row(emitterId, GroupLabel(group)) { Kind = SystemOverviewCanvas.RowKind.Group });
                    }

                    ordinals.TryGetValue(module.Type, out int ordinal);
                    ordinals[module.Type] = ++ordinal;
                    int index = moduleIndex;
                    bool isFixed = module.Type.IsFixed;
                    rows.Add(new SystemOverviewCanvas.Row(GetModuleId(emitterIndex, moduleIndex), ordinal == 1 ? module.Type.Label : $"{module.Type.Label} {ordinal}")
                    {
                        IsFixed = isFixed,
                        Checked = isFixed ? null : module.Enabled,
                        Toggle = isFixed ? null : () => SetModuleEnabled(emitterIndex, index, !module.Enabled),
                        Summary = module.Enabled ? Summarize(module, ordinal) : "off",
                    });
                }
            }
        }

        return rows.ToArray();
    }

    // The few words System Overview shows at the right of a module.
    private static string Summarize(EmitterModule module, int ordinal) => module switch
    {
        RateModule rate => $"{Number(rate.Rate)} /s",
        BurstsModule bursts => bursts.Bursts.Count == 1 ? "1 burst" : $"{bursts.Bursts.Count} bursts",
        ParticleModule or Framework.Particles.Authoring.MoveModule => "always there",
        ShapeModule shape => shape.ShapeType.ToString(),
        AddVelocityModule velocity => velocity.Velocity.Min == velocity.Velocity.Max ? $"{Vector(velocity.Velocity.Min)} m/s" : "random",
        GravityModule gravity => $"{Vector(gravity.Acceleration)} m/s²",
        ForceModule force => force.Strength.Min == force.Strength.Max
            ? $"{Number(force.Strength.Min)} {StrengthUnit(force)}"
            : $"{Number(force.Strength.Min)} to {Number(force.Strength.Max)} {StrengthUnit(force)}",
        DragModule drag => Number(drag.Drag),
        DampingModule damping => Vector(damping.Damping),
        GroundModule ground => $"y {Number(ground.GroundHeight)}",
        SpeedOverLifeModule or SizeOverLifeModule or AlphaOverLifeModule => ordinal == 1 ? "curve" : "multiplies the first",
        ColorOverLifeModule => ordinal == 1 ? "gradient" : "multiplies the first",
        DrawModule draw => $"{draw.RenderMode}, {draw.BlendMode}",
        FlipbookModule flipbook => $"{flipbook.Columns}×{flipbook.Rows}",
        _ => null,
    };

    private static string StrengthUnit(ForceModule force) => force.ForceType switch
    {
        ParticleForceType.Orbit => "°/s",
        ParticleForceType.Radial => "m/s",
        _ => "m/s²",
    };

    private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Vector(Vector3 value) => $"{Number(value.X)}, {Number(value.Y)}, {Number(value.Z)}";

    /// <summary>The modules a section offers to add to an emitter, each with the reason it cannot be added, or null.</summary>
    internal IReadOnlyList<(EmitterModuleType Type, string Reason)> GetAddableModules(int emitterIndex, string section)
    {
        ParticleEmitterDefinition emitter = _particleAsset.Emitters[emitterIndex];
        var result = new List<(EmitterModuleType, string)>();
        foreach (EmitterModuleGroup group in Array.Find(Sections, entry => entry.Label == section).Groups)
        {
            foreach (EmitterModuleType type in EmitterModuleType.All)
            {
                if (type.Group == group && !type.IsFixed)
                {
                    result.Add((type, EmitterModuleStackEditing.GetUnavailableReason(emitter, type)));
                }
            }
        }

        return result;
    }

    private MGContextMenu CreateAddModuleMenu(int emitterIndex, int section)
    {
        var (label, groups) = Sections[section];
        var menu = new MGContextMenu(_window, $"[b]Add Module — {label}[/b]");
        // The menu does not draw its header, and draws a disabled entry like an enabled one: the title is an entry of
        // its own, and what cannot be chosen is dimmed by its text.
        menu.AddButton($"[b]Add Module — {label}[/b]", _ => { }).IsEnabled = false;
        EmitterModuleGroup? headed = null;
        foreach (var (type, reason) in GetAddableModules(emitterIndex, label))
        {
            if (groups.Length > 1 && headed != type.Group)
            {
                headed = type.Group;
                menu.AddButton($"[opacity=0.6]{GroupLabel(type.Group)}[/opacity]", _ => { }).IsEnabled = false;
            }

            var button = menu.AddButton(reason == null ? type.Label : $"[opacity=0.45]{type.Label} ({reason})[/opacity]", _ => AddModule(emitterIndex, type));
            button.IsEnabled = reason == null;
        }

        return menu;
    }
}
