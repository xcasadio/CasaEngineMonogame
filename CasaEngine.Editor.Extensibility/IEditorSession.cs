using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.Editor.Extensibility;

/// <summary>What is open and selected in the editor, read only.</summary>
public interface IEditorSession
{
    /// <summary>The edited world, also during a play session; null when no world is open.</summary>
    World EditWorld { get; }

    /// <summary>The selected entity, or null.</summary>
    Entity SelectedEntity { get; }

    /// <summary>The selected component, or null.</summary>
    EntityComponent SelectedComponent { get; }

    /// <summary>True while a play session runs or is paused.</summary>
    bool IsPlaying { get; }

    /// <summary>Raised after the selected entity or component changes. The host removes the subscribers when the plugin stops.</summary>
    event Action SelectionChanged;
}
