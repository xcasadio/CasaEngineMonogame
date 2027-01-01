using CasaEngine.Core.Logging;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Shaders;

/// <summary>
/// Manages a collection of compiled shader variants keyed by (<see cref="ShaderVariantKey"/>).
///
/// Technique name conventions (Phase 8):
/// Opaque, Opaque_Textured, AlphaTest, AlphaTest_Textured, Transparent,
/// Transparent_Textured, Skinned, Skinned_Textured, with optional draw-path
/// suffix _VertexColor.
///
/// Alias maps translate these canonical names to the actual technique names defined
/// in each .fx file (e.g. LitForward_PixelLighting_Texture_VertexColor).
/// NormalMap, Reflection, and light-count specialisation stay material-specific.
/// </summary>
public sealed class ShaderVariantLibrary
{
    private static readonly ShaderFeature[] CanonicalBaseFeatureSets =
    {
        ShaderFeature.None,
        ShaderFeature.BasColorTexture,
        ShaderFeature.AlphaTest,
        ShaderFeature.AlphaTest | ShaderFeature.BasColorTexture,
        ShaderFeature.Transparent,
        ShaderFeature.Transparent | ShaderFeature.BasColorTexture,
        ShaderFeature.Skinned,
        ShaderFeature.Skinned | ShaderFeature.BasColorTexture,
    };

    private static readonly ShaderFeature[] CanonicalDrawPathFeatureSets =
    {
        ShaderFeature.None,
        ShaderFeature.VertexColor,
    };

    private static readonly ShaderFeature[] TechniqueFallbackFeatureOrder =
    {
        ShaderFeature.VertexColor,
    };

    private const ShaderFeature CanonicalTechniqueFeatureMask =
        ShaderFeature.BasColorTexture |
        ShaderFeature.VertexColor |
        ShaderFeature.AlphaTest |
        ShaderFeature.Skinned |
        ShaderFeature.Transparent;

    private readonly ShaderManager _shaderManager;

    // Explicit variant registrations: key -> asset Guid of the compiled effect
    private readonly Dictionary<ShaderVariantKey, Guid> _variantAssets = new();

    // Resolved cache: key -> ready ShaderWrapper
    private readonly Dictionary<ShaderVariantKey, ShaderWrapper> _resolved = new();

    // Per-shader alias maps: shaderBaseId -> (canonicalName -> actualTechniqueName)
    private readonly Dictionary<Guid, Dictionary<string, string>> _aliasMap = new();

    // The technique selected for each key and the effect it was selected on, so a later draw builds no name. A null name:
    // that effect has no technique for the key, already reported.
    private readonly Dictionary<ShaderVariantKey, (Effect Effect, string? Name)> _techniqueNames = new();

    // Keys without any shader, warned once.
    private readonly HashSet<ShaderVariantKey> _missingShaders = new();

    // Cached once: Get runs at each draw.
    private readonly Func<ShaderVariantKey, ShaderWrapper> _resolveShader;
    private readonly Action<ShaderWrapper, ShaderVariantKey> _applyTechnique;

    public ShaderVariantLibrary(ShaderManager shaderManager)
    {
        _shaderManager = shaderManager ?? throw new ArgumentNullException(nameof(shaderManager));
        _resolveShader = ResolveShader;
        _applyTechnique = ApplyTechnique;
    }

    // Registration -------------------------------------------------------

    public void RegisterVariant(ShaderVariantKey key, Guid effectAssetId)
    {
        _variantAssets[key] = effectAssetId;
        _resolved.Remove(key);
        _techniqueNames.Remove(key);
    }

    /// <summary>
    /// Registers technique name aliases for shaderBaseId.
    /// Keys are canonical names (e.g. "Opaque_Textured"); values are actual .fx technique names.
    /// </summary>
    public void RegisterTechniqueAliases(Guid shaderBaseId, Dictionary<string, string> aliases)
    {
        if (!_aliasMap.TryGetValue(shaderBaseId, out var map))
        {
            map = new Dictionary<string, string>(aliases.Count, StringComparer.OrdinalIgnoreCase);
            _aliasMap[shaderBaseId] = map;
        }
        foreach (var (canonical, actual) in aliases)
            map[canonical] = actual;
        InvalidateAll();
    }

    /// <summary>Returns alias map for mapping canonical technique names to LitForward.fx ones.</summary>
    public static Dictionary<string, string> BuildLitForwardAliases()
        => BuildCanonicalAliasMap(ResolveLitForwardTechnique);

    /// <summary>
    /// Returns alias map for mapping canonical technique names to LitPbr.fx ones: the canonical names without alpha test go to
    /// <c>LitPbr</c>, those with alpha test to <c>LitPbr_AlphaTest</c>. The normal map techniques stay under material control
    /// (<c>LitPbr_NormalMap</c> and <c>LitPbr_NormalMap_AlphaTest</c> are chosen by the material, not by the canonical name).
    /// </summary>
    public static Dictionary<string, string> BuildLitPbrAliases()
        => BuildCanonicalAliasMap(ResolveLitPbrTechnique);

    /// <summary>Returns alias map for mapping canonical technique names to UnlitTexture.fx ones.</summary>
    public static Dictionary<string, string> BuildUnlitTextureAliases()
        => BuildCanonicalAliasMap(ResolveUnlitTechnique);

    /// <summary>Returns alias map for mapping canonical technique names to skinEffect.fx ones.</summary>
    public static Dictionary<string, string> BuildSkinnedEffectAliases()
        => BuildCanonicalAliasMap(_ => "RiggedModelDraw");

    /// <summary>Returns alias map for mapping canonical technique names to the dual-quaternion skinning techniques.</summary>
    public static Dictionary<string, string> BuildDualQuaternionSkinnedEffectAliases()
        => BuildCanonicalAliasMap(_ => "RiggedModelDrawDualQuaternion");

    /// <summary>Returns alias map sending every canonical technique name to the lit-pbr linear blend skinning technique of skinEffect.fx.</summary>
    public static Dictionary<string, string> BuildSkinnedPbrEffectAliases()
        => BuildCanonicalAliasMap(_ => "RiggedModelDrawPbr");

    /// <summary>Returns alias map sending every canonical technique name to the lit-pbr dual quaternion skinning technique of skinEffect.fx.</summary>
    public static Dictionary<string, string> BuildDualQuaternionSkinnedPbrEffectAliases()
        => BuildCanonicalAliasMap(_ => "RiggedModelDrawPbrDualQuaternion");

    /// <summary>Returns alias map sending every canonical technique name to the unlit linear blend skinning technique of skinEffect.fx.</summary>
    public static Dictionary<string, string> BuildSkinnedUnlitEffectAliases()
        => BuildCanonicalAliasMap(_ => "RiggedModelDrawUnlit");

    /// <summary>Returns alias map sending every canonical technique name to the unlit dual quaternion skinning technique of skinEffect.fx.</summary>
    public static Dictionary<string, string> BuildDualQuaternionSkinnedUnlitEffectAliases()
        => BuildCanonicalAliasMap(_ => "RiggedModelDrawUnlitDualQuaternion");

    // Lookup -------------------------------------------------------------

    /// <summary>
    /// Returns the best matching ShaderWrapper for key.
    /// Falls back to the base shader when no specific variant is registered.
    /// Returns null when the base shader itself is unavailable.
    /// </summary>
    public ShaderWrapper Get(ShaderVariantKey key)
    {
        // A resolved wrapper does not go through the manager again: let it take up the replaced effects first.
        _shaderManager.TakeUpReplacedEffects();
        var shader = GetOrResolve(key, _resolved, _resolveShader, _applyTechnique);
        if (shader is null)
        {
            // Not kept: the shader can be repaired or catalogued later. ShaderManager keeps the failed load cheap.
            _resolved.Remove(key);
        }

        return shader;
    }

    internal static TShader GetOrResolve<TShader>(
        ShaderVariantKey key,
        IDictionary<ShaderVariantKey, TShader> resolved,
        Func<ShaderVariantKey, TShader> resolveShader,
        Action<TShader, ShaderVariantKey> applySelection)
        where TShader : class
    {
        if (resolved.TryGetValue(key, out var cached))
        {
            if (cached is not null)
            {
                applySelection(cached, key);
            }

            return cached;
        }

        var result = resolveShader(key);
        if (result is not null)
        {
            applySelection(result, key);
        }

        resolved[key] = result;
        return result;
    }

    private ShaderWrapper ResolveShader(ShaderVariantKey key)
    {
        ShaderWrapper result = null;

        // 1. Try explicit variant asset
        if (_variantAssets.TryGetValue(key, out var variantId))
        {
            result = _shaderManager.GetShader(variantId);
        }

        // 2. Try base shader + technique selection
        if (result is null && key.ShaderBaseId != Guid.Empty)
        {
            result = _shaderManager.GetShader(key.ShaderBaseId);
        }

        if (result is null && _missingShaders.Add(key))
        {
            Logs.WriteWarning(
                $"ShaderVariantLibrary: no shader found for variant {key}.");
        }

        return result;
    }

    public void InvalidateAll()
    {
        _resolved.Clear();
        _techniqueNames.Clear();
    }

    // Technique helpers --------------------------------------------------

    private static Dictionary<string, string> BuildCanonicalAliasMap(Func<ShaderFeature, string> actualTechniqueResolver)
    {
        var aliases = new Dictionary<string, string>(
            CanonicalBaseFeatureSets.Length * CanonicalDrawPathFeatureSets.Length,
            StringComparer.OrdinalIgnoreCase);

        for (int baseIndex = 0; baseIndex < CanonicalBaseFeatureSets.Length; baseIndex++)
        {
            for (int drawPathIndex = 0; drawPathIndex < CanonicalDrawPathFeatureSets.Length; drawPathIndex++)
            {
                var features = CanonicalBaseFeatureSets[baseIndex] | CanonicalDrawPathFeatureSets[drawPathIndex];
                var canonicalTechnique = BuildTechniqueName(features);
                if (canonicalTechnique is null)
                {
                    continue;
                }

                aliases[canonicalTechnique] = actualTechniqueResolver(features);
            }
        }

        return aliases;
    }

    private static string ResolveLitForwardTechnique(ShaderFeature features)
    {
        bool textured = (features & ShaderFeature.BasColorTexture) != 0;
        bool vertexColor = (features & ShaderFeature.VertexColor) != 0;

        if (textured)
        {
            return vertexColor
                ? "LitForward_PixelLighting_Texture_VertexColor"
                : "LitForward_PixelLighting_Texture";
        }

        return vertexColor
            ? "LitForward_PixelLighting_VertexColor"
            : "LitForward_PixelLighting";
    }

    // A mesh with vertex colours takes the _VertexColor variant (ADR-0299): without it, the fallback would draw the mesh
    // with the technique that ignores the colours, silently.
    private static string ResolveLitPbrTechnique(ShaderFeature features)
        => ((features & ShaderFeature.AlphaTest) != 0 ? "LitPbr_AlphaTest" : "LitPbr")
           + ((features & ShaderFeature.VertexColor) != 0 ? "_VertexColor" : string.Empty);

    private static string ResolveUnlitTechnique(ShaderFeature features)
        => (features & ShaderFeature.BasColorTexture) != 0 ? "Unlit_Textured" : "Unlit_Colored";

    private void ApplyTechnique(ShaderWrapper shader, ShaderVariantKey key)
    {
        // A reload replaces the effect of the wrapper, and may add the technique a fallback stood in for: choose again then.
        if (_techniqueNames.TryGetValue(key, out var remembered) && ReferenceEquals(remembered.Effect, shader.Effect))
        {
            if (remembered.Name != null)
            {
                shader.SelectTechnique(remembered.Name);
            }

            return;
        }

        Guid shaderBaseId = key.ShaderBaseId;
        ShaderFeature features = key.Features;
        Span<ShaderFeature> fallbackCandidates = stackalloc ShaderFeature[4];
        int fallbackCandidateCount = BuildTechniqueFallbackCandidates(features, fallbackCandidates);

        for (int i = 0; i < fallbackCandidateCount; i++)
        {
            string candidate = BuildTechniqueName(fallbackCandidates[i]);
            if (candidate is null)
            {
                continue;
            }

            string techniqueName = candidate;
            if (_aliasMap.TryGetValue(shaderBaseId, out var aliases) &&
                aliases.TryGetValue(candidate, out var aliased))
            {
                techniqueName = aliased;
            }

            if (shader.HasTechnique(techniqueName))
            {
                shader.SelectTechnique(techniqueName);
                _techniqueNames[key] = (shader.Effect, techniqueName);
                return;
            }
        }

        _techniqueNames[key] = (shader.Effect, null);
        var requestedTechnique = BuildTechniqueName(features) ?? "<none>";
        Logs.WriteWarning(
            $"ShaderVariantLibrary: no compatible technique found for shader '{shaderBaseId}' and canonical technique '{requestedTechnique}'.");
    }

    private static int BuildTechniqueFallbackCandidates(ShaderFeature features, Span<ShaderFeature> destination)
    {
        int count = 0;
        ShaderFeature current = features & CanonicalTechniqueFeatureMask;
        AddTechniqueCandidate(destination, ref count, current);

        for (int i = 0; i < TechniqueFallbackFeatureOrder.Length; i++)
        {
            var optionalFeature = TechniqueFallbackFeatureOrder[i];
            if ((current & optionalFeature) == 0)
            {
                continue;
            }

            current &= ~optionalFeature;
            AddTechniqueCandidate(destination, ref count, current);
        }

        ShaderFeature texturedFallback = (current & ShaderFeature.BasColorTexture) != 0
            ? ShaderFeature.BasColorTexture
            : ShaderFeature.None;
        AddTechniqueCandidate(destination, ref count, texturedFallback);

        if (texturedFallback != ShaderFeature.None)
        {
            AddTechniqueCandidate(destination, ref count, ShaderFeature.None);
        }

        return count;
    }

    private static void AddTechniqueCandidate(Span<ShaderFeature> destination, ref int count, ShaderFeature candidate)
    {
        if (count > 0 && destination[count - 1] == candidate)
        {
            return;
        }

        destination[count++] = candidate;
    }

    /// <summary>
    /// Maps ShaderFeature flags to a canonical technique name (Phase 8 convention).
    /// NormalMap, Reflection, and other material-specialised features are intentionally
    /// excluded so they remain under explicit material control.
    /// </summary>
    public static string BuildTechniqueName(ShaderFeature features)
    {
        features &= CanonicalTechniqueFeatureMask;

        bool textured  = (features & ShaderFeature.BasColorTexture) != 0;
        bool alphaTest = (features & ShaderFeature.AlphaTest)     != 0;
        bool skinned   = (features & ShaderFeature.Skinned)       != 0;
        bool transparent = (features & ShaderFeature.Transparent) != 0;
        bool vertexColor = (features & ShaderFeature.VertexColor) != 0;

        string techniqueName;

        if (skinned)
        {
            techniqueName = textured ? "Skinned_Textured" : "Skinned";
        }
        else if (transparent)
        {
            techniqueName = textured ? "Transparent_Textured" : "Transparent";
        }
        else if (alphaTest)
        {
            techniqueName = textured ? "AlphaTest_Textured" : "AlphaTest";
        }
        else
        {
            techniqueName = textured ? "Opaque_Textured" : "Opaque";
        }

        if (vertexColor)
        {
            techniqueName += "_VertexColor";
        }

        return techniqueName;
    }
}
