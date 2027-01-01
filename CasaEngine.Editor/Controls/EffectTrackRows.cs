#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// What a document gives to <see cref="EffectTrackRows"/>: its tracks, and the edits of them through its own history. An edit returns
/// the reason it was refused, or null; a document that shows its refusals elsewhere returns null.
/// </summary>
internal interface IEffectTrackEditHost
{
    /// <summary>The track of a property now, or null.</summary>
    EffectTrack? FindTrack(VisualEffectProperty property);

    string? AddTrack(VisualEffectProperty property);

    string? RemoveTrack(VisualEffectProperty property);

    string? AddKey(VisualEffectProperty property);

    string? RemoveKey(VisualEffectProperty property, int keyIndex);

    string? SetKeyTime(VisualEffectProperty property, int keyIndex, double time);

    string? SetKeyValue(VisualEffectProperty property, int keyIndex, Vector4 value);

    /// <summary>Any other change of the track of a property, made by <paramref name="change"/> on the list of the document.</summary>
    string? ChangeTrack(VisualEffectProperty property, string label, Func<List<VisualEffectPropertyTrack>, string?> change, bool rebuild);

    /// <summary>The label and the tooltip of the value of a key, or null for the usual ones.</summary>
    (string Label, string? Tooltip)? DescribeValue(VisualEffectProperty property);

    /// <summary>True when the curves of the tracks may be <see cref="EffectTrackInterpolation.Smooth"/>: in a cutscene only.</summary>
    bool AllowsSmoothCurve { get; }

    /// <summary>True when the color of a property may go above 1 (ADR-0397).</summary>
    bool IsHdrColor(VisualEffectProperty property);

    /// <summary>Called when the reason shown under a row appears, changes or goes: the rows are to be read again.</summary>
    void OnRefusalChanged();
}

/// <summary>The curve of a key in its drop-down: that of the track, or one of its own (ADR-0437 D3).</summary>
internal enum EffectKeyCurve
{
    Track,
    Step,
    Linear,
    Ease,
    Accelerate,
    Decelerate,
}

/// <summary>The curve of a key of a cutscene track: those of <see cref="EffectKeyCurve"/>, and the smooth one (ADR-0638).</summary>
internal enum CutsceneKeyCurve
{
    Track,
    Step,
    Linear,
    Ease,
    Accelerate,
    Decelerate,
    Smooth,
}

/// <summary>The curve of a track of a visual effect: <see cref="EffectTrackInterpolation"/> without the smooth one.</summary>
internal enum EffectTrackCurve
{
    Step,
    Linear,
    Ease,
    Accelerate,
    Decelerate,
}

/// <summary>
/// The rows of a list of keyed tracks in an inspector: one group per track with its settings and its keys, then the buttons that
/// animate another property. Shared by the inspector of a <c>.vfx</c> effect and by that of an <c>AnimateTransform</c> cutscene action.
/// </summary>
internal sealed class EffectTrackRows
{
    private readonly MGWindow _window;
    private readonly IEffectTrackEditHost _host;
    private string? _refusedRow;
    private string? _refusal;

    public EffectTrackRows(MGWindow window, IEffectTrackEditHost host)
    {
        _window = window;
        _host = host;
    }

    /// <summary>Builds the rows of <paramref name="tracks"/> in <paramref name="group"/>, then a button per property of <paramref name="addable"/>.</summary>
    public void Build(InspectorNodeBuilder group, IReadOnlyList<VisualEffectPropertyTrack> tracks, IReadOnlyList<VisualEffectProperty> addable)
    {
        if (tracks.Count == 0)
        {
            group.Header("none", "No property is animated.");
        }

        for (int index = 0; index < tracks.Count; index++)
        {
            BuildTrack(group, tracks[index].Property, tracks[index].Track);
        }

        if (addable.Count > 0)
        {
            var add = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
            foreach (VisualEffectProperty property in addable)
            {
                VisualEffectProperty captured = property;
                add.TryAddChild(CreateButton("Animate " + VisualEffectProperties.GetName(property), () => _host.AddTrack(captured)));
            }

            group.CustomRow("addtrack", add, spansRow: true);
        }
    }

    private void BuildTrack(InspectorNodeBuilder tracks, VisualEffectProperty property, EffectTrack track)
    {
        string name = VisualEffectProperties.GetName(property);
        var group = tracks.Group($"track_{name}", $"{name}  ({track.KeyCount} key{(track.KeyCount == 1 ? string.Empty : "s")})");
        bool stepped = EffectTrackEditing.IsAlwaysStep(track.Kind);

        if (!stepped && _host.AllowsSmoothCurve)
        {
            group.Property(
                "interpolation",
                TrackProperty(property, $"{name} interpolation", t => t.Interpolation, (list, value) => EffectTrackEditing.TrySetInterpolation(list, property, value), EffectTrackInterpolation.Linear, rebuild: true),
                "Interpolation");
        }
        else if (!stepped)
        {
            group.Property(
                "interpolation",
                TrackProperty(property, $"{name} interpolation", t => (EffectTrackCurve)(int)t.Interpolation, (list, value) => EffectTrackEditing.TrySetInterpolation(list, property, (EffectTrackInterpolation)(int)value), EffectTrackCurve.Linear, rebuild: true),
                "Interpolation");
        }

        if (property == VisualEffectProperty.Scale)
        {
            group.Property(
                "vector",
                TrackProperty(
                    property,
                    "Scale vector",
                    t => t.Kind == EffectTrackKind.Vector3,
                    (list, value) => EffectTrackEditing.TrySetScaleKind(list, value ? EffectTrackKind.Vector3 : EffectTrackKind.Number),
                    false,
                    rebuild: true),
                "One value per axis",
                "Off: one number scales the three axes.");
        }

        if (!stepped)
        {
            group.Property(
                "scaleby",
                TrackProperty(
                    property,
                    $"{name} scale by",
                    t => t.ScaleByParameter ?? string.Empty,
                    (list, value) => EffectTrackEditing.TrySetScaleBy(list, property, string.IsNullOrWhiteSpace(value) ? null : value.Trim()),
                    string.Empty),
                "Multiply by parameter",
                "A play parameter that multiplies the value. Empty: none.");
            group.Property(
                "min",
                TrackProperty(property, $"{name} min", t => t.Min, (list, value) => EffectTrackEditing.TrySetMin(list, property, value), (float?)null),
                "Minimum",
                "Lower bound of the value, applied after the parameter.");
            group.Property(
                "max",
                TrackProperty(property, $"{name} max", t => t.Max, (list, value) => EffectTrackEditing.TrySetMax(list, property, value), (float?)null),
                "Maximum",
                "Upper bound of the value, applied after the parameter.");
        }

        for (int keyIndex = 0; keyIndex < track.KeyCount; keyIndex++)
        {
            BuildKey(group, property, track, keyIndex);
        }

        var buttons = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
        buttons.TryAddChild(CreateButton("Add key", () => _host.AddKey(property)));
        buttons.TryAddChild(CreateButton("Remove track", () => _host.RemoveTrack(property)));
        group.CustomRow("actions", buttons, spansRow: true);
    }

    private void BuildKey(InspectorNodeBuilder track, VisualEffectProperty property, EffectTrack source, int keyIndex)
    {
        EffectTrackKey key = source.Keys[keyIndex];
        var group = track.Group($"key{keyIndex}", string.Create(CultureInfo.InvariantCulture, $"Key {keyIndex + 1}  at {key.Time:0.####} s"));

        string timeRow = RowOf(property, keyIndex, "time");
        group.Property(
            "time",
            new InspectorProperty<double>(
                    () => ReadKey(property, keyIndex, out EffectTrackKey current) ? current.Time : 0.0,
                    value => Accept(timeRow, _host.SetKeyTime(property, keyIndex, Math.Round(value, 6))))
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 3600.0, Step = 0.05 })
                .WithErrorMessage(() => ErrorOf(timeRow)),
            "Time (s)");

        BuildKeyValue(group, property, source.Kind, keyIndex);

        // The last key opens no segment, so its curve has no effect: it is shown only when the file holds one.
        if (!EffectTrackEditing.IsAlwaysStep(source.Kind) && (keyIndex < source.KeyCount - 1 || key.Interpolation != null))
        {
            string curveRow = RowOf(property, keyIndex, "curve");
            string label = $"{VisualEffectProperties.GetName(property)} key curve";
            if (_host.AllowsSmoothCurve)
            {
                KeyCurveRow(group, property, keyIndex, label, curveRow, ToCutsceneChoice, choice => choice == CutsceneKeyCurve.Track ? null : (EffectTrackInterpolation)((int)choice - 1));
            }
            else
            {
                KeyCurveRow(group, property, keyIndex, label, curveRow, ToChoice, ToInterpolation);
            }
        }

        if (source.KeyCount > 1)
        {
            group.CustomRow("remove", CreateButton("Remove key", () => _host.RemoveKey(property, keyIndex), preferredWidth: 84), spansRow: true);
        }
    }

    private void KeyCurveRow<TChoice>(
        InspectorNodeBuilder group,
        VisualEffectProperty property,
        int keyIndex,
        string label,
        string curveRow,
        Func<EffectTrackInterpolation?, TChoice> toChoice,
        Func<TChoice, EffectTrackInterpolation?> toInterpolation)
        where TChoice : struct, Enum
    {
        group.Property(
            "curve",
            new InspectorProperty<TChoice>(
                    () => ReadKey(property, keyIndex, out EffectTrackKey current) ? toChoice(current.Interpolation) : default,
                    value => Accept(curveRow, _host.ChangeTrack(
                        property,
                        label,
                        list => EffectTrackEditing.TrySetKeyCurve(list, property, keyIndex, toInterpolation(value), out string error) ? null : error,
                        rebuild: false)))
                .WithDefaultValue(default)
                .WithErrorMessage(() => ErrorOf(curveRow)),
            "Curve to next key",
            "How the value goes from this key to the next one. Track: the interpolation of the track.");
    }

    private static CutsceneKeyCurve ToCutsceneChoice(EffectTrackInterpolation? interpolation)
        => interpolation is { } curve ? (CutsceneKeyCurve)((int)curve + 1) : CutsceneKeyCurve.Track;

    private void BuildKeyValue(InspectorNodeBuilder group, VisualEffectProperty property, EffectTrackKind kind, int keyIndex)
    {
        (string label, string? tooltip) = _host.DescribeValue(property) ?? (kind == EffectTrackKind.Color ? "Color" : "Value", null);
        switch (kind)
        {
            case EffectTrackKind.Number:
                group.Property("value", KeyValueProperty(property, keyIndex, key => key.Value.X, value => new Vector4(MathF.Round(value, 4), 0f, 0f, 0f), 0f), label, tooltip);
                break;
            case EffectTrackKind.Vector2:
                group.Property("value", KeyValueProperty(property, keyIndex, key => new Vector2(key.Value.X, key.Value.Y), value => new Vector4(MathF.Round(value.X, 4), MathF.Round(value.Y, 4), 0f, 0f), Vector2.Zero), label, tooltip);
                break;
            case EffectTrackKind.Vector3:
                group.Property("value", KeyVectorProperty(property, keyIndex, Vector3.Zero), label, tooltip);
                break;
            case EffectTrackKind.Color when _host.IsHdrColor(property):
                // ADR-0397: the colour of a mesh, of the particles or of the beam of an element may go above 1, for more light (not a trail).
                group.Property(
                    "value",
                    KeyVectorProperty(property, keyIndex, Vector3.One).WithEditorKey(EditorInspectorOptions.HdrColorEditorKey),
                    label,
                    "An HDR colour: a component above 1 gives more light, 2 gives twice the light of 1.");
                break;
            case EffectTrackKind.Color:
                group.Property("value", KeyVectorProperty(property, keyIndex, Vector3.One).WithEditorKey(InspectorEditorRegistry.ColorEditorKey), label, tooltip);
                if (property == VisualEffectProperty.DissolveEdgeColor)
                {
                    // ADR-0386 P7: the colour picker stops at 1; the edge of a dissolve may be brighter, so its three components
                    // are also typed as numbers, for this track only.
                    group.Property(
                        "value_components",
                        KeyVectorProperty(property, keyIndex, Vector3.One).WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 64.0, Step = 0.05 }),
                        "Color (r, g, b)",
                        "The components of the edge colour, above 1 for a brighter edge.");
                }

                break;
            case EffectTrackKind.Boolean:
                group.Property("value", KeyValueProperty(property, keyIndex, key => key.Value.X >= 0.5f, value => new Vector4(value ? 1f : 0f, 0f, 0f, 0f), true), label, tooltip);
                break;
            case EffectTrackKind.Enum when property == VisualEffectProperty.Blend:
                group.Property(
                    "value",
                    KeyValueProperty(property, keyIndex, key => (RiggedMaterialBlendMode)(int)MathF.Round(key.Value.X), value => new Vector4((float)value, 0f, 0f, 0f), RiggedMaterialBlendMode.Alpha),
                    "Blend");
                break;
            case EffectTrackKind.Enum:
                group.Property(
                    "value",
                    KeyValueProperty(property, keyIndex, key => (SkinnedBlendLayering)(int)MathF.Round(key.Value.X), value => new Vector4((float)value, 0f, 0f, 0f), SkinnedBlendLayering.AllLayers),
                    "Layering");
                break;
        }
    }

    // ---- Properties ----------------------------------------------------------------------------------------

    private InspectorProperty<T> TrackProperty<T>(VisualEffectProperty property, string label, Func<EffectTrack, T> read, Func<List<VisualEffectPropertyTrack>, T, bool> write, T defaultValue, bool rebuild = false)
    {
        return new InspectorProperty<T>(
                () => _host.FindTrack(property) is { } track ? read(track) : defaultValue,
                value => Accept(label, _host.ChangeTrack(property, label, list => write(list, value) ? null : "The track cannot take this value.", rebuild)))
            .WithDefaultValue(defaultValue)
            .WithErrorMessage(() => ErrorOf(label));
    }

    private InspectorProperty<Vector3> KeyVectorProperty(VisualEffectProperty property, int keyIndex, Vector3 defaultValue)
        => KeyValueProperty(property, keyIndex, key => new Vector3(key.Value.X, key.Value.Y, key.Value.Z), value => new Vector4(Round(value), 0f), defaultValue);

    private InspectorProperty<T> KeyValueProperty<T>(VisualEffectProperty property, int keyIndex, Func<EffectTrackKey, T> read, Func<T, Vector4> toValue, T defaultValue)
    {
        string row = RowOf(property, keyIndex, "value");
        return new InspectorProperty<T>(
                () => ReadKey(property, keyIndex, out EffectTrackKey key) ? read(key) : defaultValue,
                value => Accept(row, _host.SetKeyValue(property, keyIndex, toValue(value))))
            .WithDefaultValue(defaultValue)
            .WithErrorMessage(() => ErrorOf(row));
    }

    private bool ReadKey(VisualEffectProperty property, int keyIndex, out EffectTrackKey key)
    {
        if (_host.FindTrack(property) is { } track && keyIndex < track.KeyCount)
        {
            key = track.Keys[keyIndex];
            return true;
        }

        key = default;
        return false;
    }

    private static string RowOf(VisualEffectProperty property, int keyIndex, string field)
        => $"{VisualEffectProperties.GetName(property)}/{keyIndex.ToString(CultureInfo.InvariantCulture)}/{field}";

    // The reason of the last refusal stays under the row it was about until another write goes through.
    private bool Accept(string row, string? refusal)
    {
        bool changed = _refusal != refusal || (refusal != null && _refusedRow != row);
        _refusal = refusal;
        _refusedRow = refusal == null ? null : row;
        if (changed)
        {
            _host.OnRefusalChanged();
        }

        return refusal == null;
    }

    private string? ErrorOf(string row) => _refusedRow == row ? _refusal : null;

    internal static EffectKeyCurve ToChoice(EffectTrackInterpolation? interpolation) => interpolation switch
    {
        null => EffectKeyCurve.Track,
        EffectTrackInterpolation.Step => EffectKeyCurve.Step,
        EffectTrackInterpolation.Linear => EffectKeyCurve.Linear,
        EffectTrackInterpolation.Ease => EffectKeyCurve.Ease,
        EffectTrackInterpolation.Accelerate => EffectKeyCurve.Accelerate,
        EffectTrackInterpolation.Decelerate => EffectKeyCurve.Decelerate,
        _ => throw new ArgumentOutOfRangeException(nameof(interpolation), interpolation, "Unknown interpolation."),
    };

    internal static EffectTrackInterpolation? ToInterpolation(EffectKeyCurve curve) => curve switch
    {
        EffectKeyCurve.Track => null,
        EffectKeyCurve.Step => EffectTrackInterpolation.Step,
        EffectKeyCurve.Linear => EffectTrackInterpolation.Linear,
        EffectKeyCurve.Ease => EffectTrackInterpolation.Ease,
        EffectKeyCurve.Accelerate => EffectTrackInterpolation.Accelerate,
        EffectKeyCurve.Decelerate => EffectTrackInterpolation.Decelerate,
        _ => throw new ArgumentOutOfRangeException(nameof(curve), curve, "Unknown curve."),
    };

    private static Vector3 Round(Vector3 value) => new(MathF.Round(value.X, 4), MathF.Round(value.Y, 4), MathF.Round(value.Z, 4));

    private MGButton CreateButton(string label, Action onClick, int? preferredWidth = null)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = preferredWidth,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }
}
