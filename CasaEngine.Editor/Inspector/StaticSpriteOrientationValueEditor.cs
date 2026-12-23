using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// The orientation mode of a static sprite as a drop-down. It does not offer <see cref="SpriteOrientationMode.Planar"/>, which a
/// static sprite refuses (ADR-0391).
/// </summary>
internal sealed class StaticSpriteOrientationValueEditor : InspectorValueEditor<SpriteOrientationMode>
{
    internal static readonly SpriteOrientationMode[] Choices =
    {
        SpriteOrientationMode.World,
        SpriteOrientationMode.FaceCamera,
        SpriteOrientationMode.FaceCameraUpright,
    };

    private readonly MGComboBox<SpriteOrientationMode> _combo;
    private bool _isShowing;

    public StaticSpriteOrientationValueEditor(MGWindow window)
        : base(window)
    {
        _combo = new MGComboBox<SpriteOrientationMode>(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _combo.SetItemsSource(Choices);
        _combo.SelectedItemChanged += (_, _) =>
        {
            if (!_isShowing && _combo.SelectedIndex >= 0)
            {
                Commit(Choices[_combo.SelectedIndex]);
            }
        };
    }

    public override MGElement Element => _combo;

    /// <summary>The drop-down, for tests.</summary>
    internal MGComboBox<SpriteOrientationMode> Combo => _combo;

    protected override void Show(SpriteOrientationMode value) => Select(System.Array.IndexOf(Choices, value));

    protected override void ShowMixed() => Select(-1);

    public override void SetReadOnly(bool isReadOnly) => _combo.IsEnabled = !isReadOnly;

    private void Select(int index)
    {
        _isShowing = true;
        _combo.SelectedIndex = index;
        _isShowing = false;
    }
}
