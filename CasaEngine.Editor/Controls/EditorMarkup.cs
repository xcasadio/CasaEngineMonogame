using MGUI.Core.UI.Text;

namespace CasaEngine.Editor.Controls;

/// <summary>MGUI formatted text built from a name typed by the author.</summary>
internal static class EditorMarkup
{
    /// <summary>The name in bold. There is no closing tag on purpose: a name ending with a backslash would escape it, and the
    /// tag would show as text. A tag left open runs to the end of the text, which is the end of the name.</summary>
    internal static string Bold(string name) => "[b]" + FTTokenizer.EscapeMarkdown(name);
}
