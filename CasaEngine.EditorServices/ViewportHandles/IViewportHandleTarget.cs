#nullable enable
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices.ViewportHandles;

/// <summary>The handles, lines and actions of one component, given by a <see cref="IViewportHandleProvider"/>.</summary>
public interface IViewportHandleTarget : IViewportHandleContent
{
    EntityComponent Component { get; }
}
