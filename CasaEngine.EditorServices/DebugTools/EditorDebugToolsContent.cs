using System;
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
    private readonly DebugToolsTabs _panel;

    public EditorDebugToolsContent(MGWindow window, DebugToolRegistry registry, Func<CasaEngine.Framework.Scene.World.World> world)
    {
        _panel = new DebugToolsTabs(window, registry, world);
    }

    public MGElement Root => _panel.Root;

    public MGInspector Inspector => _panel.Tools.Inspector;

    /// <summary>Each frame while it is shown.</summary>
    public void Update() => _panel.Update();

    /// <summary>Each frame while it is not shown.</summary>
    public void Follow() => _panel.Entities.Follow();

    /// <summary>Lets go of the chosen entity, before the code of its components is unloaded.</summary>
    public void Release() => _panel.Entities.Release();
}
