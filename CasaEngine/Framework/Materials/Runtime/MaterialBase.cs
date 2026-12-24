using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Materials.Runtime;

/// <summary>Rendering queue ordering. Lower values = rendered first.</summary>
public enum RenderQueue
{
    Opaque      = 2000,
    AlphaTest   = 2500,
    Transparent = 3000,
    Overlay     = 4000,
}

/// <summary>
/// Base class for all materials. Holds render states and the shader reference.
/// Concrete sub-classes (UnlitTextureMaterial, LitDiffuseMaterial…) implement
/// <see cref="Bind"/> to push their specific parameters to the shader.
/// </summary>
public abstract class MaterialBase : ISerializable
{
    public virtual bool SupportsVariantTechniqueSelection => true;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;

    private bool _missingGroupTintNoted;

    /// <summary>One note, the first time a tinted draw of this material goes through a shader without the group tint (ADR-0436).</summary>
    internal void NoteMissingGroupTint()
    {
        if (_missingGroupTintNoted)
        {
            return;
        }

        _missingGroupTintNoted = true;
        Logs.WriteInfo($"The shader of material '{Name}' has no group tint; its meshes are drawn without the tint of their render group (ADR-0436).");
    }

    // --- Render states (null = use renderer defaults) ---

    public BlendState BlendState { get; set; }
    public DepthStencilState DepthStencilState { get; set; }
    /// <summary>The rasterizer state of the material, without its depth bias: the shadow pass and the skinned path use it.</summary>
    public RasterizerState RasterizerState
    {
        get => _rasterizerState;
        set
        {
            _rasterizerState = value;
            _depthBiasedRasterizerState = null;
        }
    }

    public SamplerState SamplerState { get; set; }

    // --- Depth bias (ADR-0329) ---

    private RasterizerState _rasterizerState;
    private RasterizerState _depthBiasedRasterizerState;
    private float _depthBias;
    private float _slopeScaleDepthBias;

    /// <summary>
    /// Constant term of the depth bias, the <see cref="Microsoft.Xna.Framework.Graphics.RasterizerState.DepthBias"/> of MonoGame;
    /// a negative value brings the surface closer to the camera. The size of one unit depends on the backend and the depth
    /// format (ADR-0329, D28). Default 0.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a finite number.</exception>
    public float DepthBias
    {
        get => _depthBias;
        set
        {
            _depthBias = CheckDepthBiasTerm(value, nameof(DepthBias));
            _depthBiasedRasterizerState = null;
        }
    }

    /// <summary>
    /// Slope term of the depth bias, the <see cref="Microsoft.Xna.Framework.Graphics.RasterizerState.SlopeScaleDepthBias"/> of
    /// MonoGame: it multiplies the largest depth slope of the triangle. Default 0.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a finite number.</exception>
    public float SlopeScaleDepthBias
    {
        get => _slopeScaleDepthBias;
        set
        {
            _slopeScaleDepthBias = CheckDepthBiasTerm(value, nameof(SlopeScaleDepthBias));
            _depthBiasedRasterizerState = null;
        }
    }

    /// <summary>
    /// <see cref="RasterizerState"/> with the depth bias added (ADR-0329, D13), shared by the materials of equal states
    /// (<see cref="Rendering.Draw.DepthBiasRasterizerStateCache"/>); the state itself, or the renderer default when it is null,
    /// without bias. The colour pass and the scene depth pre-pass of the static meshes use it.
    /// </summary>
    public RasterizerState DepthBiasedRasterizerState
        => _depthBiasedRasterizerState ??= Rendering.Draw.DepthBiasRasterizerStateCache.Get(_rasterizerState, _depthBias, _slopeScaleDepthBias);

    private static float CheckDepthBiasTerm(float value, string name)
        => float.IsFinite(value)
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "A depth bias term must be a finite number.");

    // --- Sorting ---

    public bool IsTransparent { get; set; }
    public RenderQueue Queue { get; set; } = RenderQueue.Opaque;
    public float AlphaCutoff { get; set; } = 0.5f;

    // --- Texture coordinate transform (ADR-0324) ---

    private Vector2 _uvOffset = Vector2.Zero;
    private Vector2 _uvScale = Vector2.One;
    private Vector2 _uvScrollVelocity = Vector2.Zero;

    /// <summary>Fixed offset added to the scaled texture coordinates. A component that is not finite is read as 0.</summary>
    public Vector2 UvOffset
    {
        get => _uvOffset;
        set => _uvOffset = SanitizeVector2(value, 0.0f);
    }

    /// <summary>Scale of the texture coordinates, applied before the offset. A component that is not finite is read as 1.</summary>
    public Vector2 UvScale
    {
        get => _uvScale;
        set => _uvScale = SanitizeVector2(value, 1.0f);
    }

    /// <summary>
    /// Scroll speed of the texture coordinates, in texture coordinates per second of the time of the world that draws the
    /// material. A component that is not finite is read as 0.
    /// </summary>
    public Vector2 UvScrollVelocity
    {
        get => _uvScrollVelocity;
        set => _uvScrollVelocity = SanitizeVector2(value, 0.0f);
    }

    private Vector2 _uvWrapRectMin = Vector2.Zero;
    private Vector2 _uvWrapRectMax = Vector2.Zero;

    /// <summary>
    /// Lower corner of the sub-rectangle, in texture coordinates, inside which the transformed coordinates wrap (ADR-0325). The
    /// rectangle is active when <see cref="UvWrapRectMax"/> is greater on both axes. A component that is not finite is read as 0.
    /// </summary>
    public Vector2 UvWrapRectMin
    {
        get => _uvWrapRectMin;
        set => _uvWrapRectMin = SanitizeVector2(value, 0.0f);
    }

    /// <summary>Upper corner of the wrap sub-rectangle (ADR-0325). A component that is not finite is read as 0.</summary>
    public Vector2 UvWrapRectMax
    {
        get => _uvWrapRectMax;
        set => _uvWrapRectMax = SanitizeVector2(value, 0.0f);
    }

    /// <summary>True when the wrap sub-rectangle is active: its maximum is greater than its minimum on both axes.</summary>
    public bool HasUvWrapRect => _uvWrapRectMax.X > _uvWrapRectMin.X && _uvWrapRectMax.Y > _uvWrapRectMin.Y;

    /// <summary>
    /// The texture whose half texel keeps the wrapped coordinates inside the sub-rectangle (ADR-0325): the base texture of the
    /// material, or null (no half texel).
    /// </summary>
    public virtual Texture2D UvWrapReferenceTexture => null;

    /// <summary>
    /// The texture coordinate transform of this material at <paramref name="worldTime"/> seconds of the time of the world that draws
    /// it (ADR-0324, D3): scale <see cref="UvScale"/>, offset <see cref="UvOffset"/> plus the scroll, whose part
    /// <c>UvScrollVelocity * worldTime</c> is computed in double precision and reduced to [0, 1), or modulo the size of the wrap
    /// sub-rectangle when it is active (ADR-0325). Allocation-free.
    /// </summary>
    public MaterialUvTransform GetUvTransform(double worldTime)
    {
        if (!HasUvWrapRect)
        {
            var scroll = new Vector2(
                ReduceScroll(_uvScrollVelocity.X, worldTime),
                ReduceScroll(_uvScrollVelocity.Y, worldTime));
            return new MaterialUvTransform(_uvScale, _uvOffset + scroll);
        }

        Vector2 size = _uvWrapRectMax - _uvWrapRectMin;
        var wrappedScroll = new Vector2(
            ReduceScroll(_uvScrollVelocity.X, worldTime, size.X),
            ReduceScroll(_uvScrollVelocity.Y, worldTime, size.Y));
        return CreateWrappedTransform(_uvOffset + wrappedScroll);
    }

    /// <summary>
    /// The texture coordinate transform of this material when the game sets the offset itself (ADR-0324, D5): scale
    /// <see cref="UvScale"/>, offset <paramref name="offsetOverride"/>, which replaces the fixed offset and the scroll. The wrap
    /// sub-rectangle of the material still applies (ADR-0325).
    /// </summary>
    public MaterialUvTransform GetUvTransform(Vector2 offsetOverride)
        => HasUvWrapRect ? CreateWrappedTransform(offsetOverride) : new MaterialUvTransform(_uvScale, offsetOverride);

    private MaterialUvTransform CreateWrappedTransform(Vector2 offset)
    {
        Texture2D reference = UvWrapReferenceTexture;
        Vector2 halfTexel = reference is null || reference.Width <= 0 || reference.Height <= 0
            ? Vector2.Zero
            : new Vector2(0.5f / reference.Width, 0.5f / reference.Height);
        return new MaterialUvTransform(_uvScale, offset, CreateWrapRect(_uvWrapRectMin, _uvWrapRectMax), CreateWrapClamp(_uvWrapRectMin, _uvWrapRectMax, halfTexel));
    }

    /// <summary>xy = minimum, zw = size: the shader constant <c>UvWrapRect</c>.</summary>
    internal static Vector4 CreateWrapRect(Vector2 min, Vector2 max)
        => new(min.X, min.Y, max.X - min.X, max.Y - min.Y);

    /// <summary>
    /// xy = lower bound, zw = upper bound: the rectangle moved inward by <paramref name="halfTexel"/>. An axis narrower than one
    /// texel clamps to its centre.
    /// </summary>
    internal static Vector4 CreateWrapClamp(Vector2 min, Vector2 max, Vector2 halfTexel)
    {
        var lower = min + halfTexel;
        var upper = max - halfTexel;
        if (lower.X > upper.X)
        {
            lower.X = upper.X = (min.X + max.X) * 0.5f;
        }

        if (lower.Y > upper.Y)
        {
            lower.Y = upper.Y = (min.Y + max.Y) * 0.5f;
        }

        return new Vector4(lower.X, lower.Y, upper.X, upper.Y);
    }

    /// <summary>The fractional part of <paramref name="velocity"/> * <paramref name="time"/>, in [0, 1), computed in double.</summary>
    internal static float ReduceScroll(float velocity, double time)
        => ReduceScroll(velocity, time, 1.0f);

    /// <summary>
    /// <paramref name="velocity"/> * <paramref name="time"/> modulo <paramref name="period"/> (greater than 0), in [0, period),
    /// computed in double.
    /// </summary>
    internal static float ReduceScroll(float velocity, double time, float period)
    {
        if (velocity == 0.0f || !double.IsFinite(time))
        {
            return 0.0f;
        }

        double position = velocity * time / period;
        double fraction = position - Math.Floor(position);
        float result = (float)(fraction * period);

        // A remainder just under the period rounds to the period in single precision, which is the same place as 0.
        return result >= period ? 0.0f : result;
    }

    private static Vector2 SanitizeVector2(Vector2 value, float fallback)
        => new(float.IsFinite(value.X) ? value.X : fallback, float.IsFinite(value.Y) ? value.Y : fallback);

    // --- Shadow casting/receiving (placeholder — used from Phase 10) ---

    public bool CastShadows { get; set; } = true;
    public bool ReceiveShadows { get; set; } = true;

    /// <summary>
    /// True when the fog of the world does not affect the surfaces drawn with this material, static or skinned. False by default.
    /// It has no effect on a material whose shader applies no fog, such as <see cref="StaticEffectMaterial"/>.
    /// </summary>
    public bool DisableFog { get; set; }

    // --- Shader reference ---

    /// <summary>Asset ID of the Effect used to render this material. Resolved at load time.</summary>
    public Guid ShaderAssetId { get; set; } = Guid.Empty;

    // -------------------------------------------------------------------------
    // Abstract surface area
    // -------------------------------------------------------------------------

    /// <summary>
    /// Selects the technique to use for this material on the already resolved shader.
    /// Called by the renderer before <see cref="Bind"/> so shader routing and technique selection
    /// are no longer hidden inside material parameter uploads.
    /// </summary>
    public virtual void SelectTechnique(ShaderWrapper shader, in RenderContext context, ShaderFeature features)
    {
    }

    /// <summary>
    /// Returns true when the material must choose or override the technique after shader resolution.
    /// Materials that only rely on canonical shader variants can keep the selector decision.
    /// </summary>
    public virtual bool RequiresMaterialTechniqueSelection(
        bool techniqueSelectedBySelector,
        in RenderContext context,
        ShaderFeature features)
        => !techniqueSelectedBySelector || !SupportsVariantTechniqueSelection;

    /// <summary>
    /// Pushes all material-specific shader parameters (WVP, textures, scalars…).
    /// Called once per draw item after render states are applied.
    /// </summary>
    public abstract void Bind(ShaderWrapper shader, in RenderContext context, Matrix world);

    /// <summary>
    /// The texture whose alpha cuts out the shadow of this material (compared to <see cref="AlphaCutoff"/>), or null when the
    /// shadow is solid. Only a material in the <see cref="RenderQueue.AlphaTest"/> queue with a base colour texture provides one.
    /// </summary>
    public virtual Texture2D ShadowMaskTexture => null;

    public virtual MaterialShaderCapabilities GetShaderCapabilities()
        => CreateShaderCapabilities(MaterialShaderFamily.Lit);

    /// <summary>
    /// Returns the <see cref="ShaderFeature"/> flags active for this material,
    /// optionally considering the <paramref name="mesh"/> (Phase 7).
    /// This is a compatibility wrapper over <see cref="RenderFeatureResolver"/>.
    /// Asset-backed draw paths should prefer <see cref="CompiledMaterial.Features"/>, while
    /// runtime-only materials can still query this helper when no compiled snapshot exists.
    /// </summary>
    public virtual ShaderFeature GetFeatures(StaticModelMesh mesh = null)
        => mesh is null
            ? RenderFeatureResolver.ResolveMaterialFeatures(this)
            : RenderFeatureResolver.Resolve(this, mesh);

    // -------------------------------------------------------------------------
    // Serialisation
    // -------------------------------------------------------------------------

    public virtual void Load(JObject element)
    {
        if (element["id"] is { } idToken)
        {
            Id = Guid.Parse(idToken.Value<string>()!);
        }

        Name = element["name"]?.Value<string>() ?? string.Empty;
        IsTransparent = element["is_transparent"]?.Value<bool>() ?? false;
        AlphaCutoff = element["alpha_cutoff"]?.Value<float>() ?? AlphaCutoff;

        if (element["queue"] is { } queueToken &&
            Enum.TryParse<RenderQueue>(queueToken.Value<string>(), out var queue))
        {
            Queue = queue;
        }

        if (element["shader_asset_id"] is { } shaderToken)
        {
            ShaderAssetId = Guid.Parse(shaderToken.Value<string>()!);
        }

        CastShadows    = element["cast_shadows"]?.Value<bool>() ?? true;
        ReceiveShadows = element["receive_shadows"]?.Value<bool>() ?? true;

        LoadRenderStates(element);
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    protected MaterialShaderCapabilities CreateShaderCapabilities(
        MaterialShaderFamily shaderFamily,
        bool hasBasColorTexture = false,
        bool hasNormalMap = false,
        bool hasEmissive = false,
        bool hasReflection = false,
        bool isTransparent = false)
        => new(
            shaderFamily,
            hasBasColorTexture,
            hasNormalMap,
            hasEmissive,
            hasReflection,
            Queue == RenderQueue.AlphaTest,
            IsEffectivelyTransparent() || isTransparent);

    protected bool IsEffectivelyTransparent()
    {
        if (Queue == RenderQueue.AlphaTest)
        {
            return false;
        }

        if (IsTransparent || Queue >= RenderQueue.Transparent)
        {
            return true;
        }

        return ReferenceEquals(BlendState, BlendState.AlphaBlend) ||
               ReferenceEquals(BlendState, BlendState.NonPremultiplied) ||
               ReferenceEquals(BlendState, BlendState.Additive);
    }

    private static readonly Dictionary<string, BlendState> BlendStateMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Opaque"]              = BlendState.Opaque,
        ["AlphaBlend"]          = BlendState.AlphaBlend,
        ["Additive"]            = BlendState.Additive,
        ["NonPremultiplied"]    = BlendState.NonPremultiplied,
    };

    private static readonly Dictionary<string, DepthStencilState> DepthStateMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Default"]  = DepthStencilState.Default,
        ["None"]     = DepthStencilState.None,
        ["Read"]     = DepthStencilState.DepthRead,
    };

    private static readonly Dictionary<string, RasterizerState> RasterizerMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CullNone"]                = RasterizerState.CullNone,
        ["CullClockwise"]           = RasterizerState.CullClockwise,
        ["CullCounterClockwise"]    = RasterizerState.CullCounterClockwise,
    };

    private static readonly Dictionary<string, SamplerState> SamplerMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["LinearClamp"]         = SamplerState.LinearClamp,
        ["LinearWrap"]          = SamplerState.LinearWrap,
        ["PointClamp"]          = SamplerState.PointClamp,
        ["PointWrap"]           = SamplerState.PointWrap,
        ["AnisotropicClamp"]    = SamplerState.AnisotropicClamp,
        ["AnisotropicWrap"]     = SamplerState.AnisotropicWrap,
    };

    // -------------------------------------------------------------------------
    // Editor-facing render-state helpers
    // -------------------------------------------------------------------------

    public static IReadOnlyList<string> BlendStateNames         => new List<string>(BlendStateMap.Keys);
    public static IReadOnlyList<string> DepthStencilStateNames  => new List<string>(DepthStateMap.Keys);
    public static IReadOnlyList<string> RasterizerStateNames    => new List<string>(RasterizerMap.Keys);
    public static IReadOnlyList<string> SamplerStateNames       => new List<string>(SamplerMap.Keys);

    public string GetBlendStateName()       => BlendState    == null ? "Opaque"                : GetKeyOrDefault(BlendStateMap, BlendState!,    "Opaque");
    public string GetDepthStateName()       => DepthStencilState == null ? "Default"           : GetKeyOrDefault(DepthStateMap, DepthStencilState!, "Default");
    public string GetRasterizerStateName()  => RasterizerState == null ? "CullCounterClockwise": GetKeyOrDefault(RasterizerMap, RasterizerState!, "CullCounterClockwise");
    public string GetSamplerStateName()     => SamplerState  == null ? "AnisotropicClamp"      : GetKeyOrDefault(SamplerMap,   SamplerState!,   "AnisotropicClamp");

    public void SetBlendStateByName(string name)      { if (BlendStateMap.TryGetValue(name, out var v))
        {
            BlendState = v;
        }
    }
    public void SetDepthStateByName(string name)      { if (DepthStateMap.TryGetValue(name, out var v))
        {
            DepthStencilState = v;
        }
    }
    public void SetRasterizerStateByName(string name) { if (RasterizerMap.TryGetValue(name, out var v))
        {
            RasterizerState = v;
        }
    }
    public void SetSamplerStateByName(string name)    { if (SamplerMap.TryGetValue(name, out var v))
        {
            SamplerState = v;
        }
    }

    private void LoadRenderStates(JObject element)
    {
        if (element["blend_state"] is { } b && BlendStateMap.TryGetValue(b.Value<string>()!, out var blend))
        {
            BlendState = blend;
        }

        if (element["depth_stencil_state"] is { } d && DepthStateMap.TryGetValue(d.Value<string>()!, out var depth))
        {
            DepthStencilState = depth;
        }

        if (element["rasterizer_state"] is { } r && RasterizerMap.TryGetValue(r.Value<string>()!, out var rasterizer))
        {
            RasterizerState = rasterizer;
        }

        if (element["sampler_state"] is { } s && SamplerMap.TryGetValue(s.Value<string>()!, out var sampler))
        {
            SamplerState = sampler;
        }
    }

    private void SaveRenderStates(JObject jObject)
    {
        jObject["blend_state"]          = BlendState == null ? "Opaque" : GetKeyOrDefault(BlendStateMap, BlendState!, "Opaque");
        jObject["depth_stencil_state"]  = DepthStencilState == null ? "Default" : GetKeyOrDefault(DepthStateMap, DepthStencilState!, "Default");
        jObject["rasterizer_state"]     = RasterizerState == null ? "CullCounterClockwise" : GetKeyOrDefault(RasterizerMap, RasterizerState!, "CullCounterClockwise");
        jObject["sampler_state"]        = SamplerState == null ? "AnisotropicClamp" : GetKeyOrDefault(SamplerMap, SamplerState!, "AnisotropicClamp");
    }

    private static string GetKeyOrDefault<T>(Dictionary<string, T> map, T value, string defaultKey)
    {
        foreach (var kv in map)
            if (ReferenceEquals(kv.Value, value))
            {
                return kv.Key;
            }

        return defaultKey;
    }
}
