namespace CasaEngine.Editor.Extensibility;

/// <summary>The editors shown in the Details panel for the components of a type.</summary>
public interface IComponentEditorRegistry
{
    /// <summary>
    /// Registers the editor of <paramref name="componentType"/> and of its subclasses. The registration of the closest base type of
    /// a component is used; at the same distance, a plugin comes before the editor's own.
    /// </summary>
    /// <param name="factory">Called each time the Details panel shows a component.</param>
    /// <exception cref="ArgumentException"><paramref name="componentType"/> is not a component type.</exception>
    /// <exception cref="InvalidOperationException">A plugin already registered an editor for this type.</exception>
    IDisposable Register(Type componentType, Func<IComponentEditor> factory);
}
