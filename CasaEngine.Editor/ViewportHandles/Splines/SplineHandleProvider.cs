#nullable enable
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Editor.ViewportHandles.Splines;

/// <summary>Gives the viewport the points, tangents and markers of a <see cref="SplineComponent"/> (ADR-0395).</summary>
internal sealed class SplineHandleProvider : IViewportHandleProvider
{
    public IViewportHandleTarget? CreateTarget(EntityComponent component)
        => component is SplineComponent { Spline: not null } splineComponent ? new SplineHandleTarget(splineComponent) : null;
}
