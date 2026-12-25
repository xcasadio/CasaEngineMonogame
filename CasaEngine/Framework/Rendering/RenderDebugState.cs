using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>What the meshes of a view are drawn as. The values are the indexes of the <c>render.view</c> choice.</summary>
internal enum DebugRenderMode
{
    Normal,
    Wireframe,
    Unlit,
    Normals,
    Depth,
    Overdraw,
    LightingOnly,
    NoTexture,
}

/// <summary>
/// What the debug tools change in the drawing of a view (ADR-0508). One object per game, shared by its views; a view holds
/// none while nothing is changed, and a game without the debug tools holds none at all. Nothing of the world is written.
/// </summary>
internal sealed class RenderDebugState
{
    public bool HideShadows;
    public bool HideBloom;
    public bool HideSsao;
    public bool HideFog;
    public bool HideAntiAliasing;
    public bool HideTonemap;

    /// <summary>Added to the exposure of the world, in stops.</summary>
    public float ExposureOffset;

    // The families hidden at draw time: their queues are still filled and emptied, and a hidden object keeps its shadow.
    public bool HideSky;
    public bool HideOpaque;
    public bool HideTransparent;
    public bool HideParticles;
    public bool HideInterface;

    /// <summary>What the static and skinned meshes are drawn as.</summary>
    public DebugRenderMode Mode;

    /// <summary>True when the view replaces the shader of the meshes (ADR-0509): it then draws with the legacy colours and
    /// without post effects, so the values read on screen are the ones written.</summary>
    public bool ReplacesShaders => Mode is DebugRenderMode.Unlit or DebugRenderMode.Normals
        or DebugRenderMode.Depth or DebugRenderMode.Overdraw;

    /// <summary>True when the meshes keep their materials and read white textures instead of theirs.</summary>
    public bool UsesWhiteTextures => Mode is DebugRenderMode.LightingOnly or DebugRenderMode.NoTexture;

    /// <summary>What <see cref="UsesWhiteTextures"/> holds on the graphics card.</summary>
    public readonly DebugWhiteCopies WhiteCopies = new();

    internal const float DefaultDepthRange = 100f;

    /// <summary>The distance the depth view shows as white, in world units.</summary>
    public float DepthRange = DefaultDepthRange;

    /// <summary>The entities the view under the free camera keeps are those of the moment this was turned on.</summary>
    public bool FreezeVisible;

    /// <summary>The volume kept while <see cref="FreezeVisible"/> is on; null until a view under the free camera is drawn.</summary>
    public Matrix? FrozenViewProjection;

    /// <summary>
    /// <paramref name="frame"/>, culled with the frozen volume when <paramref name="view"/> is the one the free camera draws.
    /// The other views, and the shadows, keep their own culling.
    /// </summary>
    public RenderFrame Freeze(RenderView view, in RenderFrame frame)
    {
        if (!FreezeVisible || view.ViewpointOverride is null)
        {
            return frame;
        }

        FrozenViewProjection ??= frame.ViewProjection;
        return frame with { CullingViewProjection = FrozenViewProjection };
    }

    /// <summary>The draws the view could not replace in the last frame rendered.</summary>
    public int SkippedItems;

    // The render that SkippedItems counts.
    public long SkippedRenderIndex;

    /// <summary>The compiled <c>DebugView</c> effect of the static meshes, given by their renderer.</summary>
    public ShaderWrapper ViewShader;

    // One line version of each rasterizer state the meshes were drawn with, made once.
    private readonly Dictionary<RasterizerState, RasterizerState> _wireframeStates = new();

    internal int WireframeStateCount => _wireframeStates.Count;

    /// <summary>The same state filling the edges of the triangles only: same culling, depth bias and scissor.</summary>
    public RasterizerState Wireframe(RasterizerState state)
    {
        if (state.FillMode == FillMode.WireFrame)
        {
            return state;
        }

        if (!_wireframeStates.TryGetValue(state, out var wireframe))
        {
            wireframe = new RasterizerState
            {
                CullMode = state.CullMode,
                FillMode = FillMode.WireFrame,
                DepthBias = state.DepthBias,
                SlopeScaleDepthBias = state.SlopeScaleDepthBias,
                MultiSampleAntiAlias = state.MultiSampleAntiAlias,
                DepthClipEnable = state.DepthClipEnable,
                ScissorTestEnable = state.ScissorTestEnable,
            };
            _wireframeStates.Add(state, wireframe);
        }

        return wireframe;
    }

    /// <summary>True while the views are drawn as their world asks.</summary>
    public bool IsNeutral
        => !HideShadows && !HideBloom && !HideSsao && !HideFog && !HideAntiAliasing && !HideTonemap && ExposureOffset == 0f
            && !HideSky && !HideOpaque && !HideTransparent && !HideParticles && !HideInterface
            && Mode == DebugRenderMode.Normal && !FreezeVisible;

    /// <summary>
    /// The environment of a frame with the cuts applied. A copy: the resolved value cached per view stays the one of the
    /// world. The shadows and the colour pipeline are decided before the resolution, by the render pipeline.
    /// </summary>
    public ResolvedEnvironmentSettings Apply(in ResolvedEnvironmentSettings environment)
        => environment with
        {
            ColorPipelineMode = HideTonemap || ReplacesShaders ? ColorPipelineMode.Legacy : environment.ColorPipelineMode,
            BloomEnabled = environment.BloomEnabled && !HideBloom,
            SsaoEnabled = environment.SsaoEnabled && !HideSsao,
            FogMode = HideFog ? FogMode.Off : environment.FogMode,
            AntiAliasing = HideAntiAliasing ? AntiAliasingMode.None : environment.AntiAliasing,
            Exposure = ExposureOffset == 0f ? environment.Exposure : environment.Exposure * MathF.Pow(2f, ExposureOffset),
        };

    public void Clear()
    {
        HideShadows = false;
        HideBloom = false;
        HideSsao = false;
        HideFog = false;
        HideAntiAliasing = false;
        HideTonemap = false;
        ExposureOffset = 0f;
        HideSky = false;
        HideOpaque = false;
        HideTransparent = false;
        HideParticles = false;
        HideInterface = false;
        Mode = DebugRenderMode.Normal;
        DepthRange = DefaultDepthRange;
        SkippedItems = 0;
        FreezeVisible = false;
        FrozenViewProjection = null;
        WhiteCopies.Release();
    }
}
