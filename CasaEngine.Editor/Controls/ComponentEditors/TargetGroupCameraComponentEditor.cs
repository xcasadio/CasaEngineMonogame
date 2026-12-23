using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The Inspector of a <see cref="TargetGroupCameraComponent"/> (ADR-0399): its settings, then one group per named target, with
/// the entity picked among those of the world, its radius and "Remove", then "Add target". Each gesture is one history entry. A
/// value the component refuses is not written. A name the world lacks is shown marked "(missing)" and kept.
/// </summary>
public sealed class TargetGroupCameraComponentEditor : ComponentEditorBase
{
    private const string MissingSuffix = " (missing)";

    private TargetGroupCameraComponent Group => (TargetGroupCameraComponent)Component;

    public TargetGroupCameraComponentEditor(MGWindow window, TargetGroupCameraComponent component, Action refreshRequested = null)
        : base(window, component, refreshRequested)
    {
    }

    protected override void BuildInspector(InspectorBuilder builder)
    {
        var framing = builder.Category("Framing");
        AddSetting(framing, "Framing Size", group => group.FramingSize, (group, value) => group.FramingSize = value);
        AddSetting(framing, "Screen Position", group => group.ScreenPosition, (group, value) => group.ScreenPosition = value);
        AddSetting(framing, "Target Offset", group => group.TargetOffset, (group, value) => group.TargetOffset = value);
        AddSetting(framing, "Min Distance", group => group.MinDistance, (group, value) => group.MinDistance = value);
        AddSetting(framing, "Max Distance", group => group.MaxDistance, (group, value) => group.MaxDistance = value);

        var motion = builder.Category("Motion");
        AddSetting(motion, "Target Half Life Seconds", group => group.TargetHalfLifeSeconds, (group, value) => group.TargetHalfLifeSeconds = value);
        AddSetting(motion, "Distance Half Life Seconds", group => group.DistanceHalfLifeSeconds, (group, value) => group.DistanceHalfLifeSeconds = value);
        AddSetting(motion, "Member Blend Seconds", group => group.MemberBlendSeconds, (group, value) => group.MemberBlendSeconds = value);

        AddTargetsCategory(builder);
    }

    /// <summary>A setting of the component. A copy tries the value first: the component alone says which values it accepts.</summary>
    private void AddSetting<T>(InspectorNodeBuilder category, string label, Func<TargetGroupCameraComponent, T> read, Action<TargetGroupCameraComponent, T> write)
    {
        string description = BuildComponentCommandDescription(label);
        category.Property(
            label,
            new InspectorProperty<T>(
                () => read(Group),
                value =>
                {
                    if (!IsAccepted(write, value) || EditorHistoryService.Current.RefuseWhileSuspended(description))
                    {
                        return false;
                    }

                    ApplyValueChange(description, () => read(Group), next => write(Group, next), value);
                    return true;
                }),
            label);
    }

    private bool IsAccepted<T>(Action<TargetGroupCameraComponent, T> write, T value)
    {
        try
        {
            write(Group.Clone(), value);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    /// <summary>
    /// The named targets. The buttons need a window; without one (the tests) only the properties are listed, and the gestures are
    /// driven by the internal methods.
    /// </summary>
    private void AddTargetsCategory(InspectorBuilder builder)
    {
        var category = builder.Category("Targets");
        int count = Group.GetNamedTargets().Length;
        for (int index = 0; index < count; index++)
        {
            int entry = index;
            var group = category.Group($"target{entry}", $"Target {entry + 1}");
            group.Property("entity", CreateTargetEntityProperty(entry), "Entity");
            group.Property("radius", CreateTargetRadiusProperty(entry), "Radius");
            if (Window != null)
            {
                group.CustomRow("remove", CreateButton("Remove", () => RemoveTargetEntry(entry)), spansRow: true);
            }
        }

        if (Window == null)
        {
            return;
        }

        if (FindCandidate() == null)
        {
            category.CustomRow("Message", CreateMessage("No other entity of the world can be added as a target."), spansRow: true);
            return;
        }

        category.CustomRow("add", CreateButton("Add target", () => AddTargetEntry()), spansRow: true);
    }

    /// <summary>
    /// Adds the first entity of the world, by name, that is neither the camera nor a target: one history entry. False when none
    /// is left or the history is suspended.
    /// </summary>
    internal bool AddTargetEntry()
    {
        string description = BuildComponentCommandDescription("add target");
        string candidate = FindCandidate();
        if (candidate == null || EditorHistoryService.Current.RefuseWhileSuspended(description))
        {
            return false;
        }

        ApplyTargets(description, [.. Group.GetNamedTargets(), new CameraGroupTargetData(candidate, TargetGroupCameraComponent.DefaultRadius)]);
        return true;
    }

    /// <summary>Removes the target at <paramref name="index"/>: one history entry. False for no such target or a suspended history.</summary>
    internal bool RemoveTargetEntry(int index)
    {
        string description = BuildComponentCommandDescription($"remove target {index + 1}");
        List<CameraGroupTargetData> next = Group.GetNamedTargets().ToList();
        if (index < 0 || index >= next.Count || EditorHistoryService.Current.RefuseWhileSuspended(description))
        {
            return false;
        }

        next.RemoveAt(index);
        ApplyTargets(description, next.ToArray());
        return true;
    }

    /// <summary>The entity of a target, among those of the world. The one of another target is refused.</summary>
    internal IInspectorProperty<CutsceneChoice> CreateTargetEntityProperty(int index)
    {
        var choices = new List<CutsceneChoice>();
        var names = new List<string>();
        foreach (string name in GetEntityNames())
        {
            choices.Add(new CutsceneChoice(name, name));
            names.Add(name);
        }

        return new CutsceneBindingComponentEditor.BindingChoiceProperty<string>(
            choices,
            names,
            () => FindNamedTarget(index)?.EntityName ?? string.Empty,
            name => new CutsceneChoice(name + MissingSuffix, name),
            name => FindIndex(name) is var other && (other < 0 || other == index)
                && WriteTarget(index, $"target {index + 1} entity", target => target with { EntityName = name }));
    }

    /// <summary>The radius of a target, in world units: zero or more.</summary>
    internal InspectorProperty<float> CreateTargetRadiusProperty(int index)
        => new(
            () => FindNamedTarget(index)?.Radius ?? 0f,
            value => value >= 0f && float.IsFinite(value)
                && WriteTarget(index, $"target {index + 1} radius", target => target with { Radius = value }));

    private bool WriteTarget(int index, string subject, Func<CameraGroupTargetData, CameraGroupTargetData> change)
    {
        string description = BuildComponentCommandDescription(subject);
        CameraGroupTargetData[] next = Group.GetNamedTargets();
        if (index >= next.Length || EditorHistoryService.Current.RefuseWhileSuspended(description))
        {
            return false;
        }

        next[index] = change(next[index]);
        ApplyTargets(description, next);
        return true;
    }

    private void ApplyTargets(string description, CameraGroupTargetData[] next)
    {
        ApplyValueChange(
            description,
            () => new TargetList(Group.GetNamedTargets()),
            list => Group.SetNamedTargets(list.Items),
            new TargetList(next),
            RefreshRequested);
    }

    //  Read at every frame by the inspector: no copy of the list.
    private CameraGroupTarget FindNamedTarget(int index)
    {
        IReadOnlyList<CameraGroupTarget> targets = Group.Targets;
        for (int position = 0; position < targets.Count; position++)
        {
            if (targets[position].EntityName.Length > 0 && index-- == 0)
            {
                return targets[position];
            }
        }

        return null;
    }

    private int FindIndex(string name)
        => Array.FindIndex(Group.GetNamedTargets(), target => string.Equals(target.EntityName, name, StringComparison.Ordinal));

    private string FindCandidate() => GetEntityNames().FirstOrDefault(name => FindIndex(name) < 0);

    private IEnumerable<string> GetEntityNames()
    {
        if (Component.Owner?.World == null)
        {
            return [];
        }

        return CutsceneBindingSlots.GetEntityNames(Component.Owner.World.Entities)
            .Where(name => !string.Equals(name, Component.Owner.Name, StringComparison.Ordinal));
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(Window, _ => onClick());
        button.SetContent(new MGTextBlock(Window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    /// <summary>The targets, compared by value, so that a gesture that changes nothing adds no history entry.</summary>
    private sealed class TargetList(CameraGroupTargetData[] items) : IEquatable<TargetList>
    {
        public CameraGroupTargetData[] Items { get; } = items;

        public bool Equals(TargetList other) => other != null && Items.AsSpan().SequenceEqual(other.Items);

        public override bool Equals(object obj) => Equals(obj as TargetList);

        public override int GetHashCode() => Items.Length;
    }
}
