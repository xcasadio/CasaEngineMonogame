using System.IO;

namespace CasaEngine.Framework.Rendering.Shaders;

public readonly record struct BuiltInShaderDescriptor(string SourceRelativePath, string ContentName);

public static class BuiltInShaderCatalog
{
    public const string LitForwardContentName = EffectiveShaderResolver.LitForwardContentName;
    public const string UnlitTextureContentName = EffectiveShaderResolver.UnlitTextureContentName;
    public const string LitPbrContentName = EffectiveShaderResolver.LitPbrContentName;
    public const string SkinEffectContentName = EffectiveShaderResolver.LinearBlendSkinnedEffectContentName;
    public const string ShadowDepthContentName = "Shaders\\ShadowDepth";
    public const string SkyCubemapContentName = "Shaders\\SkyCubemap";
    public const string SpriteBatchContentName = "Shaders\\SpriteBatch";
    public const string DebugPrimitiveColorContentName = "Shaders\\DebugPrimitiveColor";
    public const string TonemapContentName = "Shaders\\Tonemap";
    public const string BloomContentName = "Shaders\\Bloom";
    public const string FxaaContentName = "Shaders\\Fxaa";
    public const string SceneDepthContentName = "Shaders\\SceneDepth";
    public const string SsaoContentName = "Shaders\\Ssao";
    public const string IblConvolutionContentName = "Shaders\\IblConvolution";
    public const string CaptureCoverageContentName = "Shaders\\CaptureCoverage";
    /// <summary>The effect of the debug views (ADR-0509). Absent from <see cref="RuntimeShaders"/> while nothing rebinds it on a
    /// source change.</summary>
    public const string DebugViewContentName = "Shaders\\DebugView";
    /// <summary>Content name of the unlit textured vertex-colour effect. Deliberately absent from <see cref="RuntimeShaders"/>:
    /// that list drives the editor shader-source watcher, and no consumer implements a live rebind for this effect yet,
    /// so watching it would only report a reload that never happened (same choice as Shaders\DebugSolidColor).</summary>
    public const string TexturedPrimitiveContentName = "Shaders\\TexturedPrimitive";

    /// <summary>
    /// Content name of the effect that draws a screen transition through a mask (ADR-0343): technique
    /// <see cref="ScreenTransitionMaskSpriteTechnique"/> for <c>SpriteRendererComponent</c>, technique
    /// <see cref="ScreenTransitionMaskSpriteBatchTechnique"/> (a pixel shader only) for a <c>SpriteBatch</c>. Absent from
    /// <see cref="RuntimeShaders"/> for the same reason as <see cref="TexturedPrimitiveContentName"/>.
    /// </summary>
    public const string ScreenTransitionMaskContentName = "Shaders\\ScreenTransitionMask";

    /// <summary>The technique of <see cref="ScreenTransitionMaskContentName"/> that draws a quad of the sprite renderer.</summary>
    public const string ScreenTransitionMaskSpriteTechnique = "Sprite";

    /// <summary>The technique of <see cref="ScreenTransitionMaskContentName"/> that a <c>SpriteBatch</c> draws with.</summary>
    public const string ScreenTransitionMaskSpriteBatchTechnique = "SpriteBatch";

    private static readonly BuiltInShaderDescriptor[] RuntimeShaderDescriptors =
    [
        new("Shaders/LitForward.fx", LitForwardContentName),
        new("Shaders/UnlitTexture.fx", UnlitTextureContentName),
        new("Shaders/LitPbr.fx", LitPbrContentName),
        new("Shaders/skinEffect.fx", SkinEffectContentName),
        new("Shaders/ShadowDepth.fx", ShadowDepthContentName),
        new("Shaders/SkyCubemap.fx", SkyCubemapContentName),
        new("Shaders/SpriteBatch.fx", SpriteBatchContentName),
        new("Shaders/DebugPrimitiveColor.fx", DebugPrimitiveColorContentName),
        new("Shaders/Tonemap.fx", TonemapContentName),
        new("Shaders/Bloom.fx", BloomContentName),
        new("Shaders/Fxaa.fx", FxaaContentName),
        new("Shaders/SceneDepth.fx", SceneDepthContentName),
        new("Shaders/Ssao.fx", SsaoContentName),
        new("Shaders/IblConvolution.fx", IblConvolutionContentName),
        new("Shaders/CaptureCoverage.fx", CaptureCoverageContentName),
    ];

    private static readonly Dictionary<string, BuiltInShaderDescriptor> DescriptorsByContentName = BuildDescriptorsByContentName();
    private static readonly Dictionary<string, BuiltInShaderDescriptor> DescriptorsBySourceRelativePath = BuildDescriptorsBySourceRelativePath();

    public static IReadOnlyList<BuiltInShaderDescriptor> RuntimeShaders => RuntimeShaderDescriptors;

    public static string NormalizeContentName(string contentName)
        => contentName.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);

    public static string NormalizeSourceRelativePath(string sourceRelativePath)
        => sourceRelativePath.Replace(Path.DirectorySeparatorChar, '/').Replace(Path.AltDirectorySeparatorChar, '/');

    public static bool TryGetByContentName(string contentName, out BuiltInShaderDescriptor descriptor)
    {
        if (string.IsNullOrWhiteSpace(contentName))
        {
            descriptor = default;
            return false;
        }

        return DescriptorsByContentName.TryGetValue(NormalizeContentName(contentName), out descriptor);
    }

    public static bool TryGetBySourceRelativePath(string sourceRelativePath, out BuiltInShaderDescriptor descriptor)
    {
        if (string.IsNullOrWhiteSpace(sourceRelativePath))
        {
            descriptor = default;
            return false;
        }

        return DescriptorsBySourceRelativePath.TryGetValue(NormalizeSourceRelativePath(sourceRelativePath), out descriptor);
    }

    private static Dictionary<string, BuiltInShaderDescriptor> BuildDescriptorsByContentName()
    {
        var descriptors = new Dictionary<string, BuiltInShaderDescriptor>(RuntimeShaderDescriptors.Length, StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < RuntimeShaderDescriptors.Length; index++)
        {
            var descriptor = RuntimeShaderDescriptors[index];
            descriptors[NormalizeContentName(descriptor.ContentName)] = descriptor;
        }

        return descriptors;
    }

    private static Dictionary<string, BuiltInShaderDescriptor> BuildDescriptorsBySourceRelativePath()
    {
        var descriptors = new Dictionary<string, BuiltInShaderDescriptor>(RuntimeShaderDescriptors.Length, StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < RuntimeShaderDescriptors.Length; index++)
        {
            var descriptor = RuntimeShaderDescriptors[index];
            descriptors[NormalizeSourceRelativePath(descriptor.SourceRelativePath)] = descriptor;
        }

        return descriptors;
    }
}
