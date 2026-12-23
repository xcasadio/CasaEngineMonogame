#nullable enable
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices.ViewportHandles;

/// <summary>
/// Gives the world viewport the handles of one component type. Registered in <see cref="ViewportHandleProviderRegistry"/>.
/// Everything is called on the game thread.
/// </summary>
public interface IViewportHandleProvider
{
    /// <summary>The target of <paramref name="component"/>, or null when it has nothing to edit now (no asset, for instance).</summary>
    IViewportHandleTarget? CreateTarget(EntityComponent component);
}
