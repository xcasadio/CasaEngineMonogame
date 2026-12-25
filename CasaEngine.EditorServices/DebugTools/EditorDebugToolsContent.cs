using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.EditorServices.DebugTools;

/// <summary>
/// The content of the debug tools for an interface of the editor, the same as the in-game menu shows: the engine keeps it
/// internal, and this service sees it for the editor.
/// </summary>
internal sealed class EditorDebugToolsContent
{
    private readonly DebugToolsPanel _panel;

    public EditorDebugToolsContent(MGWindow window, DebugToolRegistry registry)
    {
        _panel = new DebugToolsPanel(window, registry);
    }

    public MGElement Root => _panel.Root;

    public MGInspector Inspector => _panel.Inspector;

    /// <summary>Each frame while it is shown.</summary>
    public void Update() => _panel.Update();
}
