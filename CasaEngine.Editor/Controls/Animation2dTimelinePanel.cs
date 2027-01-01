#nullable enable

using MGUI.Core.UI;

namespace CasaEngine.Editor.Controls;

internal sealed class Animation2dTimelinePanel
{
    private readonly EditorDocumentViewHost _host;

    public Animation2dTimelinePanel(MGWindow window)
    {
        _host = new EditorDocumentViewHost(window, "No Animation2D timeline available.");
    }

    public void SetInspectorPanel(Animation2dAssetInspectorPanel? inspectorPanel)
    {
        _host.Show(inspectorPanel == null ? null : inspectorPanel.CreateTimelineContent);
    }

    public MGElement CreateContent() => _host.CreateContent();
}