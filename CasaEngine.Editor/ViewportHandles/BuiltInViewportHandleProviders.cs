using System;
using CasaEngine.EditorServices.ViewportHandles;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>The viewport handle providers of the engine's own components.</summary>
public static class BuiltInViewportHandleProviders
{
    /// <summary>Registers the built-in providers, once per registry.</summary>
    public static void RegisterAll(ViewportHandleProviderRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
    }
}
