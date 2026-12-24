#nullable enable
using System.Diagnostics.CodeAnalysis;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices.ViewportHandles;

/// <summary>
/// The handle providers by component type. A component uses the provider of its exact type, else the one of its nearest base
/// type. Used on the game thread only.
/// </summary>
public sealed class ViewportHandleProviderRegistry
{
    private readonly Dictionary<Type, IViewportHandleProvider> _providers = new();

    public static ViewportHandleProviderRegistry Current { get; } = new();

    /// <summary>Internal for the tests, which need a registry of their own; the editor uses <see cref="Current"/>.</summary>
    internal ViewportHandleProviderRegistry()
    {
    }

    /// <summary>Raised after a provider is registered or unregistered.</summary>
    public event Action? Changed;

    /// <summary>Registers the provider of a component type. Disposing the result unregisters it.</summary>
    /// <exception cref="ArgumentException"><paramref name="componentType"/> is not a component type.</exception>
    /// <exception cref="InvalidOperationException">The type already has a provider.</exception>
    public IDisposable Register(Type componentType, IViewportHandleProvider provider)
    {
        ArgumentNullException.ThrowIfNull(componentType);
        ArgumentNullException.ThrowIfNull(provider);

        if (!typeof(EntityComponent).IsAssignableFrom(componentType))
        {
            throw new ArgumentException($"'{componentType.FullName}' is not a component type.", nameof(componentType));
        }

        if (!_providers.TryAdd(componentType, provider))
        {
            throw new InvalidOperationException($"The component type '{componentType.FullName}' already has a viewport handle provider.");
        }

        Changed?.Invoke();
        return new Registration(this, componentType);
    }

    public bool TryGetProvider(Type componentType, [NotNullWhen(true)] out IViewportHandleProvider? provider)
    {
        ArgumentNullException.ThrowIfNull(componentType);

        for (var type = componentType; type != null; type = type.BaseType)
        {
            if (_providers.TryGetValue(type, out provider))
            {
                return true;
            }
        }

        provider = null;
        return false;
    }

    private void Unregister(Type componentType)
    {
        _providers.Remove(componentType);
        Changed?.Invoke();
    }

    private sealed class Registration : IDisposable
    {
        private ViewportHandleProviderRegistry? _registry;
        private Type? _componentType;

        public Registration(ViewportHandleProviderRegistry registry, Type componentType)
        {
            _registry = registry;
            _componentType = componentType;
        }

        public void Dispose()
        {
            // Both references are dropped: a registration kept by a plugin host must not hold an unloaded component type.
            var registry = _registry;
            var componentType = _componentType;
            _registry = null;
            _componentType = null;
            if (registry != null && componentType != null)
            {
                registry.Unregister(componentType);
            }
        }
    }
}
