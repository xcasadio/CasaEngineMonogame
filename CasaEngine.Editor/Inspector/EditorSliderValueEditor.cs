using System.Globalization;
using System;
using System.Numerics;
using CasaEngine.Editor.History;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Inspector;

/// <summary>A slider between the minimum and maximum of the property (0 and 1 when unset); every move is written. A thumb drag is
/// one gesture of the editor history, so the whole drag is one undo entry (ADR-0318); a click on the track is a single write.
/// Registered under <see cref="EditorInspectorOptions.SliderEditorKey"/> for <see cref="float"/> and <see cref="int"/>: any property that carries a range can use it.</summary>
internal sealed class EditorSliderValueEditor<T> : InspectorValueEditor<T>, IInspectorStackableValueEditor
    where T : struct, INumber<T>
{
    /// <summary>The shortest track that a drag can set a value on.</summary>
    private const int MinimumTrackWidth = 60;

    private readonly MGSlider _slider;
    private readonly EditorHistoryService _history;
    private bool _isShowing;
    private bool _isGestureOpen;

    public EditorSliderValueEditor(MGWindow window)
        : this(window, EditorHistoryService.Current)
    {
    }

    /// <param name="history">The history whose gesture a drag opens; the editor's outside the tests.</param>
    internal EditorSliderValueEditor(MGWindow window, EditorHistoryService history)
        : base(window)
    {
        _history = history ?? throw new ArgumentNullException(nameof(history));
        _slider = new MGSlider(window, 0f, 1f, 0f)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            ShowValueLabel = true,
            ValueLabelFormat = typeof(T) == typeof(int) ? "F0" : "F2",
            // Written with a point, as the number fields are; the sliders of the screens of a game keep the culture of the PC.
            ValueLabelProvider = CultureInfo.InvariantCulture,
        };
        _slider.ValueChangedNonAlloc += (_, change) =>
        {
            if (!_isShowing)
            {
                Commit(T.CreateSaturating(typeof(T) == typeof(int) ? MathF.Round(change.NewValue) : change.NewValue));
            }
        };

        // The slider sets IsDraggingThumb in its own DragStart handler, subscribed first. Every DragStart is followed by a DragEnd,
        // also when the button is released outside the slider.
        _slider.MouseHandler.DragStart += (_, e) =>
        {
            if (e.IsLMB && _slider.IsDraggingThumb)
            {
                BeginDrag();
            }
        };
        _slider.MouseHandler.DragEnd += (_, e) =>
        {
            if (e.IsLMB)
            {
                EndDrag();
            }
        };
    }

    internal MGSlider Slider => _slider;

    /// <summary>Opens the gesture of a thumb drag, when a writable property is bound.</summary>
    internal void BeginDrag()
    {
        if (_isGestureOpen || TypedProperty == null || TypedProperty.IsReadOnly)
        {
            return;
        }

        EditorColorPicks.CommitOpen();
        _history.BeginGesture("Drag slider");
        _isGestureOpen = true;
    }

    /// <summary>Closes the gesture opened by <see cref="BeginDrag"/>, if any: the drag becomes one undo entry.</summary>
    internal void EndDrag()
    {
        if (!_isGestureOpen)
        {
            return;
        }

        _isGestureOpen = false;
        _history.EndGesture();
    }

    // A slider unbound during a drag (the selection changed) must not leave a transaction open: it would block undo.
    protected override void OnUnbinding() => EndDrag();

    public override MGElement Element => _slider;

    // MGUI ADR-0074: the row puts the name above the slider when the value column has no room for the value and a usable track.
    int IInspectorStackableValueEditor.MinimumValueWidth => _slider.GetWidthForTrack(MinimumTrackWidth);

    protected override void OnBound(IInspectorProperty<T> property)
    {
        var metadata = property.Metadata;
        float minimum = (float)(metadata.Minimum ?? 0d);
        float maximum = (float)(metadata.Maximum ?? 1d);
        _isShowing = true;
        _slider.SetRange(minimum, Math.Max(minimum, maximum));
        _isShowing = false;
    }

    protected override void Show(T value)
    {
        _isShowing = true;
        _slider.Value = float.CreateSaturating(value);
        _isShowing = false;
    }

    protected override void ShowMixed()
    {
    }

    public override void SetReadOnly(bool isReadOnly) => _slider.IsEnabled = !isReadOnly;
}
