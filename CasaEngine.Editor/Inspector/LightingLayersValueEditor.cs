using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using CasaEngine.Framework.Rendering;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Core.UI.Inspector;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// The value column of a mask of lighting layers (ADR-0608): a button that says which layers are set, and that opens one check box for
/// each of the sixteen under it. Each box ticked or unticked is one change of the property, so one entry of the history.
/// </summary>
internal sealed class LightingLayersValueEditor : InspectorValueEditor<LightingLayers>
{
    internal const int LayerCount = 16;
    private const int Columns = 4;

    private readonly MGStackPanel _panel;
    private readonly MGButton _summary;
    private readonly MGTextBlock _summaryText;
    private readonly MGGrid _grid;
    private readonly MGCheckBox[] _boxes = new MGCheckBox[LayerCount];
    private bool _isShowing;

    public LightingLayersValueEditor(MGWindow window)
        : base(window)
    {
        _summaryText = new MGTextBlock(window, string.Empty) { VerticalAlignment = VerticalAlignment.Center };
        _summary = new MGButton(window, _ => IsOpen = !IsOpen)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(4, 1, 4, 1),
        };
        _summary.SetContent(_summaryText);

        _grid = new MGGrid(window)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            ColumnSpacing = 8,
            RowSpacing = 2,
            Margin = new Thickness(0, 4, 0, 2),
            Visibility = Visibility.Collapsed,
        };
        for (int column = 0; column < Columns; column++)
        {
            _grid.AddColumn(GridLength.Auto);
        }

        for (int index = 0; index < LayerCount; index++)
        {
            if (index % Columns == 0)
            {
                _grid.AddRow(GridLength.Auto);
            }

            var layer = (LightingLayers)(1u << index);
            var box = new MGCheckBox(window) { IsThreeState = false, VerticalAlignment = VerticalAlignment.Center };
            box.SetContent(new MGTextBlock(window, (index + 1).ToString(CultureInfo.InvariantCulture)) { VerticalAlignment = VerticalAlignment.Center });
            box.OnCheckStateChanged += (_, e) =>
            {
                if (!_isShowing && e.NewValue is { } isSet)
                {
                    Commit(isSet ? ShownValue | layer : ShownValue & ~layer);
                }
            };
            _boxes[index] = box;
            _grid.TryAddChild(index / Columns, index % Columns, box);
        }

        _panel = new MGStackPanel(window, Orientation.Vertical) { HorizontalAlignment = HorizontalAlignment.Stretch };
        _panel.TryAddChild(_summary);
        _panel.TryAddChild(_grid);
    }

    public override MGElement Element => _panel;

    /// <summary>True when the boxes are shown.</summary>
    internal bool IsOpen
    {
        get => _grid.Visibility == Visibility.Visible;
        set => _grid.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>The text of the button, for tests.</summary>
    internal string SummaryText => _summaryText.Text;

    /// <summary>The boxes in the order of the layers, for tests.</summary>
    internal MGCheckBox[] Boxes => _boxes;

    /// <summary><c>Default</c>, <c>None</c>, <c>All</c>, or the numbers of the layers.</summary>
    internal static string Summarize(LightingLayers layers)
    {
        switch (layers)
        {
            case LightingLayers.Default:
                return "Default";
            case LightingLayers.None:
                return "None";
            case LightingLayers.All:
                return "All";
        }

        var text = new StringBuilder();
        for (uint bits = (uint)layers; bits != 0; bits &= bits - 1)
        {
            text.Append(text.Length > 0 ? ", " : string.Empty);
            text.Append(BitOperations.TrailingZeroCount(bits) + 1);
        }

        return text.ToString();
    }

    protected override void Show(LightingLayers value)
    {
        _summaryText.Text = Summarize(value);
        ShowBoxes(value);
    }

    // The boxes of several objects that differ show no layer: the first one ticked gives them all the same mask.
    protected override void ShowMixed()
    {
        _summaryText.Text = MixedValueText;
        ShowBoxes(LightingLayers.None);
    }

    public override void SetReadOnly(bool isReadOnly)
    {
        foreach (var box in _boxes)
        {
            box.IsReadonly = isReadOnly;
        }
    }

    private void ShowBoxes(LightingLayers layers)
    {
        _isShowing = true;
        try
        {
            for (int index = 0; index < LayerCount; index++)
            {
                _boxes[index].IsChecked = ((uint)layers & 1u << index) != 0;
            }
        }
        finally
        {
            _isShowing = false;
        }
    }
}
