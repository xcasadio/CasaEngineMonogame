using MGUI.Core.UI;

namespace CasaEngine.Editor.Controls;

public sealed class MaterialInspectorView
{
    private readonly EditorDocumentViewHost _host;

    public MaterialInspectorView(MGWindow window)
    {
        _host = new EditorDocumentViewHost(window, "No material selected.");
    }

    public void SetInspectorPanel(MaterialAssetInspectorPanel inspectorPanel)
    {
        _host.Show(inspectorPanel == null ? null : inspectorPanel.CreateContent);
    }

    public MGElement CreateContent() => _host.CreateContent();
}