using CasaEngine.Core.Math;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Scene.Interpolation;

/// <summary>
/// What a fade of a cutscene changes on a skinned mesh, its opacity and its blending, kept at the two last committed steps of a
/// clock its entity is not drawn on (ADR-0463). Drawn by step, like the material values of a <c>SkinnedMeshRenderPose</c>; the
/// place, the pose and the other values of the mesh stay those of the logic. Allocates nothing once built.
/// </summary>
internal sealed class SkinnedFadeRenderState : IRenderInterpolated
{
    private readonly SkinnedMeshComponent _mesh;
    private Values _previous;
    private Values _current;

    /// <summary>Starts from the values the mesh has now, those of the step before the fade.</summary>
    public SkinnedFadeRenderState(SkinnedMeshComponent mesh, RenderInterpolationClock clock)
    {
        _mesh = mesh;
        Clock = clock;
        _current = ReadLogic();
        _previous = _current;
    }

    /// <summary>The clock whose steps the fade is drawn with.</summary>
    public RenderInterpolationClock Clock { get; }

    /// <summary>
    /// True once the render pose of the mesh was cut with its root (ADR-0379): from there the pose, which holds the same values
    /// by step, is drawn as it is. A gesture that attaches the entity after the fade started gives the mesh that pose.
    /// </summary>
    public bool IsHandedOver { get; set; }

    /// <summary>The values to draw: <paramref name="values"/> with the fade of the drawn step, inside the render scope of the clock.</summary>
    public SkinnedMaterialValues Apply(in SkinnedMaterialValues values)
    {
        if (IsHandedOver || !Clock.IsRenderScopeOpen)
        {
            return values;
        }

        if (Clock.Alpha >= 1f)
        {
            // The last step is reached: when no other comes, the logic is drawn. Kept, so that the next step starts from it.
            _current = ReadLogic();
        }

        Values drawn = Clock.Alpha >= 1f ? _current : _previous;
        return values with
        {
            Opacity = drawn.Opacity,
            BlendModeOverride = drawn.Mode,
            UseNearestFadedSurface = drawn.UseNearestFadedSurface,
            BlendLayering = drawn.Layering,
        };
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        if (!keepPrevious)
        {
            _previous = _current;
        }

        _current = ReadLogic();
    }

    private Values ReadLogic() => new(_mesh.Opacity, _mesh.BlendOverride.Mode, _mesh.BlendOverride.UseNearestFadedSurface, _mesh.BlendLayering);

    private readonly record struct Values(float Opacity, RiggedMaterialBlendMode? Mode, bool UseNearestFadedSurface, SkinnedBlendLayering Layering);
}
