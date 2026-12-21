using System.Text.RegularExpressions;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The material texture coordinate transform in the static mesh shaders (ADR-0324): each effect declares <c>UvTransform</c>
/// before including UvTransform.fxh and no vertex shader passes its texture coordinates through untransformed (the text checks
/// here; the binding on the compiled effects is in <see cref="SceneDepthPrepassGpuTests"/>).
/// </summary>
public class UvTransformShaderCoverageTests
{
    [Theory]
    [InlineData("LitForward.fx", 10)]
    [InlineData("LitPbr.fx", 4)]
    [InlineData("UnlitTexture.fx", 1)]
    [InlineData("SceneDepth.fx", 1)]
    [InlineData("ShadowDepth.fx", 1)]
    public void EveryStaticMeshShader_TransformsEveryTextureCoordinateItOutputs(string shaderFileName, int expectedCalls)
    {
        string source = LoadShaderSource(shaderFileName);

        var declarations = Regex.Matches(source, @"^\s*float4\s+UvTransform\b", RegexOptions.Multiline);
        Assert.Single(declarations);

        const string include = "#include \"UvTransform.fxh\"";
        Assert.Equal(1, Regex.Matches(source, Regex.Escape(include)).Count);
        Assert.True(declarations[0].Index < source.IndexOf(include, StringComparison.Ordinal),
            $"{shaderFileName} must declare UvTransform before including UvTransform.fxh.");

        Assert.Equal(expectedCalls, Regex.Matches(source, @"\.TexCoord\s*=\s*ApplyUvTransform\(\w+\.TexCoord\);").Count);
        Assert.Empty(Regex.Matches(source, @"\.TexCoord\s*=\s*\w+\.TexCoord\s*;"));
    }

    [Fact]
    public void TheInclude_AppliesTheScaleThenTheOffset()
    {
        string source = LoadShaderSource("UvTransform.fxh");

        Assert.Contains("return texCoord * UvTransform.xy + UvTransform.zw;", source);
    }

    private static string LoadShaderSource(string shaderFileName)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.Editor.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "CasaEngine", "Content", "Shaders", shaderFileName)).Replace("\r\n", "\n");
    }
}
