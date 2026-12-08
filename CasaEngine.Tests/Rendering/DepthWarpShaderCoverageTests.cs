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
/// The depth warp in the colour passes (ADR-0289): every effect that draws geometry declares the three warp constants before
/// including DepthWarp.fxh and shifts both its clip position and the world position it shades (the text checks here, the
/// binding on the compiled effects below).
/// </summary>
public class DepthWarpShaderCoverageTests
{
    private static readonly string[] WarpConstants =
    {
        "float4 WarpEyeStrength;",
        "float4 WarpForwardPivot;",
        "float4 WarpViewProjRowY;",
    };

    [Fact]
    public void ShaderParameterNames_CarryTheWarpConstants()
    {
        Assert.Equal("WarpEyeStrength", ShaderParameterNames.WarpEyeStrength);
        Assert.Equal("WarpForwardPivot", ShaderParameterNames.WarpForwardPivot);
        Assert.Equal("WarpViewProjRowY", ShaderParameterNames.WarpViewProjRowY);
    }

    [Theory]
    [InlineData("LitForward.fx")]
    [InlineData("LitPbr.fx")]
    [InlineData("skinEffect.fx")]
    public void EveryColourShader_DeclaresTheWarpConstantsBeforeIncludingTheWarpFile(string shaderFileName)
    {
        string source = LoadShaderSource(shaderFileName);
        string constants = ConstantsBlock(source);

        foreach (string declaration in WarpConstants)
        {
            Assert.Equal(1, CountOccurrences(constants, declaration));
        }

        Assert.Equal(1, CountOccurrences(source, "#include \"DepthWarp.fxh\""));
        int include = source.IndexOf("#include \"DepthWarp.fxh\"", StringComparison.Ordinal);
        Assert.True(include > source.IndexOf("END_CONSTANTS", StringComparison.Ordinal), $"{shaderFileName} must include DepthWarp.fxh after its constants.");

        // Lighting.fxh calls the warp helpers: the include comes first.
        Assert.True(include < source.IndexOf("#include \"Lighting.fxh\"", StringComparison.Ordinal));
    }

    [Fact]
    public void UnlitTexture_DeclaresTheWarpConstantsAndWarpsBothTheClipAndTheWorldPosition()
    {
        string source = LoadShaderSource("UnlitTexture.fx");

        // UnlitTexture declares plain globals (no constant buffer macros): the constants come before the include.
        foreach (string name in new[] { "WarpEyeStrength", "WarpForwardPivot", "WarpViewProjRowY" })
        {
            var matches = Regex.Matches(source, @"^float4\s+" + name + ";", RegexOptions.Multiline);
            Assert.Single(matches);
            Assert.True(matches[0].Index < source.IndexOf("#include \"DepthWarp.fxh\"", StringComparison.Ordinal), name);
        }

        Assert.Equal(1, CountOccurrences(source, "#include \"DepthWarp.fxh\""));

        string vertexShader = ExtractFunctionBody(source, "VS_OUTPUT VS_Main(");
        Assert.Contains("float warpDeltaY = ComputeDepthWarpDeltaY(positionWS);", vertexShader);
        Assert.Contains("output.Position = ApplyDepthWarpToClip(mul(float4(input.Position, 1.0f), WorldViewProj), warpDeltaY);", vertexShader);
        Assert.Contains("output.PositionWS = positionWS + float3(0.0f, warpDeltaY, 0.0f);", vertexShader);
    }

    [Theory]
    [InlineData("ComputeCommonVSOutput(")]
    [InlineData("ComputeCommonVSOutputWithLighting(")]
    [InlineData("ComputeCommonVSOutputPixelLighting(")]
    public void LightingInclude_WarpsTheClipPositionOfEveryCommonVertexOutput(string function)
    {
        string source = LoadShaderSource("Lighting.fxh");
        int signature = source.IndexOf(function, StringComparison.Ordinal);
        string body = ExtractFunctionBody(source[signature..], function);

        Assert.Equal(1, CountOccurrences(body, "ApplyDepthWarpToClip(mul(position, WorldViewProj), warpDeltaY)"));
        Assert.DoesNotContain("= mul(position, WorldViewProj);", body);
    }

    [Fact]
    public void LightingInclude_ShadesTheWarpedWorldPosition()
    {
        string source = LoadShaderSource("Lighting.fxh");

        string pixelLighting = ExtractFunctionBody(source, "ComputeCommonVSOutputPixelLighting(");
        Assert.Contains("vout.Pos_ws = positionWS + float3(0.0f, warpDeltaY, 0.0f);", pixelLighting);

        string vertexLighting = ExtractFunctionBody(source, "ComputeCommonVSOutputWithLighting(");
        Assert.True(vertexLighting.IndexOf("pos_ws.y += warpDeltaY;", StringComparison.Ordinal)
            < vertexLighting.IndexOf("ComputeLightsNoShadows(", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("VertexShaderRiggedModelDraw(")]
    [InlineData("VertexShaderRiggedModelDrawDualQuaternion(")]
    public void SkinEffect_WarpsTheClipAndTheWorldPositionOfTheColourVertexShaders(string vertexShader)
    {
        string body = ExtractFunctionBody(LoadShaderSource("skinEffect.fx"), "VsOutputSkinnedQuad " + vertexShader);

        Assert.Contains("float warpDeltaY = ComputeDepthWarpDeltaY(worldPos.xyz);", body);
        Assert.Contains("output.Position3D = worldPos.xyz + float3(0.0f, warpDeltaY, 0.0f);", body);
        Assert.Contains("output.Position = ApplyDepthWarpToClip(mul(pos, WorldViewProj), warpDeltaY);", body);
    }

    [Theory]
    [InlineData("SceneDepth.fx")]
    [InlineData("ShadowDepth.fx")]
    public void DepthAndShadowShaders_DeclareTheWarpConstantsAndTheWorldMatrixBeforeIncludingTheWarpFile(string shaderFileName)
    {
        string source = LoadShaderSource(shaderFileName);

        foreach (string declaration in WarpConstants)
        {
            Assert.Equal(1, CountOccurrences(source, declaration));
        }

        Assert.Equal(1, CountOccurrences(source, "float4x4 World;"));
        Assert.Equal(1, CountOccurrences(source, "#include \"DepthWarp.fxh\""));
        Assert.True(source.IndexOf("#include \"DepthWarp.fxh\"", StringComparison.Ordinal) > source.IndexOf("float4 WarpViewProjRowY;", StringComparison.Ordinal));

        // The vertex shader corrects the clip position by the warp of the world position, and the depth it writes comes from the
        // corrected clip position (the view depth of the scene depth, the depth of the light for the shadow map).
        string body = ExtractFunctionBody(source, "VS_OUTPUT VS_Main(");
        Assert.Contains("ApplyDepthWarpToClip(", body);
        Assert.Contains("mul(float4(input.Position, 1.0f), WorldViewProj)", body);
        Assert.Contains("ComputeDepthWarpDeltaY(mul(float4(input.Position, 1.0f), World).xyz)", body);
        Assert.True(body.IndexOf("ApplyDepthWarpToClip(", StringComparison.Ordinal)
            < body.IndexOf(shaderFileName == "SceneDepth.fx" ? "clipPosition.w" : "EncodeShadowDepth(clipPosition)", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("VertexShaderRiggedModelShadowDepth(", "VsShadowDepthOutput ")]
    [InlineData("VertexShaderRiggedModelShadowDepthDualQuaternion(", "VsShadowDepthOutput ")]
    [InlineData("VertexShaderRiggedModelSceneDepth(", "VsSceneDepthOutput ")]
    [InlineData("VertexShaderRiggedModelSceneDepthDualQuaternion(", "VsSceneDepthOutput ")]
    public void SkinEffect_WarpsTheClipPositionOfTheShadowAndSceneDepthVertexShaders(string vertexShader, string returnType)
    {
        string body = ExtractFunctionBody(LoadShaderSource("skinEffect.fx"), returnType + vertexShader);

        Assert.Contains("ApplyDepthWarpToClip(mul(pos, WorldViewProj), ComputeDepthWarpDeltaY(mul(pos, World).xyz))", body);

        // The depth written (shadow depth or view depth) comes from the corrected clip position.
        int clip = body.IndexOf("float4 clipPosition = ApplyDepthWarpToClip(", StringComparison.Ordinal);
        Assert.True(clip >= 0 && clip < body.IndexOf("output.Position = clipPosition;", StringComparison.Ordinal));
        Assert.Contains(returnType.Contains("Shadow") ? "EncodeShadowDepth(clipPosition)" : "output.ViewDepth = clipPosition.w;", body);
    }

    [Fact]
    public void WarpInclude_ReadsOnlyTheDeclaredConstantsAndIsTheIdentityAtZeroStrength()
    {
        string source = LoadShaderSource("DepthWarp.fxh");

        Assert.DoesNotContain("BEGIN_CONSTANTS", source);
        Assert.False(Regex.IsMatch(source, @"^\s*float4\s+Warp\w+\s*;", RegexOptions.Multiline), "DepthWarp.fxh must not declare constants.");

        string deltaY = ExtractFunctionBody(source, "float ComputeDepthWarpDeltaY(");
        Assert.Contains("dot(positionWS - WarpEyeStrength.xyz, WarpForwardPivot.xyz)", deltaY);
        Assert.Contains("saturate(1.0f - WarpEyeStrength.w * depth)", deltaY);
        Assert.Contains("(WarpForwardPivot.w - positionWS.y) * (1.0f - scale)", deltaY);

        string clip = ExtractFunctionBody(source, "float4 ApplyDepthWarpToClip(");
        Assert.Contains("clipPosition + deltaY * WarpViewProjRowY", clip);
    }

    [Fact]
    public void ClipCorrection_EqualsTheClipPositionOfTheWarpedWorldPosition()
    {
        // The shaders add deltaY * (Y row of the view-projection) to the clip position: the same point as projecting the
        // position the C# helper returns.
        var view = new DepthWarpView(new Vector3(0.0f, 5.0f, 12.0f), Vector3.Forward, 1.0f, 0.02f);
        Matrix viewMatrix = Matrix.CreateLookAt(view.Eye, view.Eye + view.Forward, Vector3.Up);
        Matrix viewProjection = viewMatrix * Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16.0f / 9.0f, 0.1f, 500.0f);
        Vector4 rowY = DepthWarpShaderBinder.GetViewProjectionRowY(in viewProjection);

        foreach (Vector3 position in new[] { new Vector3(3.0f, 10.0f, -8.0f), new Vector3(-4.0f, -2.0f, -30.0f), new Vector3(0.5f, 1.0f, 5.0f) })
        {
            Vector4 corrected = Vector4.Transform(new Vector4(position, 1.0f), viewProjection) + DepthWarp.DeltaY(position, in view) * rowY;
            Vector4 expected = Vector4.Transform(new Vector4(DepthWarp.Apply(position, in view), 1.0f), viewProjection);

            Assert.Equal(expected.X, corrected.X, 1e-3f);
            Assert.Equal(expected.Y, corrected.Y, 1e-3f);
            Assert.Equal(expected.Z, corrected.Z, 1e-3f);
            Assert.Equal(expected.W, corrected.W, 1e-3f);
        }
    }

    [Fact]
    public void GetCameraForward_IsTheDirectionTheViewMatrixLooksAlong()
    {
        foreach (var (eye, target) in new[]
        {
            (new Vector3(0.0f, 5.0f, 10.0f), Vector3.Zero),
            (new Vector3(-7.0f, 2.0f, 3.0f), new Vector3(4.0f, 0.0f, -9.0f)),
            (new Vector3(1.0f, 30.0f, 1.0f), new Vector3(1.0f, 0.0f, 2.0f)),
        })
        {
            Matrix viewMatrix = Matrix.CreateLookAt(eye, target, Vector3.Up);
            Vector3 expected = Vector3.Normalize(target - eye);
            Vector3 forward = DepthWarpShaderBinder.GetCameraForward(in viewMatrix);

            Assert.Equal(expected.X, forward.X, 1e-4f);
            Assert.Equal(expected.Y, forward.Y, 1e-4f);
            Assert.Equal(expected.Z, forward.Z, 1e-4f);
        }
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
/// The depth warp constants on the compiled effects (ADR-0289): each effect that draws geometry keeps them and
/// <see cref="DepthWarpShaderBinder"/> writes the constants of the view and of the pass it is given, a view without warp
/// neutralising what the previous view left. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class DepthWarpShaderBindingGpuTests
{
    private static RenderFrame CreateFrame(Vector3 eye, Vector3 target)
    {
        Matrix view = Matrix.CreateLookAt(eye, target, Vector3.Up);
        Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16.0f / 9.0f, 0.1f, 500.0f);
        return new RenderFrame(view, projection, eye, new Rectangle(0, 0, 1280, 720));
    }

    [GpuTheory]
    [InlineData(BuiltInShaderCatalog.LitForwardContentName)]
    [InlineData(BuiltInShaderCatalog.LitPbrContentName)]
    [InlineData(BuiltInShaderCatalog.SkinEffectContentName)]
    [InlineData(BuiltInShaderCatalog.UnlitTextureContentName)]
    public void Bind_WritesTheWarpOfTheCurrentViewAndNeutralisesItForAViewWithoutWarp(string contentName)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(contentName);
            var shader = new ShaderWrapper(effect);

            Assert.NotNull(effect.Parameters[ShaderParameterNames.WarpEyeStrength]);
            Assert.NotNull(effect.Parameters[ShaderParameterNames.WarpForwardPivot]);
            Assert.NotNull(effect.Parameters[ShaderParameterNames.WarpViewProjRowY]);

            var warped = new ResolvedEnvironmentSettings { DepthWarpEnabled = true, DepthWarpPivotHeight = 2.0f, DepthWarpStrength = 0.02f };
            var none = new ResolvedEnvironmentSettings { DepthWarpEnabled = false, DepthWarpPivotHeight = 2.0f, DepthWarpStrength = 0.02f };

            // First camera: looks down -Z from (0, 5, 10).
            RenderFrame first = CreateFrame(new Vector3(0.0f, 5.0f, 10.0f), Vector3.Zero);
            DepthWarpShaderBinder.Bind(shader, in first, in warped, first.ViewProjection);

            AssertVector4(new Vector4(0.0f, 5.0f, 10.0f, 0.02f), effect.Parameters[ShaderParameterNames.WarpEyeStrength].GetValueVector4());
            Vector4 forward = effect.Parameters[ShaderParameterNames.WarpForwardPivot].GetValueVector4();
            AssertVector4(new Vector4(Vector3.Normalize(new Vector3(0.0f, -5.0f, -10.0f)), 2.0f), forward);
            AssertVector4(DepthWarpShaderBinder.GetViewProjectionRowY(first.ViewProjection), effect.Parameters[ShaderParameterNames.WarpViewProjRowY].GetValueVector4());

            // A second view of another camera, in the same effect: it receives its own camera, and the pass matrix it is given.
            RenderFrame second = CreateFrame(new Vector3(-20.0f, 8.0f, 0.0f), new Vector3(0.0f, 0.0f, 0.0f));
            Matrix lightViewProjection = Matrix.CreateLookAt(new Vector3(10.0f, 30.0f, 10.0f), Vector3.Zero, Vector3.Forward)
                * Matrix.CreateOrthographic(40.0f, 40.0f, 1.0f, 100.0f);
            DepthWarpShaderBinder.Bind(shader, in second, in warped, in lightViewProjection);

            AssertVector4(new Vector4(-20.0f, 8.0f, 0.0f, 0.02f), effect.Parameters[ShaderParameterNames.WarpEyeStrength].GetValueVector4());
            AssertVector4(new Vector4(Vector3.Normalize(new Vector3(20.0f, -8.0f, 0.0f)), 2.0f), effect.Parameters[ShaderParameterNames.WarpForwardPivot].GetValueVector4());
            AssertVector4(DepthWarpShaderBinder.GetViewProjectionRowY(in lightViewProjection), effect.Parameters[ShaderParameterNames.WarpViewProjRowY].GetValueVector4());

            // A view without warp: the strength goes back to 0, which is all the shader needs for a zero shift.
            DepthWarpShaderBinder.Bind(shader, in first, in none, first.ViewProjection);
            Assert.Equal(0.0f, effect.Parameters[ShaderParameterNames.WarpEyeStrength].GetValueVector4().W);
        });
    }

    private static void AssertVector4(Vector4 expected, Vector4 actual)
    {
        Assert.Equal(expected.X, actual.X, 1e-4f);
        Assert.Equal(expected.Y, actual.Y, 1e-4f);
        Assert.Equal(expected.Z, actual.Z, 1e-4f);
        Assert.Equal(expected.W, actual.W, 1e-4f);
    }
}
