using System.Text.RegularExpressions;
using CasaEngine.Framework.Rendering.Shaders;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The camera occlusion dither in the engine mesh shaders (ADR-0394, P11): every shader that draws the colour or the scene depth
/// of a static or skinned mesh declares the constant before including CameraOcclusionDither.fxh, passes the clip position as a
/// varying, and calls the clip first in each of its scenery pixel shaders. The shadow shaders never read it (the shadow stays
/// whole). The pixels themselves are checked by <see cref="CameraOccluderDitherGpuTests"/>.
/// </summary>
public class CameraOcclusionDitherShaderCoverageTests
{
    private const string Include = "#include \"CameraOcclusionDither.fxh\"";
    private const string Clip = "ClipCameraOcclusion(";

    [Fact]
    public void ShaderParameterNames_CarryTheDitherConstant()
    {
        Assert.Equal("CameraOcclusionDither", ShaderParameterNames.CameraOcclusionDither);
    }

    [Theory]
    [InlineData("LitForward.fx")]
    [InlineData("LitPbr.fx")]
    [InlineData("skinEffect.fx")]
    [InlineData("UnlitTexture.fx")]
    [InlineData("SceneDepth.fx")]
    public void EveryMeshShader_DeclaresTheConstantOnceBeforeIncludingTheDitherFile(string shaderFileName)
    {
        string source = LoadShaderSource(shaderFileName);

        var declarations = Regex.Matches(source, @"^\s*float4\s+CameraOcclusionDither;", RegexOptions.Multiline);
        Assert.Single(declarations);
        Assert.Equal(1, CountOccurrences(source, Include));
        Assert.True(declarations[0].Index < source.IndexOf(Include, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("LitForward.fx", 12)]
    [InlineData("LitPbr.fx", 6)]
    public void EveryLitPixelShader_ClipsFirst(string shaderFileName, int pixelShaderCount)
    {
        string source = LoadShaderSource(shaderFileName);
        var pixelShaders = Regex.Matches(source, @"^float4 (PS\w+)\((VSOutput\w*) pin\) : SV_Target0$", RegexOptions.Multiline);

        Assert.Equal(pixelShaderCount, pixelShaders.Count);
        foreach (Match pixelShader in pixelShaders)
        {
            Assert.StartsWith(Clip + "pin.OcclusionClip);", ExtractFunctionBody(source, pixelShader.Value).TrimStart());
        }
    }

    [Theory]
    [InlineData("UnlitTexture.fx", "float4 PS_Textured(")]
    [InlineData("UnlitTexture.fx", "float4 PS_Colored(")]
    [InlineData("UnlitTexture.fx", "float4 PS_EffectTextured(")]
    [InlineData("UnlitTexture.fx", "float4 PS_EffectColored(")]
    [InlineData("SceneDepth.fx", "float4 PS_Solid(")]
    [InlineData("SceneDepth.fx", "float4 PS_Textured(")]
    [InlineData("skinEffect.fx", "float4 PixelShaderRiggedModelDraw(")]
    [InlineData("skinEffect.fx", "float4 PixelShaderRiggedModelDrawPbr(")]
    [InlineData("skinEffect.fx", "float4 PixelShaderRiggedModelDrawUnlit(")]
    [InlineData("skinEffect.fx", "float4 PixelShaderRiggedModelSceneDepth(")]
    public void EveryOtherScenePixelShader_ClipsFirst(string shaderFileName, string signature)
    {
        string body = ExtractFunctionBody(LoadShaderSource(shaderFileName), signature);

        Assert.StartsWith(Clip + "input.OcclusionClip);", body.TrimStart());
    }

    [Fact]
    public void TheCommonVertexOutputs_PassTheClipPosition()
    {
        string structures = LoadShaderSource("Structures.fxh");
        foreach (string structure in new[] { "VSOutput", "VSOutputTx", "VSOutputPixelLighting", "VSOutputPixelLightingTx", "VSOutputPixelLightingTxTan" })
        {
            Assert.Contains("float4 OcclusionClip : TEXCOORD", ExtractFunctionBody(structures, "struct " + structure + "\n"));
        }

        string lighting = LoadShaderSource("Lighting.fxh");
        Assert.Equal(2, CountOccurrences(lighting, "    vout.OcclusionClip = cout.Pos_ps; \\"));

        // The tangent vertex shaders do not use the macros: they set it themselves.
        Assert.Equal(2, CountOccurrences(LoadShaderSource("LitForward.fx"), "    vout.OcclusionClip = cout.Pos_ps;"));
        Assert.Equal(2, CountOccurrences(LoadShaderSource("LitPbr.fx"), "    vout.OcclusionClip = cout.Pos_ps;"));
    }

    [Fact]
    public void TheSkinnedVertexShaders_PassTheWarpedClipPosition()
    {
        string source = LoadShaderSource("skinEffect.fx");
        foreach (string vertexShader in new[] { "VsOutputSkinnedQuad VertexShaderRiggedModelDraw(", "VsOutputSkinnedQuad VertexShaderRiggedModelDrawDualQuaternion(" })
        {
            string body = ExtractFunctionBody(source, vertexShader);
            Assert.True(body.IndexOf("output.Position = ApplyDepthWarpToClip(", StringComparison.Ordinal)
                < body.IndexOf("output.OcclusionClip = output.Position;", StringComparison.Ordinal), vertexShader);
        }

        foreach (string vertexShader in new[] { "VsSceneDepthOutput VertexShaderRiggedModelSceneDepth(", "VsSceneDepthOutput VertexShaderRiggedModelSceneDepthDualQuaternion(" })
        {
            Assert.Contains("output.OcclusionClip = clipPosition;", ExtractFunctionBody(source, vertexShader));
        }
    }

    [Theory]
    [InlineData("ShadowDepth.fx")]
    public void TheShadowShader_NeverReadsTheDither(string shaderFileName)
    {
        string source = LoadShaderSource(shaderFileName);

        Assert.DoesNotContain("CameraOcclusion", source);
        Assert.DoesNotContain("CameraOcclusion", ExtractFunctionBody(LoadShaderSource("skinEffect.fx"), "float4 PixelShaderRiggedModelShadowDepth("));
    }

    private static string ExtractFunctionBody(string source, string signaturePrefix)
    {
        int signature = source.IndexOf(signaturePrefix, StringComparison.Ordinal);
        Assert.True(signature >= 0, $"{signaturePrefix} not found.");

        int open = source.IndexOf('{', signature);
        int depth = 0;
        for (int index = open; index < source.Length; index++)
        {
            if (source[index] == '{')
            {
                depth++;
            }
            else if (source[index] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return source[(open + 1)..index];
                }
            }
        }

        throw new InvalidOperationException($"Unbalanced braces after {signaturePrefix}.");
    }

    private static int CountOccurrences(string source, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static string LoadShaderSource(string shaderFileName)
    {
        string shaderPath = Path.Combine(FindRepositoryRoot(), "CasaEngine", "Content", "Shaders", shaderFileName);
        return File.ReadAllText(shaderPath).Replace("\r\n", "\n");
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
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
