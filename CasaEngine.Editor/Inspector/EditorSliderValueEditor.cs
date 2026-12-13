using System;
using System.Numerics;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Inspector;

/// <summary>A slider between the minimum and maximum of the property (0 and 1 when unset); every move is written.
/// Registered under <see cref="EditorInspectorOptions.SliderEditorKey"/> for <see cref="float"/> and <see cref="int"/>: any property that carries a range can use it.</summary>
internal sealed class EditorSliderValueEditor<T> : InspectorValueEditor<T>
    where T : struct, INumber<T>
{
    private readonly MGSlider _slider;
    private bool _isShowing;

    public EditorSliderValueEditor(MGWindow window)
        : base(window)
    {
        _slider = new MGSlider(window, 0f, 1f, 0f)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            ShowValueLabel = true,
            ValueLabelFormat = typeof(T) == typeof(int) ? "F0" : "F2",
        };
        _slider.ValueChangedNonAlloc += (_, change) =>
        {
            if (!_isShowing)
            {
                Commit(T.CreateSaturating(typeof(T) == typeof(int) ? MathF.Round(change.NewValue) : change.NewValue));
            }
        };
    }

    public override MGElement Element => _slider;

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
