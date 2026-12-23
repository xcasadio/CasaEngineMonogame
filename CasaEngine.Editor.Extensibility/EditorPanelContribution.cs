using MGUI.Core.UI;

namespace CasaEngine.Editor.Extensibility;

/// <summary>A tool panel of a plugin.</summary>
public sealed class EditorPanelContribution
{
    /// <summary>The name of the panel, unique in the plugin. Saved layouts refer to it: changing it loses the place of the panel.</summary>
    public required string Id { get; init; }

    /// <summary>The title of the tab and of the menu entry.</summary>
    public required string Title { get; init; }

    /// <summary>
    /// Creates the content each time the panel is opened. A content that implements <see cref="IDisposable"/> is disposed when the
    /// panel is closed.
    /// </summary>
    public required Func<MGWindow, MGElement> CreateContent { get; init; }
}
