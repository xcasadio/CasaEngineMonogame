using System.Text.RegularExpressions;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The effect draw of a static model (ADR-0351 P10): the values it accepts, the effect material it builds from the material of
/// the model, the render state of that material and the shader techniques it names. The pixels are in
/// <see cref="StaticModelEffectGpuTests"/>.
/// </summary>
public sealed class StaticModelEffectDrawTests
{
    [Fact]
    public void Defaults_AreNeutral()
    {
        var draw = new StaticModelEffectDraw();

        Assert.Equal(RiggedMaterialBlendMode.Alpha, draw.BlendMode);
        Assert.Equal(1.0f, draw.Opacity);
        Assert.Equal(Vector3.One, draw.ColorMultiplier);
        Assert.Equal(Vector3.One, draw.BaseTintColor);
        Assert.Equal(0.0f, draw.BaseTintAmount);
        Assert.False(draw.DoubleSided);
        Assert.Null(draw.TextureOverride);
        Assert.Null(new StaticModelComponent().EffectDraw);
    }

    [Theory]
    [InlineData(-1.0f, 0.0f)]
    [InlineData(0.3f, 0.3f)]
    [InlineData(2.0f, 1.0f)]
    [InlineData(float.NaN, 0.0f)]
    [InlineData(float.PositiveInfinity, 1.0f)]
    public void OpacityAndBaseTintAmount_AreClampedToTheUnitRange(float value, float expected)
    {
        var draw = new StaticModelEffectDraw { Opacity = value, BaseTintAmount = value };

        Assert.Equal(expected, draw.Opacity);
        Assert.Equal(expected, draw.BaseTintAmount);
    }

    [Fact]
    public void Colours_AreBroughtToZeroOrMore_WithNoUpperBound_AndNonFiniteComponentsBecomeZero()
    {
        var draw = new StaticModelEffectDraw
        {
            ColorMultiplier = new Vector3(-0.5f, 3.0f, float.NaN),
            BaseTintColor = new Vector3(float.PositiveInfinity, 0.25f, 1.5f),
        };

        Assert.Equal(new Vector3(0.0f, 3.0f, 0.0f), draw.ColorMultiplier);
        Assert.Equal(new Vector3(0.0f, 0.25f, 1.5f), draw.BaseTintColor);
    }

    [Fact]
    public void Resolve_BuildsOneMaterialPerSource_AndKeepsItAcrossCalls()
    {
        var draw = new StaticModelEffectDraw();
        var first = new LitDiffuseMaterial();
        var second = new LitPbrMaterial();

        var a = draw.Resolve(first);
        var b = draw.Resolve(second);

        Assert.NotSame(a, b);
        Assert.Same(a, draw.Resolve(first));
        Assert.Same(b, draw.Resolve(second));
        Assert.NotEqual(a.Id, b.Id);
    }

    [Fact]
    public void Resolve_TakesTheColourFactorOfTheSource_EachFamilyItsOwn()
    {
        var draw = new StaticModelEffectDraw { ColorMultiplier = new Vector3(0.5f, 1.0f, 2.0f) };

        var diffuse = draw.Resolve(new LitDiffuseMaterial { DiffuseColor = new Color(255, 102, 51, 204) });
        var pbr = draw.Resolve(new LitPbrMaterial { BaseColor = new Color(51, 255, 255, 255) });
        var unlit = draw.Resolve(new UnlitTextureMaterial { Tint = new Color(255, 255, 255, 51) });

        // ADR-0397: the multiplier (2 at most) reaches the shader divided by its intensity k = 2, and k multiplies the decoded colour.
        AssertVector(new Vector4(0.25f, 0.2f, 0.2f, 0.8f), diffuse.Modulation);
        AssertVector(new Vector4(0.05f, 0.5f, 1.0f, 1.0f), pbr.Modulation);
        AssertVector(new Vector4(0.25f, 0.5f, 1.0f, 0.2f), unlit.Modulation);
        Assert.Equal(2.0f, diffuse.ColorIntensity);
        Assert.Equal(2.0f, unlit.ColorIntensity);
    }

    /// <summary>
    /// ADR-0397: for a colour up to 1 the modulation is the number the draw gave before the HDR law, bit for bit, and the
    /// intensity is exactly 1, whatever the base tint amount: with the shader multiplying by exactly 1.0, no existing pixel changes.
    /// </summary>
    [Fact]
    public void Resolve_OfAColourUpToOne_GivesTheModulationOfBefore_BitForBit_AndAnIntensityOfExactlyOne()
    {
        var sources = new MaterialBase[]
        {
            new LitDiffuseMaterial { DiffuseColor = new Color(255, 102, 51, 204) },
            new LitPbrMaterial { BaseColor = new Color(51, 254, 3, 255) },
            new UnlitTextureMaterial { Tint = new Color(17, 255, 128, 51) },
        };
        var random = new Random(363);
        for (int i = 0; i < 2000; i++)
        {
            var color = new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle());
            if (i % 7 == 0)
            {
                color.Y = 1.0f;
            }

            float amount = (i % 5) switch { 0 => 0.0f, 1 => 1.0f, _ => random.NextSingle() };
            var draw = new StaticModelEffectDraw { ColorMultiplier = color, BaseTintAmount = amount };
            foreach (var source in sources)
            {
                var material = draw.Resolve(source);
                var factor = source switch
                {
                    LitDiffuseMaterial diffuse => diffuse.DiffuseColor,
                    LitPbrMaterial pbr => pbr.BaseColor,
                    UnlitTextureMaterial unlit => unlit.Tint,
                    _ => throw new InvalidOperationException(),
                };

                // The formula of the draw before ADR-0397.
                var before = new Vector4(
                    color.X * factor.R / 255.0f,
                    color.Y * factor.G / 255.0f,
                    color.Z * factor.B / 255.0f,
                    factor.A / 255.0f);
                Assert.Equal(before, material.Modulation);
                Assert.Equal(1.0f, material.ColorIntensity);
            }
        }
    }

    /// <summary>
    /// ADR-0397 R1 and R2: the intensity of the colour multiplier and the one of the HDR factor of a mesh particle multiply,
    /// each colour is divided by its own, and the base tint brings the intensity back to 1 as it brings the colour to its tint.
    /// </summary>
    [Theory]
    [InlineData(0.0f, 6.0f)]
    [InlineData(0.5f, 3.5f)]
    [InlineData(1.0f, 1.0f)]
    public void Resolve_OfAnHdrColour_DividesEachColourByItsIntensity_AndTheTintFadesTheIntensity(float amount, float intensity)
    {
        var draw = new StaticModelEffectDraw
        {
            ColorMultiplier = new Vector3(0.5f, 2.0f, 1.0f),
            ColorIntensity = new Vector3(3.0f, 1.5f, 0.0f),
            BaseTintAmount = amount,
        };

        var material = draw.Resolve(new UnlitTextureMaterial { Tint = Color.White });

        AssertVector(new Vector4(0.25f, 0.5f, 0.0f, 1.0f), material.Modulation);
        Assert.Equal(intensity, material.ColorIntensity, 5);
    }

    [Fact]
    public void Resolve_CopiesTheValuesOfTheDrawAtEachCall()
    {
        var draw = new StaticModelEffectDraw();
        var source = new LitDiffuseMaterial();
        var material = draw.Resolve(source);
        Assert.Equal(1.0f, material.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Alpha, material.BlendMode);

        draw.Opacity = 0.25f;
        draw.BlendMode = RiggedMaterialBlendMode.Additive;
        draw.BaseTintColor = new Vector3(1.0f, 0.0f, 0.0f);
        draw.BaseTintAmount = 0.75f;

        Assert.Same(material, draw.Resolve(source));
        Assert.Equal(0.25f, material.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Additive, material.BlendMode);
        Assert.Equal(new Vector3(1.0f, 0.0f, 0.0f), material.BaseTintColor);
        Assert.Equal(0.75f, material.BaseTintAmount);
    }

    [Fact]
    public void Resolve_KeepsTheSamplerAndTheRasterizerOfTheSource_UnlessTheDrawIsDoubleSided()
    {
        var source = new LitDiffuseMaterial
        {
            SamplerState = SamplerState.PointWrap,
            RasterizerState = RasterizerState.CullClockwise,
        };
        var draw = new StaticModelEffectDraw();

        var kept = draw.Resolve(source);
        Assert.Same(SamplerState.PointWrap, kept.SamplerState);
        Assert.Same(RasterizerState.CullClockwise, kept.RasterizerState);

        draw.DoubleSided = true;
        Assert.Same(RasterizerState.CullNone, draw.Resolve(source).RasterizerState);

        draw.DoubleSided = false;
        Assert.Same(RasterizerState.CullClockwise, draw.Resolve(source).RasterizerState);
    }

    [Fact]
    public void TheEffectMaterial_IsTransparentReadsTheDepthAndCastsNoShadow()
    {
        var material = new StaticModelEffectDraw().Resolve(new LitDiffuseMaterial());

        Assert.Equal(RenderQueue.Transparent, material.Queue);
        Assert.True(material.IsTransparent);
        Assert.Same(DepthStencilState.DepthRead, material.DepthStencilState);
        Assert.False(material.CastShadows);
        Assert.False(material.ReceiveShadows);
    }

    [Fact]
    public void TheBlendMode_PicksTheBlendStateOfTheSkinnedMeshes()
    {
        var draw = new StaticModelEffectDraw();
        var source = new LitDiffuseMaterial();

        Assert.Same(BlendState.AlphaBlend, draw.Resolve(source).BlendState);

        draw.BlendMode = RiggedMaterialBlendMode.Additive;
        var additive = draw.Resolve(source).BlendState;
        Assert.Same(SkinnedMaterialCoverage.AdditiveBlendState, additive);
        Assert.Equal(BlendFunction.Add, additive.ColorBlendFunction);
        Assert.Equal(Blend.One, additive.ColorSourceBlend);
        Assert.Equal(Blend.One, additive.ColorDestinationBlend);

        draw.BlendMode = RiggedMaterialBlendMode.Subtractive;
        var subtractive = draw.Resolve(source).BlendState;
        Assert.Same(SkinnedMaterialCoverage.SubtractiveBlendState, subtractive);
        Assert.Equal(BlendFunction.ReverseSubtract, subtractive.ColorBlendFunction);
    }

    [Fact]
    public void TheEffectMaterial_ResolvesToTheUnlitShader_AndAlwaysSelectsItsOwnTechnique()
    {
        var material = new StaticModelEffectDraw().Resolve(new LitDiffuseMaterial());
        var context = default(RenderContext);

        Assert.Equal(EffectiveShaderResolver.UnlitTextureShaderId, EffectiveShaderResolver.Resolve(material).ShaderId);
        Assert.True(RenderFeatureResolver.ResolveMaterialFeatures(material).HasFlag(ShaderFeature.Transparent));
        Assert.True(material.RequiresMaterialTechniqueSelection(true, in context, ShaderFeature.Transparent));
        Assert.True(material.RequiresMaterialTechniqueSelection(true, in context, ShaderFeature.Transparent | ShaderFeature.VertexColor));
    }

    [Theory]
    [InlineData(false, false, "UnlitEffect_Colored")]
    [InlineData(true, false, "UnlitEffect_Textured")]
    [InlineData(false, true, "UnlitEffect_Colored_VertexColor")]
    [InlineData(true, true, "UnlitEffect_Textured_VertexColor")]
    public void TheTechniqueName_FollowsTheTextureAndTheVertexColours_AndExistsInTheShader(bool textured, bool vertexColor, string expected)
    {
        Assert.Equal(expected, StaticEffectMaterial.GetTechniqueName(textured, vertexColor));
        Assert.Contains(expected, LoadTechniqueNames("UnlitTexture.fx"));
    }

    [Fact]
    public void TheShader_KeepsItsExistingTechniques()
    {
        var techniques = LoadTechniqueNames("UnlitTexture.fx");

        Assert.Contains("Unlit_Textured", techniques);
        Assert.Contains("Unlit_Colored", techniques);
    }

    [Fact]
    public void Resolve_AllocatesNothing_OnceTheMaterialsExist()
    {
        var draw = new StaticModelEffectDraw { BlendMode = RiggedMaterialBlendMode.Additive };
        var sources = new MaterialBase[] { new LitDiffuseMaterial(), new LitPbrMaterial(), new UnlitTextureMaterial() };
        foreach (var source in sources)
        {
            draw.Resolve(source);
        }

        float sink = 0.0f;
        long before = AllocationWindow.Start();
        for (int step = 0; step < 100; step++)
        {
            draw.Opacity = step / 100.0f;
            draw.BlendMode = (RiggedMaterialBlendMode)(step % 3);
            draw.BaseTintColor = new Vector3(step / 100.0f, 0.0f, 1.0f);
            sink += draw.Resolve(sources[step % 3]).Opacity;
        }

        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, after - before);
        Assert.True(sink > 0.0f);
    }

    private static void AssertVector(Vector4 expected, Vector4 actual)
    {
        Assert.True(
            MathF.Abs(expected.X - actual.X) < 1e-5f && MathF.Abs(expected.Y - actual.Y) < 1e-5f
            && MathF.Abs(expected.Z - actual.Z) < 1e-5f && MathF.Abs(expected.W - actual.W) < 1e-5f,
            $"expected {expected}, got {actual}");
    }

    private static IReadOnlySet<string> LoadTechniqueNames(string shaderFileName)
    {
        string source = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CasaEngine", "Content", "Shaders", shaderFileName));
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in Regex.Matches(source, @"TECHNIQUE\s*\(\s*(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*,"))
        {
            names.Add(match.Groups["name"].Value);
        }

        return names;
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
