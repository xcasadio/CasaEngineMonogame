using CasaEngine.Editor.Controls;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// The value column of an HDR colour (ADR-0397): <see cref="Vector3ColorEditor"/>, the HDR picker with an intensity, for a
/// <see cref="Vector3"/> whose components may go above 1. Registered under <see cref="EditorInspectorOptions.HdrColorEditorKey"/>.
/// The picker bounds each channel to <see cref="MaxChannelValue"/>; the formats have no upper bound.
/// </summary>
internal sealed class EditorHdrColorValueEditor : InspectorValueEditor<Vector3>
{
    /// <summary>The edit bound of a channel, the one of <see cref="Vector3ColorEditor"/> (ADR-0397).</summary>
    internal const float MaxChannelValue = 100f;

    private readonly Vector3ColorEditor _field;
    private bool _isSynchronizing;

    public EditorHdrColorValueEditor(MGWindow window)
        : base(window)
    {
        _field = new Vector3ColorEditor(window, Vector3.One)
        {
            // The components are shown, as in the colour row of the inspector.
            ShowFieldTextInput = true,
            FieldWidth = 168,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        _field.ValueChanged += (_, value) =>
        {
            if (!_isSynchronizing)
            {
                Commit(value);
            }
        };
    }

    public override MGElement Element => _field;

    /// <summary>The picker, for tests.</summary>
    internal Vector3ColorEditor Field => _field;

    public override bool IsEditing => _field.Popup.IsOpen;

    protected override void Show(Vector3 value) => Synchronize(value, isMixed: false);

    protected override void ShowMixed() => Synchronize(null, isMixed: true);

    // The colour is already written: a pick still open must not go on to write into the next property.
    protected override void OnUnbinding()
    {
        if (_field.Popup.IsOpen)
        {
            _ = _field.Popup.CommitAndClose();
        }
    }

    public override void SetReadOnly(bool isReadOnly) => _field.IsReadOnly = isReadOnly;

    private void Synchronize(Vector3? value, bool isMixed)
    {
        _isSynchronizing = true;
        try
        {
            _field.IsMixed = isMixed;
            if (value is { } shown)
            {
                _field.Model.SetValueFromSource(ColorValue.FromVector3(shown));
            }
        }
        finally
        {
            _isSynchronizing = false;
        }
    }
}
