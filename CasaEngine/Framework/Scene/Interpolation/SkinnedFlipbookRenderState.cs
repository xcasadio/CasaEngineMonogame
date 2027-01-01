using CasaEngine.Core.Math;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Scene.Interpolation;

/// <summary>
/// The held flipbook images of a skinned mesh drawn with the steps of a clock its entity is not drawn on (ADR-0648), next to
/// <see cref="SkinnedFadeRenderState"/>: a fade and an image can be on the same mesh. Allocates nothing once built.
/// </summary>
internal sealed class SkinnedFlipbookRenderState : IRenderInterpolated
{
    private readonly SkinnedMeshComponent _mesh;
    private readonly SteppedFlipbookImages _images = new();

    /// <summary>Starts from the images the mesh holds now, those of the step before the change.</summary>
    public SkinnedFlipbookRenderState(SkinnedMeshComponent mesh, RenderInterpolationClock clock)
    {
        _mesh = mesh;
        Clock = clock;
        _images.Reset(mesh);
    }

    /// <summary>The clock whose steps the images are drawn with.</summary>
    public RenderInterpolationClock Clock { get; }

    /// <summary>True once the render pose of the mesh was cut with its root: the pose, which holds the same images, is drawn.</summary>
    public bool IsHandedOver { get; set; }

    /// <summary>The images to draw inside the render scope of the clock, or null when this state has nothing to say.</summary>
    public int[] Drawn()
    {
        if (IsHandedOver || !Clock.IsRenderScopeOpen)
        {
            return null;
        }

        bool lastStep = Clock.Alpha >= 1f;
        if (lastStep)
        {
            // The last step is reached: when no other comes, the logic is drawn, as for a fade.
            _images.Capture(_mesh);
        }

        return _images.Drawn(_mesh, lastStep);
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        if (!keepPrevious)
        {
            _images.Advance();
        }

        _images.Capture(_mesh);
    }
}
