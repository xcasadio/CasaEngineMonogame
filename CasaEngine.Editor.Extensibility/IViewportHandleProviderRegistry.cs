using CasaEngine.EditorServices.ViewportHandles;

namespace CasaEngine.Editor.Extensibility;

/// <summary>The providers of the handles shown in the world viewport for the components of a type (ADR-0398).</summary>
public interface IViewportHandleProviderRegistry
{
    /// <summary>
    /// Registers the provider of <paramref name="componentType"/>. A component uses the provider of its exact type, else the one of
    /// its nearest base type.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="componentType"/> is not a component type.</exception>
    /// <exception cref="InvalidOperationException">The type already has a provider, of the editor or of a plugin.</exception>
    IDisposable Register(Type componentType, IViewportHandleProvider provider);
}
