using System.Text.RegularExpressions;

using CasaEngine.Framework.Rendering.Shaders;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// T1.3 of the PBR plan: Tonemap.fx is compiled, registered as a built-in and hot reloadable (ADR-0105). The checks read
/// the text of the shader, the content file and the catalog: the compiler itself is exercised by the build.
/// </summary>
public class TonemapShaderCoverageTests
{
    private static readonly Regex TechniqueRegex = new(
        @"technique\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\{",
        RegexOptions.Compiled);

    [Fact]
    public void TonemapShader_DeclaresBothOperatorTechniques()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in TechniqueRegex.Matches(ReadShader()))
        {
            names.Add(match.Groups["name"].Value);
        }

        Assert.Contains("Tonemap_Reinhard", names);
        Assert.Contains("Tonemap_AcesApprox", names);
    }

    [Fact]
    public void TonemapShader_DeclaresExposureAndTheSourceTexture()
    {
        string source = ReadShader();

        Assert.Contains($"float {ShaderParameterNames.Exposure}", source, StringComparison.Ordinal);
        Assert.Contains($"Texture2D {ShaderParameterNames.SceneTexture};", source, StringComparison.Ordinal);
        Assert.Contains($"Texture = <{ShaderParameterNames.SceneTexture}>", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TonemapShader_AppliesExposureBeforeTheOperatorAndEncodesTheOutput()
    {
        string source = ReadShader();

        Assert.Equal(2, Regex.Matches(source, @"\*\s*Exposure").Count);
        Assert.Contains("c / (1.0f + c)", source, StringComparison.Ordinal);
        Assert.Contains("(c * (2.51f * c + 0.03f)) / (c * (2.43f * c + 0.59f) + 0.14f)", source, StringComparison.Ordinal);
        Assert.Contains("pow(saturate(linearColor), 1.0f / 2.2f)", source, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(source, @"float4\(EncodeForDisplay\(c\), 1\.0f\)").Count);
    }

    [Fact]
    public void TonemapShader_IsPixelOnlySoSpriteBatchKeepsItsVertexShader()
    {
        string source = ReadShader();

        Assert.DoesNotContain("VertexShader", source, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(source, @"PixelShader\s*=\s*compile").Count);
    }

    [Fact]
    public void ContentPipeline_IncludesTonemapShader()
    {
        string mgcb = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CasaEngine", "Content", "Content.mgcb"));

        Assert.Contains("#begin Shaders/Tonemap.fx", mgcb, StringComparison.Ordinal);
        Assert.Contains("/build:Shaders/Tonemap.fx", mgcb, StringComparison.Ordinal);
    }

    [Fact]
    public void BuiltInShaderCatalog_RegistersTonemapShader()
    {
        Assert.True(BuiltInShaderCatalog.TryGetByContentName(BuiltInShaderCatalog.TonemapContentName, out var byName));
        Assert.Equal("Shaders/Tonemap.fx", byName.SourceRelativePath);

        Assert.True(BuiltInShaderCatalog.TryGetBySourceRelativePath("Shaders/Tonemap.fx", out var byPath));
        Assert.Equal(BuiltInShaderCatalog.TonemapContentName, byPath.ContentName);
    }

    [Fact]
    public void RenderPipeline_HoldsAndReloadsTheTonemapShader()
    {
        string source = File.ReadAllText(Path.Combine(
            FindRepositoryRoot(), "CasaEngine", "Framework", "Rendering", "RenderPipeline.cs"));
        string game = File.ReadAllText(Path.Combine(
            FindRepositoryRoot(), "CasaEngine", "Framework", "Application", "CasaEngineGame.cs"));

        Assert.Contains("ShaderWrapper _tonemapShader", source, StringComparison.Ordinal);
        Assert.Contains("case BuiltInShaderCatalog.TonemapContentName:", game, StringComparison.Ordinal);
        Assert.Contains("SetTonemapEffect(Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName))", game, StringComparison.Ordinal);
    }

    [Fact]
    public void TonemapShader_DeclaresTheColourAdjustmentUniformsWithNeutralDefaults()
    {
        string source = ReadShader();

        Assert.Contains($"float {ShaderParameterNames.ColorAdjustmentActive} = 0.0f;", source, StringComparison.Ordinal);
        Assert.Contains($"float3 {ShaderParameterNames.ColorOffset} = float3(0.0f, 0.0f, 0.0f);", source, StringComparison.Ordinal);
        Assert.Contains($"float {ShaderParameterNames.Brightness} = 1.0f;", source, StringComparison.Ordinal);
        Assert.Contains($"float {ShaderParameterNames.Contrast} = 1.0f;", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TonemapShader_AdjustDisplayColorAppliesOffsetThenBrightnessThenContrastThenSaturates()
    {
        string source = ReadShader();
        string body = ExtractFunctionBody(source, "float3 AdjustDisplayColor(float3 displayColor)");

        int offset = body.IndexOf("float3 c = displayColor + ColorOffset;", StringComparison.Ordinal);
        int brightness = body.IndexOf("c = c * Brightness;", StringComparison.Ordinal);
        int contrast = body.IndexOf("c = (c - 0.5f) * Contrast + 0.5f;", StringComparison.Ordinal);
        int saturate = body.IndexOf("return saturate(c);", StringComparison.Ordinal);

        Assert.True(offset >= 0, "the offset line is missing");
        Assert.True(brightness > offset, "the brightness line must follow the offset line");
        Assert.True(contrast > brightness, "the contrast line must follow the brightness line");
        Assert.True(saturate > contrast, "the result must be saturated after the contrast");
    }

    [Theory]
    [InlineData("float4 PS_Reinhard(PS_INPUT input) : COLOR0")]
    [InlineData("float4 PS_AcesApprox(PS_INPUT input) : COLOR0")]
    public void TonemapShader_EachPixelShaderGuardsTheAdjustmentJustBeforeItsUnchangedReturn(string signature)
    {
        string body = ExtractFunctionBody(ReadShader(), signature);

        const string guard = "if (ColorAdjustmentActive > 0.5f) { return float4(AdjustDisplayColor(EncodeForDisplay(c)), 1.0f); }";
        const string existingReturn = "return float4(EncodeForDisplay(c), 1.0f);";

        int guardIndex = body.IndexOf(guard, StringComparison.Ordinal);
        int returnIndex = body.IndexOf(existingReturn, StringComparison.Ordinal);

        Assert.True(guardIndex >= 0, "the guard is missing");
        Assert.True(returnIndex > guardIndex, "the existing return must stay after the guard");

        string between = body.Substring(guardIndex + guard.Length, returnIndex - guardIndex - guard.Length);
        Assert.True(string.IsNullOrWhiteSpace(between), "nothing must sit between the guard and the existing return");
    }

    private static string ExtractFunctionBody(string source, string signature)
    {
        int start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start >= 0, $"{signature} is missing");
        int open = source.IndexOf('{', start);
        int close = source.IndexOf("\n}", open, StringComparison.Ordinal);
        Assert.True(open >= 0 && close > open, $"the body of {signature} could not be read");
        return source.Substring(open, close - open);
    }

    private static string ReadShader()
    {
        return File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CasaEngine", "Content", "Shaders", "Tonemap.fx"));
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.Editor.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Unable to locate the repository root from the test output directory.");
    }
}
