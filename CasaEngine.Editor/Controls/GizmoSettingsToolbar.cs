using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.TransformGizmos;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework.Graphics;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The gizmo settings of the viewport toolbar (ADR-0599): snapping, the world grid, the three steps and the pivot. It shows what
/// the controller holds (<see cref="Synchronize"/>) and writes what the user chooses; a step goes to the host, which keeps it in the
/// preferences.
/// </summary>
internal sealed class GizmoSettingsToolbar
{
    private const string PivotOfSelection = "Selection";
    private const string PivotOfObject = "Object";
    private const string PivotOfOrigin = "Origin";

    private readonly MGWindow _window;
    private readonly EditorViewportGizmoController _controller;
    private readonly Action<Func<GizmoPreferences, GizmoPreferences>> _keepStep;
    private bool _synchronizing;

    public GizmoSettingsToolbar(
        MGWindow window,
        EditorViewportGizmoController controller,
        Func<Texture2D, string, Action<bool>, MGToggleButton> createToggle,
        Texture2D snapIcon,
        Action<Func<GizmoPreferences, GizmoPreferences>> keepStep)
    {
        _window = window;
        _controller = controller;
        _keepStep = keepStep;

        SnapButton = createToggle(snapIcon, "Snap", value => Choose(() => _controller.SnapEnabled = value));
        GridButton = createToggle(null, "#", value => Choose(() => _controller.SnapToGrid = value));
        MoveStep = StepBox(EditorPreferenceBounds.TranslationSteps, step => p => p with { TranslationStep = step });
        RotateStep = StepBox(EditorPreferenceBounds.RotationSteps, step => p => p with { RotationStep = step });
        ScaleStep = StepBox(EditorPreferenceBounds.ScaleSteps, step => p => p with { ScaleStep = step });

        Pivot = new MGComboBox<string>(window) { MinWidth = 76, VerticalAlignment = VerticalAlignment.Center };
        Pivot.SetItemsSource(new[] { PivotOfSelection, PivotOfObject, PivotOfOrigin });
        Pivot.SelectedItemChanged += (_, _) => Choose(() => _controller.Pivot = Pivot.SelectedItem switch
        {
            PivotOfObject => PivotType.ObjectCenter,
            PivotOfOrigin => PivotType.WorldOrigin,
            _ => PivotType.SelectionCenter,
        });
    }

    public MGToggleButton SnapButton { get; }

    public MGToggleButton GridButton { get; }

    public MGComboBox<string> MoveStep { get; }

    public MGComboBox<string> RotateStep { get; }

    public MGComboBox<string> ScaleStep { get; }

    public MGComboBox<string> Pivot { get; }

    /// <summary>Shows what the controller holds, without writing it back.</summary>
    public void Synchronize()
    {
        _synchronizing = true;
        try
        {
            SnapButton.IsChecked = _controller.SnapEnabled;
            GridButton.IsChecked = _controller.SnapToGrid;
            // The grid is that of the world and a way to snap a move: without snapping, along the axes of an object, and for a
            // turn or a scale, it has no effect.
            GridButton.IsEnabled = _controller.SnapEnabled
                && _controller.ActiveSpace == TransformSpace.World
                && _controller.ActiveMode == GizmoMode.Translate;
            Show(MoveStep, EditorPreferenceBounds.TranslationSteps, _controller.TranslationStep);
            Show(RotateStep, EditorPreferenceBounds.RotationSteps, _controller.RotationStep);
            Show(ScaleStep, EditorPreferenceBounds.ScaleSteps, _controller.ScaleStep);
            Pivot.SelectedItem = _controller.Pivot switch
            {
                PivotType.ObjectCenter => PivotOfObject,
                PivotType.WorldOrigin => PivotOfOrigin,
                _ => PivotOfSelection,
            };
        }
        finally
        {
            _synchronizing = false;
        }
    }

    internal static string Format(float step) => step.ToString("0.###", CultureInfo.InvariantCulture);

    private void Choose(Action write)
    {
        if (_synchronizing)
        {
            return;
        }

        write();
        Synchronize();
    }

    private MGComboBox<string> StepBox(IReadOnlyList<float> offered, Func<float, Func<GizmoPreferences, GizmoPreferences>> change)
    {
        var box = new MGComboBox<string>(_window) { MinWidth = 44, VerticalAlignment = VerticalAlignment.Center };
        Show(box, offered, offered[0]);
        box.SelectedItemChanged += (_, _) => Choose(() =>
        {
            if (float.TryParse(box.SelectedItem, NumberStyles.Float, CultureInfo.InvariantCulture, out float step))
            {
                _keepStep(change(step));
            }
        });
        return box;
    }

    // A step typed in the preferences that is not one of the offered ones is listed with them.
    private static void Show(MGComboBox<string> box, IReadOnlyList<float> offered, float step)
    {
        string text = Format(step);
        if (box.SelectedItem == text)
        {
            return;
        }

        var items = new List<string>(offered.Count + 1);
        bool listed = false;
        for (int index = 0; index < offered.Count; index++)
        {
            if (!listed && step < offered[index] && Format(offered[index]) != text)
            {
                items.Add(text);
                listed = true;
            }

            listed |= Format(offered[index]) == text;
            items.Add(Format(offered[index]));
        }

        if (!listed)
        {
            items.Add(text);
        }

        box.SetItemsSource(items);
        box.SelectedItem = text;
    }
}
