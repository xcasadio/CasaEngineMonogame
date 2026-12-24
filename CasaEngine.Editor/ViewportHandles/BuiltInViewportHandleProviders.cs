using System;
using CasaEngine.Editor.ViewportHandles.Splines;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>The viewport handle providers of the engine's own components.</summary>
public static class BuiltInViewportHandleProviders
{
    /// <summary>Registers the built-in providers, once per registry.</summary>
    public static void RegisterAll(ViewportHandleProviderRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.Register(typeof(SplineComponent), new SplineHandleProvider());
    }
}
