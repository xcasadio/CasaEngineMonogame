using System.Text.RegularExpressions;

using CasaEngine.Framework.Rendering.Shaders;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The shaders of the debug views (ADR-0509): <c>DebugView.fx</c> for the static and instanced meshes, and the debug techniques of
/// <c>skinEffect.fx</c> for the skinned ones. The checks read the text of the shaders, the content file and the catalog: the compiler
/// is exercised by the content build, the images by <see cref="DebugViewShaderGpuTests"/>.
/// </summary>
public class DebugViewShaderCoverageTests
{
    private static readonly string[] Views = { "Unlit", "Normals", "Depth", "Overdraw" };

    [Fact]
    public void DebugViewShader_HasOneTechniquePerView_ForStaticAndInstancedVertices()
    {
        string source = ReadSource("Content", "Shaders", "DebugView.fx");

        foreach (string view in Views)
        {
            Assert.Contains($"TECHNIQUE(Debug{view}, VS_Static, PS_{view})", source, StringComparison.Ordinal);
            Assert.Contains($"TECHNIQUE(Debug{view}_Instanced, VS_Instanced, PS_{view})", source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void DebugViewShader_ReadsTheInstanceStreamDeclaredByInstanceData()
    {
        string source = ReadSource("Content", "Shaders", "DebugView.fx");

        for (int row = 0; row < 4; row++)
        {
            Assert.Matches($@"float4 \w+ : BLENDWEIGHT{row};", source);
        }
    }

    [Fact]
    public void DebugViewShader_KeepsTheHolesAndTheDepthWarpOfTheOrdinaryShaders()
    {
        string source = ReadSource("Content", "Shaders", "DebugView.fx");

        Assert.Contains("#include \"DepthWarp.fxh\"", source, StringComparison.Ordinal);
        Assert.Contains("ApplyDepthWarpToClip(", source, StringComparison.Ordinal);
        Assert.Contains("ApplyUvTransform(", source, StringComparison.Ordinal);
        Assert.Contains("ApplyUvWrap(", source, StringComparison.Ordinal);
        Assert.Contains($"float {ShaderParameterNames.AlphaCutoff}", source, StringComparison.Ordinal);
        // The cut-out and the camera occlusion dither are shared by every view: one function, called by each pixel shader.
        Assert.Contains("ClipCameraOcclusion(input.OcclusionClip);", source, StringComparison.Ordinal);
        Assert.Contains("clip(alpha - AlphaCutoff);", source, StringComparison.Ordinal);
        Assert.Equal(Views.Length, Regex.Matches(source, @"float4 color = SampleSurface\(input\);").Count);
    }

    [Fact]
    public void SkinEffect_HasTheDebugViews_InBothSkinningModes()
    {
        string source = ReadSource("Content", "Shaders", "skinEffect.fx");

        foreach (string view in Views)
        {
            Assert.Contains($"TECHNIQUE(RiggedModelDebug{view}, VertexShaderRiggedModelDraw, PixelShaderRiggedModelDebug{view})", source, StringComparison.Ordinal);
            Assert.Contains($"TECHNIQUE(RiggedModelDebug{view}DualQuaternion, VertexShaderRiggedModelDrawDualQuaternion, PixelShaderRiggedModelDebug{view})", source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void SkinEffect_NoLongerHasTheTechniquesNobodyCalled()
    {
        string source = ReadSource("Content", "Shaders", "skinEffect.fx");

        Assert.DoesNotContain("RiggedModelNormalDraw", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SkinedDebugModelDraw", source, StringComparison.Ordinal);
        Assert.DoesNotContain("boneIdToSee", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ContentPipelineAndCatalog_KnowTheDebugViewShader()
    {
        string mgcb = ReadSource("Content", "Content.mgcb");

        Assert.Contains("#begin Shaders/DebugView.fx", mgcb, StringComparison.Ordinal);
        Assert.Contains("/build:Shaders/DebugView.fx", mgcb, StringComparison.Ordinal);
        Assert.Equal("Shaders\\DebugView", BuiltInShaderCatalog.DebugViewContentName);
    }

    private static string ReadSource(params string[] relative)
    {
        DirectoryInfo directory = new(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.Editor.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(new[] { directory.FullName, "CasaEngine" }.Concat(relative).ToArray()));
    }
}
