#nullable enable

using System;
using MGUI.Core.UI;
using MGUI.Core.UI.Text;

namespace CasaEngine.Editor.Controls;

/// <summary>The small controls the asset panels share.</summary>
internal static class EditorPanelControls
{
    /// <summary>A button with a centred text. Without a width, the text gives it.</summary>
    public static MGButton CreateTextButton(MGWindow window, string label, Action onClick, int? preferredWidth = null)
    {
        var button = new MGButton(window, _ => onClick())
        {
            PreferredWidth = preferredWidth,
        };
        button.SetContent(new MGTextBlock(window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    /// <summary>Shows a status message as plain text, and returns the text to keep.</summary>
    public static string ShowStatus(MGTextBlock? statusText, string? message)
    {
        if (statusText != null)
        {
            statusText.Text = FTTokenizer.EscapeMarkdown(message);
        }

        return message ?? string.Empty;
    }
}
