using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Shaders;
using Xunit;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

/// <summary>The effect the unlit template builds for a surface (ADR-0659).</summary>
public sealed class MaterialSurfaceTemplateTests
{
    public static TheoryData<string, MaterialSurfaceCode> Surfaces()
    {
        var surfaces = new TheoryData<string, MaterialSurfaceCode>
        {
            { "unlit vertex colour", MaterialSurfaceSamples.Unlit() with { UsesVertexColor = true, Body = "output.Color = input.VertexColor.rgb;" } },
        };
        foreach (MaterialSurfaceMode mode in Enum.GetValues<MaterialSurfaceMode>())
        {
            surfaces.Add($"unlit {mode}", MaterialSurfaceSamples.Unlit(mode));
            surfaces.Add($"heavy {mode}", MaterialSurfaceSamples.Heavy(mode));
        }

        return surfaces;
    }

    [Theory]
    [MemberData(nameof(Surfaces))]
    public void ASurface_CompilesAlone(string name, MaterialSurfaceCode surface)
    {
        string root = Directory.CreateTempSubdirectory("casaengine-surface-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(root, "Surface.fx"), MaterialSurfaceTemplate.Build(surface));

            ProjectEffectCompileResult result = ProjectEffectCache.Compile(root, "Surface.fx", TargetPlatform.DesktopGL);

            Assert.True(result.Succeeded, $"{name}: {result.Logs}");
            Assert.Equal(new[] { "Surface.fx" }, result.Sources);
            Assert.Empty(result.IgnoredDependencies);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheSameSurface_GivesTheSameText_WithUnixLineEnds_AndNoInclude()
    {
        MaterialSurfaceCode windows = MaterialSurfaceSamples.Unlit() with { Body = "float4 texel = 1;\r\noutput.Color = texel.rgb;\r\n" };

        string effect = MaterialSurfaceTemplate.Build(windows);

        Assert.Equal(effect, MaterialSurfaceTemplate.Build(windows with { Body = "float4 texel = 1;\noutput.Color = texel.rgb;" }));
        Assert.DoesNotContain('\r', effect);
        Assert.DoesNotContain("#include", effect);
        Assert.DoesNotContain("//@@", effect);
    }

    [Theory]
    [InlineData(MaterialSurfaceMode.Opaque, "Opaque")]
    [InlineData(MaterialSurfaceMode.Masked, "AlphaTest")]
    [InlineData(MaterialSurfaceMode.Transparent, "Transparent")]
    [InlineData(MaterialSurfaceMode.Additive, "Transparent")]
    public void ASurface_HasTheTechniqueOfItsMode_AndOneMoreForTheVertexColours(MaterialSurfaceMode mode, string technique)
    {
        Assert.Equal(1, Techniques(MaterialSurfaceSamples.Unlit(mode)));
        string effect = MaterialSurfaceTemplate.Build(MaterialSurfaceSamples.Unlit(mode) with { UsesVertexColor = true });

        Assert.Contains($"TECHNIQUE({technique}, VS_Surface, PS_Surface)", effect);
        Assert.Contains($"TECHNIQUE({technique}_VertexColor, VS_SurfaceVertexColor, PS_Surface)", effect);

        static int Techniques(MaterialSurfaceCode surface)
            => MaterialSurfaceTemplate.Build(surface).Split('\n').Count(line => line.StartsWith("TECHNIQUE(", StringComparison.Ordinal));
    }
}
