using System.Text.RegularExpressions;

using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The fog of the lit shaders (ADR-0321): every shader that applies it declares the same constants in its constant buffer
/// before including Fog.fxh, ends each colour technique with ApplyFog, and receives the constants from
/// <see cref="EnvironmentShaderBinder"/> (the text checks here, the binding on the compiled effects below).
/// </summary>
public class FogShaderCoverageTests
{
    [Fact]
    public void ShaderParameterNames_CarryTheFogConstants()
    {
        Assert.Equal("FogMode", ShaderParameterNames.FogMode);
        Assert.Equal("FogColor", ShaderParameterNames.FogColor);
        Assert.Equal("FogDistanceParameters", ShaderParameterNames.FogDistanceParameters);
        Assert.Equal("FogHeightParameters", ShaderParameterNames.FogHeightParameters);
    }

    [Theory]
    [InlineData("LitForward.fx")]
    [InlineData("LitPbr.fx")]
    [InlineData("skinEffect.fx")]
    public void EveryFogShader_DeclaresTheFogConstantsBeforeIncludingTheFogFile(string shaderFileName)
    {
        string source = LoadShaderSource(shaderFileName);
        string constants = ConstantsBlock(source);

        foreach (string declaration in new[]
        {
            "float FogMode;",
            "float3 FogColor;",
            "float4 FogDistanceParameters;",
            "float4 FogHeightParameters;",
        })
        {
            Assert.Equal(1, CountOccurrences(constants, declaration));
        }

        int include = source.IndexOf("#include \"Fog.fxh\"", StringComparison.Ordinal);
        Assert.True(include > source.IndexOf("END_CONSTANTS", StringComparison.Ordinal), $"{shaderFileName} must include Fog.fxh after its constants.");
        Assert.Equal(1, CountOccurrences(source, "#include \"Fog.fxh\""));

        // The fog reads the eye position, declared by the shader.
        Assert.True(Regex.IsMatch(constants, @"^\s*float3\s+EyePosition\b", RegexOptions.Multiline), $"{shaderFileName} does not declare EyePosition.");
    }

    [Fact]
    public void UnlitTexture_DeclaresTheFogConstantsBeforeIncludingTheFogFileAndFogsBothTechniques()
    {
        // UnlitTexture declares plain globals (no constant buffer macros): the constants and EyePosition come before the include.
        string source = LoadShaderSource("UnlitTexture.fx");

        foreach (string declaration in new[]
        {
            @"^float3\s+EyePosition;",
            @"^float\s+FogMode;",
            @"^float3\s+FogColor;",
            @"^float4\s+FogDistanceParameters;",
            @"^float4\s+FogHeightParameters;",
        })
        {
            Assert.Equal(1, Regex.Matches(source, declaration, RegexOptions.Multiline).Count);
            Assert.True(Regex.Match(source, declaration, RegexOptions.Multiline).Index < source.IndexOf("#include \"Fog.fxh\"", StringComparison.Ordinal));
        }

        Assert.Equal(1, CountOccurrences(source, "#include \"Fog.fxh\""));
        Assert.Contains("float3 PositionWS : TEXCOORD1;", source);
        // The fog reads the world position the vertex shader outputs: the one the depth warp has moved (ADR-0322, no warp: the world position).
        Assert.Contains("float3 positionWS = mul(float4(input.Position, 1.0f), World).xyz;", source);
        Assert.Contains("output.PositionWS = positionWS + float3(0.0f, warpDeltaY, 0.0f);", source);
        Assert.Equal(3, CountOccurrences(source, "ApplyFog("));

        // The opaque meshes of an effect are fogged as the scenery, the blended ones are not (ADR-0568).
        Assert.Contains("return float4(ApplyFog(rgb, input.PositionWS, 1.0f), 1.0f);", ExtractFunctionBody(source, "float4 ShadeOpaqueEffect("));

        foreach (string pixelShader in new[] { "PS_Textured", "PS_Colored" })
        {
            string body = ExtractFunctionBody(source, "float4 " + pixelShader + "(");
            Assert.Equal(1, CountOccurrences(body, "ApplyFog("));
            Assert.Contains("color.rgb = ApplyFog(color.rgb, input.PositionWS, 1.0f);", body);

            // After the alpha test (a clipped pixel needs no fog) and just before the return.
            Assert.True(body.IndexOf("ApplyAlphaTest(", StringComparison.Ordinal) < body.IndexOf("ApplyFog(", StringComparison.Ordinal));
            Assert.True(body.IndexOf("ApplyFog(", StringComparison.Ordinal) < body.LastIndexOf("return color;", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void FogInclude_IsAnEarlyReturnWhenOffAndReadsOnlyTheDeclaredConstants()
    {
        string source = LoadShaderSource("Fog.fxh");

        Assert.Contains("float3 ApplyFog(float3 color, float3 positionWS, float fogColorScale)", source);

        string body = ExtractFunctionBody(source, "float3 ApplyFog(");
        Assert.Contains("if (FogMode < 0.5f)", body);
        Assert.Contains("return color;", body);
        Assert.Contains("lerp(color, FogColor * fogColorScale, ComputeFogFactor(positionWS))", body);

        // The file declares no constant of its own: the including effect does (no hidden slot).
        Assert.DoesNotContain("BEGIN_CONSTANTS", source);
        Assert.False(Regex.IsMatch(source, @"^\s*(float\w*)\s+Fog\w+\s*;", RegexOptions.Multiline), "Fog.fxh must not declare constants.");
    }

    [Fact]
    public void LitPbr_AppliesTheFogLastWithTheDiffuseOpacity()
    {
        string source = LoadShaderSource("LitPbr.fx");
        string shade = ExtractFunctionBody(source, "float4 ShadePbr(");

        Assert.Equal(1, CountOccurrences(source, "ApplyFog("));
        Assert.Contains("color = ApplyFog(color, positionWS, diffuseOpacity);", shade);

        // After the material ambient (the last term added) and just before the return.
        int ambient = shade.IndexOf("color += materialAmbient;", StringComparison.Ordinal);
        int fog = shade.IndexOf("ApplyFog(", StringComparison.Ordinal);
        int result = shade.IndexOf("return float4(color, baseColor.a);", StringComparison.Ordinal);
        Assert.True(ambient >= 0 && ambient < fog && fog < result);
    }

    [Theory]
    [InlineData("PSBasicPixelLighting")]
    [InlineData("PSBasicPixelLightingTx")]
    [InlineData("PSBasicPixelLightingOneLight")]
    [InlineData("PSBasicPixelLightingTxOneLight")]
    [InlineData("PSBasicPixelLightingTxNorm")]
    [InlineData("PSBasicPixelLightingReflection")]
    [InlineData("PSBasicPixelLightingTxReflection")]
    [InlineData("PSBasicPixelLightingTxNormReflection")]
    public void LitForward_EveryPixelLightingShaderEndsWithTheFog(string pixelShader)
    {
        string body = ExtractFunctionBody(LoadShaderSource("LitForward.fx"), "float4 " + pixelShader + "(");

        Assert.Equal(1, CountOccurrences(body, "ApplyFog("));
        Assert.Contains("color.rgb = ApplyFog(color.rgb, pin.PositionWS.xyz, 1.0f);", body);
        Assert.True(body.IndexOf("ApplyFog(", StringComparison.Ordinal) < body.LastIndexOf("return color;", StringComparison.Ordinal));
    }

    [Fact]
    public void LitForward_VertexLitAndFlatPixelShadersAreLeftOutOfTheFog()
    {
        // D7: the vertex-lit techniques, which no code reaches, and the unlit flat colours do not receive the fog.
        string source = LoadShaderSource("LitForward.fx");

        Assert.Equal(8, CountOccurrences(source, "ApplyFog("));
        foreach (string name in new[] { "PSBasic", "PSBasicTx", "PSBasicVertexLighting", "PSBasicVertexLightingTx" })
        {
            Assert.DoesNotContain("ApplyFog(", ExtractFunctionBody(source, "float4 " + name + "("));
        }
    }

    [Theory]
    [InlineData("PixelShaderRiggedModelDraw", "color.rgb = ApplyFog(color.rgb, input.Position3D, 1.0f);", "color.rgb *= color.a;")]
    [InlineData("PixelShaderRiggedModelDrawPbr", "color = ApplyFog(color, input.Position3D, 1.0f);", "color *= coverage;")]
    [InlineData("PixelShaderRiggedModelDrawUnlit", "color = ApplyFog(color, input.Position3D, 1.0f);", "color *= coverage;")]
    public void SkinEffect_BlendsTheFogBeforeThePremultiplication(string pixelShader, string fogLine, string premultiplyLine)
    {
        string body = ExtractFunctionBody(LoadShaderSource("skinEffect.fx"), "float4 " + pixelShader + "(");

        Assert.Equal(1, CountOccurrences(body, "ApplyFog("));
        int fog = body.IndexOf(fogLine, StringComparison.Ordinal);
        int premultiply = body.IndexOf(premultiplyLine, StringComparison.Ordinal);
        Assert.True(fog >= 0 && premultiply > fog, $"{pixelShader}: the fog must come before the premultiplication.");
    }

    private static string ConstantsBlock(string source)
    {
        int begin = source.IndexOf("BEGIN_CONSTANTS", StringComparison.Ordinal);
        int end = source.IndexOf("END_CONSTANTS", StringComparison.Ordinal);
        Assert.True(begin >= 0 && end > begin, "BEGIN_CONSTANTS / END_CONSTANTS not found.");
        return source[begin..end];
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

/// <summary>
/// The fog constants on the compiled effects (ADR-0321): each of the three shaders keeps them and receives them from
/// <see cref="EnvironmentShaderBinder.Bind"/>, and the mode goes back to 0 for a view without fog. Skipped where no device can be
/// created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class FogShaderBindingGpuTests
{
    [GpuTheory]
    [InlineData(BuiltInShaderCatalog.LitForwardContentName)]
    [InlineData(BuiltInShaderCatalog.LitPbrContentName)]
    [InlineData(BuiltInShaderCatalog.SkinEffectContentName)]
    [InlineData(BuiltInShaderCatalog.UnlitTextureContentName)]
    public void EnvironmentBinding_WritesTheFogConstantsOfTheResolvedEnvironment(string contentName)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(contentName);
            var shader = new ShaderWrapper(effect);

            Assert.NotNull(effect.Parameters[ShaderParameterNames.EyePosition]);
            Assert.NotNull(effect.Parameters[ShaderParameterNames.FogMode]);
            Assert.NotNull(effect.Parameters[ShaderParameterNames.FogColor]);
            Assert.NotNull(effect.Parameters[ShaderParameterNames.FogDistanceParameters]);
            Assert.NotNull(effect.Parameters[ShaderParameterNames.FogHeightParameters]);

            var environment = new ResolvedEnvironmentSettings
            {
                FogMode = FogMode.Exponential,
                FogColor = new Vector3(0.5f, 0.25f, 0.125f),
                FogStart = 4.0f,
                FogEnd = 40.0f,
                FogDensity = 0.05f,
                FogHeightFalloffEnabled = true,
                FogHeight = 3.0f,
                FogHeightFalloff = 0.2f,
                FogMaxOpacity = 0.75f,
                LinearColorActive = false,
            };

            EnvironmentShaderBinder.Bind(shader, in environment);

            Assert.Equal(2.0f, effect.Parameters[ShaderParameterNames.FogMode].GetValueSingle());
            Assert.Equal(new Vector3(0.5f, 0.25f, 0.125f), effect.Parameters[ShaderParameterNames.FogColor].GetValueVector3());
            Assert.Equal(new Vector4(4.0f, 40.0f, 0.05f, 0.75f), effect.Parameters[ShaderParameterNames.FogDistanceParameters].GetValueVector4());
            Assert.Equal(new Vector4(1.0f, 3.0f, 0.2f, 0.0f), effect.Parameters[ShaderParameterNames.FogHeightParameters].GetValueVector4());

            // A view without fog: the mode goes back to 0, which is all the shader reads.
            var off = new ResolvedEnvironmentSettings();
            EnvironmentShaderBinder.Bind(shader, in off);
            Assert.Equal(0.0f, effect.Parameters[ShaderParameterNames.FogMode].GetValueSingle());
        });
    }

    [GpuTheory]
    [InlineData(BuiltInShaderCatalog.LitForwardContentName)]
    [InlineData(BuiltInShaderCatalog.LitPbrContentName)]
    [InlineData(BuiltInShaderCatalog.SkinEffectContentName)]
    [InlineData(BuiltInShaderCatalog.UnlitTextureContentName)]
    public void EnvironmentBinding_DecodesTheFogColourWhenTheViewIsLinear(string contentName)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(contentName);
            var shader = new ShaderWrapper(effect);
            var environment = new ResolvedEnvironmentSettings
            {
                FogMode = FogMode.Linear,
                FogColor = new Vector3(0.5f, 0.5f, 0.5f),
                LinearColorActive = true,
            };

            EnvironmentShaderBinder.Bind(shader, in environment);

            Assert.Equal(environment.EffectiveFogColor, effect.Parameters[ShaderParameterNames.FogColor].GetValueVector3());
            Assert.True(effect.Parameters[ShaderParameterNames.FogColor].GetValueVector3().X < 0.5f);
        });
    }
}
