using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Extensibility;

/// <summary>What an <see cref="IComponentEditor"/> needs to describe a component. Its properties write through the undo history.</summary>
public interface IComponentEditorContext
{
    /// <summary>The window of the Details panel, for the elements the editor creates.</summary>
    MGWindow Window { get; }

    /// <summary>The selected component.</summary>
    EntityComponent Component { get; }

    /// <summary>
    /// Adds a category with the serialized properties of <paramref name="target"/>, as the generic details show them. Returns false,
    /// adding nothing, when no property is left.
    /// </summary>
    /// <param name="target">The component, or an object it owns.</param>
    /// <param name="excludedPropertyNames">The properties the editor shows itself, or hides.</param>
    bool AddProperties(InspectorBuilder builder, object target, string category, params string[] excludedPropertyNames);

    /// <summary>A property read and written by delegates. Each written value is one history entry, "Edit [component] [name]".</summary>
    /// <param name="afterApply">Called after the value is written, undone or redone.</param>
    InspectorProperty<T> CreateProperty<T>(string name, Func<T> getter, Action<T> setter, Action afterApply = null);

    /// <summary>Asks the panel to build the details again, when a value changes which properties are shown.</summary>
    void RequestRefresh();
}
