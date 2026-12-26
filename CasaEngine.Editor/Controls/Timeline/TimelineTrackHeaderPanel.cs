#nullable enable

using System;
using System.Collections.Generic;
using CasaEngine.Editor.Styling;
using Microsoft.Xna.Framework;
using MonoGame.Extended;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using MGUI.Shared.Helpers;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Input.Mouse;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Controls.Timeline;

internal sealed class TimelineTrackHeaderPanel : MGStackPanel
{
    private sealed class TrackRowState
    {
        public TimelineTrack Track { get; init; }

        public MGBorder Border { get; init; }

        public MGTextBlock Label { get; init; }

        public MGTextBox TextBox { get; init; }
    }

    private readonly MGWindow _window;
    private readonly TimelineControl _owner;
    private readonly Dictionary<Guid, TrackRowState> _rowsByTrackId = new();

    // The tracks the rows were built for, with the label and the edit state they showed: the rows are kept while they match.
    private readonly List<(TimelineTrack Track, string Label, bool IsEditable)> _shownTracks = new();

    private string _text = string.Empty;
    private TrackRowState? _editingRow;
    private string _editingOriginalText = string.Empty;

    public string Text
    {
        get => _text;
        set => _text = value ?? string.Empty;
    }

    public event Action<TimelineTrack, string>? TrackLabelEdited;

    public TimelineTrackHeaderPanel(MGWindow window, TimelineControl owner)
        : base(window, Orientation.Vertical)
    {
        _window = window;
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        Spacing = 0;
    }

    /// <summary>
    /// Builds a row per track of the model. When the model shows the same tracks as the rows already built (same track
    /// objects, labels and edit state, in the same order), the rows are kept and only their selection is refreshed.
    /// </summary>
    public void RefreshRows()
    {
        if (ShowsSameTracks())
        {
            RefreshSelection();
            return;
        }

        CommitActiveEdit();
        TryRemoveAll();
        _rowsByTrackId.Clear();
        _shownTracks.Clear();

        if (_owner.Model == null || _owner.Model.Tracks.Count == 0)
        {
            var fallbackBorder = CreateLaneBorder(isSelected: false);
            fallbackBorder.SetContent(CreateReadonlyLabel(_text));
            TryAddChild(fallbackBorder);
            return;
        }

        TryAddChild(CreateSpacer(TimelineControlMetrics.ViewportVerticalPadding));

        for (var index = 0; index < _owner.Model.Tracks.Count; index++)
        {
            TimelineTrack lane = _owner.Model.Tracks[index];
            TrackRowState rowState = CreateLaneRow(lane);
            _rowsByTrackId[lane.Id] = rowState;
            _shownTracks.Add((lane, lane.Label, lane.IsEditable));
            TryAddChild(rowState.Border);
        }

        TryAddChild(CreateSpacer(TimelineControlMetrics.ViewportVerticalPadding));

        RefreshSelection();
    }

    private bool ShowsSameTracks()
    {
        var tracks = _owner.Model?.Tracks;
        if (tracks == null || tracks.Count == 0 || tracks.Count != _shownTracks.Count)
        {
            return false;
        }

        for (var index = 0; index < tracks.Count; index++)
        {
            var shown = _shownTracks[index];
            var track = tracks[index];
            if (!ReferenceEquals(shown.Track, track)
                || !string.Equals(shown.Label, track.Label, StringComparison.Ordinal)
                || shown.IsEditable != track.IsEditable)
            {
                return false;
            }
        }

        return true;
    }

    public void RefreshSelection()
    {
        foreach (KeyValuePair<Guid, TrackRowState> pair in _rowsByTrackId)
        {
            bool isSelected = _owner.ViewState.SelectedTrackId == pair.Key;
            ApplySelectionVisual(pair.Value.Border, pair.Value.TextBox, isSelected);
        }
    }

    public float GetDesiredColumnWidth()
    {
        float desiredWidth = TimelineControlMetrics.TrackColumnWidth;
        if (_owner.Model == null || _owner.Model.Tracks.Count == 0)
        {
            return MathF.Max(desiredWidth, MeasureLabelWidth(_text));
        }

        for (var index = 0; index < _owner.Model.Tracks.Count; index++)
        {
            TimelineTrack lane = _owner.Model.Tracks[index];
            desiredWidth = MathF.Max(desiredWidth, MeasureLabelWidth(lane.Label));
        }

        return desiredWidth;
    }

    private TrackRowState CreateLaneRow(TimelineTrack lane)
    {
        var border = CreateLaneBorder(_owner.ViewState.SelectedTrackId == lane.Id);
        var label = CreateReadonlyLabel(lane.Label);
        var textBox = CreateEditorTextBox(lane.Label);
        border.SetContent(label);

        border.MouseHandler.LMBDoubleClickedInside += (_, e) =>
        {
            if (!lane.IsEditable)
            {
                return;
            }

            _owner.Focus(KeyboardFocusSource.Pointer);
            _owner.SetSelectedTrackId(lane.Id, true);
            _owner.SetSelectedItemId(null, true);
            BeginEdit(new TrackRowState { Track = lane, Border = border, Label = label, TextBox = textBox });
            e.SetHandledBy(border, false);
        };

        textBox.KeyboardHandler.Pressed += (_, e) =>
        {
            if (_editingRow?.Track.Id != lane.Id)
            {
                return;
            }

            switch (e.Key)
            {
                case Keys.Enter:
                    CommitActiveEdit();
                    e.SetHandledBy(textBox, false);
                    break;

                case Keys.Escape:
                    CancelActiveEdit();
                    e.SetHandledBy(textBox, false);
                    break;
            }
        };

        border.MouseHandler.LMBReleasedInside += (_, e) =>
        {
            CommitActiveEdit();
            _owner.Focus(KeyboardFocusSource.Pointer);
            _owner.SetSelectedTrackId(lane.Id, true);
            _owner.SetSelectedItemId(null, true);
            e.SetHandledBy(border, false);
        };

        border.MouseHandler.RMBReleasedInside += (_, e) =>
        {
            CommitActiveEdit();
            _owner.Focus(KeyboardFocusSource.Pointer);
            _owner.SetSelectedTrackId(lane.Id, true);
            _owner.SetSelectedItemId(null, true);

            MGContextMenu? menu = _owner.CreateTrackHeaderContextMenu(lane);
            if (menu != null && menu.TryOpenContextMenu(e.Position))
            {
                e.SetHandledBy(menu, false);
            }
        };

        return new TrackRowState
        {
            Track = lane,
            Border = border,
            Label = label,
            TextBox = textBox,
        };
    }

    private MGBorder CreateLaneBorder(bool isSelected)
    {
        var border = new MGBorder(
            _window,
            new Thickness(0),
            new MGUniformBorderBrush(new MGSolidFillBrush(EditorThemePalette.PreviewSurfaceBorder)))
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            MinHeight = _owner.TrackRowHeight,
            PreferredHeight = _owner.TrackRowHeight,
            Padding = new Thickness(TimelineControlMetrics.HeaderPadding, 0, TimelineControlMetrics.HeaderPadding, 0),
        };

        ApplySelectionVisual(border, null, isSelected);
        return border;
    }

    private MGTextBlock CreateReadonlyLabel(string text)
    {
        return new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(text ?? string.Empty))
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            WrapText = false,
            Padding = new Thickness(0),
        };
    }

    private MGTextBox CreateEditorTextBox(string text)
    {
        var textBox = new MGTextBox(_window, CharacterLimit: 256)
        {
            AcceptsReturn = false,
            AcceptsTab = false,
            HasStableTextFootprint = true,
            IsReadonly = true,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            PreferredWidth = (int)MathF.Ceiling(MeasureLabelWidth(text) - (TimelineControlMetrics.HeaderPadding * 2f)),
            MinWidth = (int)MathF.Ceiling(MeasureLabelWidth(text) - (TimelineControlMetrics.HeaderPadding * 2f)),
        };
        textBox.SetText(text ?? string.Empty);
        return textBox;
    }

    private void ApplySelectionVisual(MGBorder border, MGTextBox? textBox, bool isSelected)
    {
        border.BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(
            isSelected
                ? EditorThemePalette.AccentSelection * 0.25f
                : EditorThemePalette.PreviewSurfaceBackground));
    }

    private void BeginEdit(TrackRowState row)
    {
        CommitActiveEdit();

        _editingRow = row;
        _editingOriginalText = row.TextBox.Text ?? string.Empty;
        row.TextBox.IsReadonly = false;
        row.Border.SetContent(row.TextBox);
        row.TextBox.RequestFocus();

        if (_window.Desktop != null)
        {
            _window.Desktop.FocusedKeyboardHandlerChanged -= OnFocusedKeyboardHandlerChanged;
            _window.Desktop.FocusedKeyboardHandlerChanged += OnFocusedKeyboardHandlerChanged;
        }
    }

    private void CommitActiveEdit()
    {
        if (_editingRow == null)
        {
            return;
        }

        TrackRowState editingRow = _editingRow;
        _editingRow = null;
        editingRow.TextBox.IsReadonly = true;
        editingRow.Label.Text = FTTokenizer.EscapeMarkdown(editingRow.TextBox.Text ?? string.Empty);
        editingRow.Border.SetContent(editingRow.Label);

        if (_window.Desktop != null)
        {
            _window.Desktop.FocusedKeyboardHandlerChanged -= OnFocusedKeyboardHandlerChanged;
        }

        string newText = editingRow.TextBox.Text?.Trim() ?? string.Empty;
        if (string.Equals(newText, _editingOriginalText, StringComparison.Ordinal))
        {
            editingRow.TextBox.SetText(_editingOriginalText, true);
            return;
        }

        TrackLabelEdited?.Invoke(editingRow.Track, newText);
    }

    private void CancelActiveEdit()
    {
        if (_editingRow == null)
        {
            return;
        }

        TrackRowState editingRow = _editingRow;
        _editingRow = null;
        editingRow.TextBox.IsReadonly = true;
        editingRow.TextBox.SetText(_editingOriginalText, true);
        editingRow.Label.Text = FTTokenizer.EscapeMarkdown(_editingOriginalText);
        editingRow.Border.SetContent(editingRow.Label);

        if (_window.Desktop != null)
        {
            _window.Desktop.FocusedKeyboardHandlerChanged -= OnFocusedKeyboardHandlerChanged;
        }
    }

    private void OnFocusedKeyboardHandlerChanged(object? sender, EventArgs<MGElement>? e)
    {
        if (_editingRow == null)
        {
            return;
        }

        if (ReferenceEquals(e?.PreviousValue, _editingRow.TextBox) && !ReferenceEquals(e?.NewValue, _editingRow.TextBox))
        {
            CommitActiveEdit();
        }
    }

    private float MeasureLabelWidth(string text)
    {
        if (!TryResolveFont(out ITextMeasurementEngine textEngine, out ResolvedFont font, out float scale) || !font.IsAvailable)
        {
            return TimelineControlMetrics.TrackColumnWidth;
        }

        string safeText = string.IsNullOrWhiteSpace(text) ? _text : text;
        Vector2 textSize = textEngine.MeasureText(font, safeText);
        return MathF.Max(
            TimelineControlMetrics.TrackColumnWidth,
            textSize.X + (TimelineControlMetrics.HeaderPadding * 2f) + 24f);
    }

    private bool TryResolveFont(out ITextMeasurementEngine textEngine, out ResolvedFont font, out float scale)
    {
        textEngine = GetTextEngine();
        font = textEngine.ResolveFont(new FontSpec(ParentWindow.Desktop.DefaultFontFamily, TimelineControlMetrics.LabelFontSize, CustomFontStyles.Normal));
        scale = font.ExactScale;
        return font.IsAvailable;
    }

    private MGBorder CreateSpacer(int height)
    {
        return new MGBorder(_window)
        {
            BorderThickness = new Thickness(0),
            MinHeight = height,
            PreferredHeight = height,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            BackgroundBrush = new VisualStateFillBrush(new MGSolidFillBrush(EditorThemePalette.PreviewSurfaceBackground)),
        };
    }
}