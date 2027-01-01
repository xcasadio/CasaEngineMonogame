using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shadows;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Aggregates all per-frame rendering data passed down to materials, passes and draw calls.
/// </summary>
public struct RenderContext
{
    /// <summary>The active graphics device.</summary>
    public Microsoft.Xna.Framework.Graphics.GraphicsDevice Device;

    /// <summary>Current game time.</summary>
    public Microsoft.Xna.Framework.GameTime GameTime;

    /// <summary>Camera matrices and viewport for the current view.</summary>
    public RenderFrame Frame;

    /// <summary>Lighting data (directional lights, ambient). Null until Phase 5.</summary>
    public LightingContext Lighting;

    /// <summary>
    /// The ambient of the model being drawn (ADR-0608), a display colour that replaces the flat ambient of the world, its intensity
    /// and the diffuse light of its environment map; null for a model that keeps them.
    /// </summary>
    internal Microsoft.Xna.Framework.Color? AmbientOverride;

    /// <summary>Effective environment data resolved for the current view.</summary>
    public ResolvedEnvironmentSettings Environment;

    /// <summary>Per-frame rendering statistics (draw calls, binds, etc.).</summary>
    public RenderStats Stats;

    /// <summary>Items drawn in the shadow map only, beside the drawn items; null when there are none.</summary>
    internal IReadOnlyList<RenderItem> ShadowCasterItems;

    /// <summary>Optional forward-shadow resources resolved for the current view.</summary>
    public ForwardShadowResources Shadows;

    /// <summary>Cache of the image-based-lighting textures (ADR-0110); null when the pipeline has none, in which case no IBL is bound.</summary>
    public IblCache Ibl;

    /// <summary>Host of the scene depth pre-pass (ADR-0116); null when the pipeline has none. The renderers draw their depth only when it is active.</summary>
    public SceneDepthPrepass SceneDepth;

    /// <summary>
    /// True when a picture was drawn behind the view (<see cref="ViewBackgroundRendererComponent"/>): the sky of the environment is not
    /// drawn, it would cover the picture. The environment lighting is not affected.
    /// </summary>
    public bool SkipSky;
}
