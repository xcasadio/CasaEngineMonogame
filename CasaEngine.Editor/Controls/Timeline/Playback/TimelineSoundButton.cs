#nullable enable

using System;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Graphics;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls.Timeline.Playback;

/// <summary>
/// The speaker button a document adds to the playback bar, the size of the playback buttons: its icon (barred when the sound
/// is off) and its tool tip say the state of the sound of the preview.
/// </summary>
internal sealed class TimelineSoundButton
{
    private readonly MGElement _onIcon;
    private readonly MGElement _offIcon;
    private readonly MGTextBlock _toolTip;

    public TimelineSoundButton(MGWindow window, Action onClick)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(onClick);
        _onIcon = CreateIcon(window, EditorIcons.Volume, "on");
        _offIcon = CreateIcon(window, EditorIcons.VolumeOff, "off");
        Element = new MGButton(window, _ => onClick())
        {
            Padding = new Thickness(6, 2, 6, 2),
        };
        _toolTip = new MGTextBlock(window, string.Empty);
        var toolTip = new MGToolTip(window, Element, 0, 0);
        toolTip.SetContent(_toolTip);
        Element.ToolTip = toolTip;
        Show(false);
    }

    public MGButton Element { get; }

    /// <summary>The text of the tool tip. For tests.</summary>
    internal string ToolTipText => _toolTip.Text;

    public void Show(bool soundOn)
    {
        Element.SetContent(soundOn ? _onIcon : _offIcon);
        _toolTip.Text = soundOn ? CutsceneAssetInspectorPanel.SoundOnToolTip : CutsceneAssetInspectorPanel.SoundOffToolTip;
    }

    private static MGElement CreateIcon(MGWindow window, Texture2D? texture, string fallback)
    {
        var image = EditorIcons.AsImage(texture);
        return image == null
            ? new MGTextBlock(window, fallback)
            : new MGImage(window, image, Stretch: Stretch.Uniform)
            {
                PreferredWidth = 14,
                PreferredHeight = 14,
                VerticalAlignment = VerticalAlignment.Center,
            };
    }
}
