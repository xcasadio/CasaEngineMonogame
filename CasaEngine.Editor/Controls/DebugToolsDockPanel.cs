#nullable enable

using System;
using CasaEngine.EditorServices.DebugTools;
using CasaEngine.Framework.DebugTools;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The dockable "Debug Tools" panel: the tools of the game the editor hosts, those a game adds during a play session
/// included. Call <see cref="Update"/> on every editor frame while the panel is docked.
/// </summary>
public sealed class DebugToolsDockPanel
{
    private readonly MGWindow _window;
    private readonly Func<DebugToolRegistry?> _registry;
    private readonly Func<CasaEngine.Framework.Scene.World.World?> _world;
    private EditorDebugToolsContent? _content;
    private MGDockPanel? _root;

    /// <param name="window">The window the panel's controls belong to.</param>
    /// <param name="registry">Gives the tools of the hosted game, or null while there is none.</param>
    /// <param name="world">Gives the world of the hosted game, or null while there is none.</param>
    public DebugToolsDockPanel(MGWindow window, Func<DebugToolRegistry?> registry, Func<CasaEngine.Framework.Scene.World.World?>? world = null)
    {
        _world = world ?? (() => null);
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    internal MGInspector? Inspector => _content?.Inspector;

    /// <summary>Builds the panel once, and returns the same root afterwards. Use it as a dock panel content factory.</summary>
    public MGElement CreateContent()
    {
        _root ??= new MGDockPanel(_window);
        Update();
        return _root;
    }

    /// <summary>Call on every editor frame while the panel is not docked.</summary>
    public void Follow() => _content?.Follow();

    /// <summary>Lets go of the chosen entity, before the code of its components is unloaded.</summary>
    public void ReleaseSelection() => _content?.Release();

    public void Update()
    {
        if (_root == null)
        {
            return;
        }

        // The hosted game, hence its tools, is made once for the life of the editor, maybe after this panel.
        if (_content == null)
        {
            if (_registry() is not { } registry)
            {
                return;
            }

            _content = new EditorDebugToolsContent(_window, registry, () => _world()!);
            _root.TryAddChild(_content.Root, Dock.Top);
        }

        _content.Update();
    }
}
