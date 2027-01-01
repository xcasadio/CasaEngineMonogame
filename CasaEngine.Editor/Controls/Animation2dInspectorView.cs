#nullable enable

using MGUI.Core.UI;

namespace CasaEngine.Editor.Controls;

internal sealed class Animation2dInspectorView
{
    private readonly EditorDocumentViewHost _host;

    public Animation2dInspectorView(MGWindow window)
    {
        _host = new EditorDocumentViewHost(window, "No Animation2D selected.");
    }

    public void SetInspectorPanel(Animation2dAssetInspectorPanel? inspectorPanel)
    {
        _host.Show(inspectorPanel == null ? null : inspectorPanel.CreateInspectorContent);
    }

    public MGElement CreateContent() => _host.CreateContent();
}