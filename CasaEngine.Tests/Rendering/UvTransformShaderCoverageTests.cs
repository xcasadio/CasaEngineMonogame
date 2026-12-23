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
    [InlineData("LitForward.fx", 10, 6)]
    [InlineData("LitPbr.fx", 4, 6)]
    [InlineData("UnlitTexture.fx", 1, 1)]
    [InlineData("SceneDepth.fx", 1, 1)]
    [InlineData("ShadowDepth.fx", 1, 1)]
    public void EveryStaticMeshShader_TransformsEveryTextureCoordinateItOutputs_AndWrapsThemInEveryPixelShaderThatReadsThem(
        string shaderFileName, int expectedCalls, int expectedWrapCalls)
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

        // ADR-0325: the wrap constants come with the transform, and every pixel shader that reads the coordinates wraps them first.
        foreach (string name in new[] { "UvWrapRect", "UvWrapClamp" })
        {
            var wrapDeclarations = Regex.Matches(source, @"^\s*float4\s+" + name + @"\s*;", RegexOptions.Multiline);
            Assert.Single(wrapDeclarations);
            Assert.True(wrapDeclarations[0].Index < source.IndexOf(include, StringComparison.Ordinal), name);
        }

        Assert.Equal(expectedWrapCalls, Regex.Matches(source, @"\n\s*(\w+)\.TexCoord = ApplyUvWrap\(\1\.TexCoord\);").Count);
    }

    [Fact]
    public void TheInclude_AppliesTheScaleThenTheOffset_ThenWrapsOnlyWhenTheRectangleIsActive()
    {
        string source = LoadShaderSource("UvTransform.fxh");

        Assert.Contains("return texCoord * UvTransform.xy + UvTransform.zw;", source);
        Assert.Contains("float2 wrapped = UvWrapRect.xy + frac((texCoord - UvWrapRect.xy) / size) * size;", source);
        Assert.Contains("wrapped = clamp(wrapped, UvWrapClamp.xy, UvWrapClamp.zw);", source);
        Assert.Contains("return UvWrapRect.z > 0.0f ? wrapped : texCoord;", source);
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
