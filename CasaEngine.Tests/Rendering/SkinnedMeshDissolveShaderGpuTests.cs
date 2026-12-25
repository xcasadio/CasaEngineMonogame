using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0386 on a real device, at the level of the compiled skinning effect: each technique is drawn directly, with the dissolve
/// constants set on a clone of the effect, over a square that fills a 64 x 64 8-bit target. The amount 0 gives the image of the shader of
/// before the change (frozen hashes); the amount 1 rejects every pixel; between them a body-fixed value noise rejects a part of the
/// pixels and paints an edge band; the shadow and scene depth techniques reject the same pixels as the colour techniques. Skipped where
/// no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshDissolveShaderGpuTests
{
    private const int Size = 64;

    /// <summary>The half side of the square: the view half extent at the distance of the scene is 10 x tan(30 degrees), about 5.77.</summary>
    private const float Half = 6.0f;

    private static readonly Color Background = new(0, 0, 0, 0);
    private static readonly Color TexelBytes = new(128, 204, 102, 255);

    /// <summary>A 4 x 4 texture of distinct texels, read with point filtering, so the reference image is not uniform.</summary>
    private static Color[] TextureTexels()
    {
        var texels = new Color[16];
        for (int i = 0; i < texels.Length; i++)
        {
            texels[i] = new Color((byte)(TexelBytes.R - i * 5), (byte)(TexelBytes.G - i * 9), (byte)(TexelBytes.B + i * 7), (byte)255);
        }

        return texels;
    }

    /// <summary>The noise: one cell per unit of bind space (about twelve across the target), with an offset that is not on the lattice.</summary>
    private static readonly Vector4 Noise = new(1.0f, 0.37f, 0.61f, 0.13f);

    private static readonly Vector3 EdgeColor = new(1.0f, 0.43f, 0.2f);

    private static readonly string[] ColourTechniques =
    {
        "RiggedModelDraw", "RiggedModelDrawDualQuaternion", "RiggedModelDrawPbr", "RiggedModelDrawPbrDualQuaternion",
    };

    private static readonly string[] DepthTechniques =
    {
        "RiggedModelShadowDepth", "RiggedModelShadowDepthDualQuaternion", "RiggedModelSceneDepth", "RiggedModelSceneDepthDualQuaternion",
    };

    /// <summary>
    /// The FNV-1a hash of the 64 x 64 image of each technique, drawn by the shader of before ADR-0386 (recorded on the base commit
    /// <c>a065f1ec1</c> before the shader was changed), for the display and the linear colour pipeline.
    /// </summary>
    private static uint FrozenHash(string technique, bool linear) => (technique, linear) switch
    {
        ("RiggedModelDraw", false) or ("RiggedModelDrawDualQuaternion", false) => 0x8EC4704Bu,
        ("RiggedModelDraw", true) or ("RiggedModelDrawDualQuaternion", true) => 0x200B2EC2u,
        ("RiggedModelDrawPbr", false) or ("RiggedModelDrawPbrDualQuaternion", false) => 0x35B2FE1Fu,
        ("RiggedModelDrawPbr", true) or ("RiggedModelDrawPbrDualQuaternion", true) => 0x346664A7u,
        // The depth techniques do not read the colour pipeline: the same image in both modes.
        ("RiggedModelShadowDepth", _) or ("RiggedModelShadowDepthDualQuaternion", _) => 0x844A1DC5u,
        ("RiggedModelSceneDepth", _) or ("RiggedModelSceneDepthDualQuaternion", _) => 0xC40ABDC5u,
        _ => throw new ArgumentOutOfRangeException(nameof(technique), technique, "No frozen image."),
    };

    [GpuFact]
    public void AnAmountOfZero_GivesTheImageOfTheShaderOfBefore_WhateverTheOtherDissolveValues()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var failures = new List<string>();
            foreach (string technique in AllTechniques())
            foreach (bool linear in new[] { false, true })
            {
                Color[] image = rig.Draw(technique, linear, 0.0f, Vector3.One, 0.0f, Vector4.Zero);
                uint neutral = Hash(image);
                if (Array.IndexOf(ColourTechniques, technique) >= 0)
                {
                    // The reference is worth something only if the lighting varies over the image (the specular term follows the eye).
                    Assert.True(Array.FindIndex(image, pixel => pixel != image[0]) >= 0, $"{technique}, linear={linear}: a uniform image");
                }

                uint withValues = Hash(rig.Draw(technique, linear, 0.0f, new Vector3(3.0f, 0.0f, 1.0f), 1.0f, Noise));
                Assert.True(neutral == withValues, $"{technique}, linear={linear}: the other dissolve values change the image at an amount of 0");
                if (neutral != FrozenHash(technique, linear))
                {
                    failures.Add($"(\"{technique}\", {(linear ? "true" : "false")}) => 0x{neutral:X8}u,");
                }
            }

            Assert.True(failures.Count == 0, "Images differ from the shader of before:\n" + string.Join("\n", failures));
        });
    }

    [GpuFact]
    public void AnAmountOfOne_RejectsEveryPixel_OfEveryTechnique()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (string technique in AllTechniques())
            foreach (float amount in new[] { 1.0f, 2.0f })
            {
                Color[] pixels = rig.Draw(technique, false, amount, EdgeColor, 0.5f, Noise);
                Assert.True(CountWritten(pixels) == 0, $"{technique}, amount={amount}: {CountWritten(pixels)} pixels drawn");
            }
        });
    }

    [GpuFact]
    public void TheRejectedPart_GrowsWithTheAmount_AndHoldsThePixelsRejectedBefore()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (string technique in ColourTechniques)
            {
                Assert.True(CountWritten(rig.Draw(technique, false, 0.0f, EdgeColor, 0.0f, Noise)) == Size * Size, $"{technique}: the square does not fill the target");

                bool[] previous = null;
                float previousShare = 0.0f;
                foreach (float amount in new[] { 0.25f, 0.5f, 0.75f })
                {
                    bool[] kept = Kept(rig.Draw(technique, false, amount, EdgeColor, 0.0f, Noise));
                    float rejectedShare = 1.0f - (float)Count(kept) / (Size * Size);
                    Assert.True(rejectedShare > previousShare, $"{technique}, amount={amount}: rejected share {rejectedShare} not above {previousShare}");
                    if (previous != null)
                    {
                        for (int i = 0; i < kept.Length; i++)
                        {
                            Assert.False(kept[i] && !previous[i], $"{technique}, amount={amount}: pixel {i} rejected at a lower amount but kept now");
                        }
                    }

                    previous = kept;
                    previousShare = rejectedShare;
                }
            }
        });
    }

    [GpuFact]
    public void AnAmountOfHalf_RejectsAShareOfThePixels_WithinTheTolerance()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (string technique in ColourTechniques)
            {
                float rejectedShare = 1.0f - (float)Count(Kept(rig.Draw(technique, false, 0.5f, EdgeColor, 0.0f, Noise))) / (Size * Size);

                // A value noise mixes uniform hashes by a symmetric interpolation: its median is 0.5, so about half of the pixels go.
                // The tolerance covers the few cells of the target (about twelve by twelve).
                Assert.True(rejectedShare is > 0.3f and < 0.7f, $"{technique}: rejected share {rejectedShare}");
            }
        });
    }

    [GpuFact]
    public void TheEdgeBand_TakesTheEdgeColour_NeitherLitNorTinted()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (string technique in ColourTechniques)
            foreach (bool linear in new[] { false, true })
            {
                // A band of width 1 over the smallest amount paints every kept pixel.
                Color[] pixels = rig.Draw(technique, linear, 1e-3f, EdgeColor, 1.0f, Noise, finalTint: true);
                Vector3 expected = linear ? Decode(EdgeColor) : EdgeColor;
                int written = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i] == Background)
                    {
                        continue;
                    }

                    written++;
                    AssertRgb(expected, pixels[i], $"{technique}, linear={linear}, pixel {i}");
                }

                Assert.True(written > Size * Size * 0.9f, $"{technique}: {written} pixels kept at an amount of 0.001");
            }
        });
    }

    [GpuFact]
    public void ANarrowEdgeBand_BordersTheKeptBody()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (string technique in ColourTechniques)
            {
                Color[] body = rig.Draw(technique, false, 0.0f, EdgeColor, 0.0f, Noise);
                Color[] pixels = rig.Draw(technique, false, 0.5f, new Vector3(0.0f, 1.0f, 0.0f), 0.1f, Noise);
                int edge = 0;
                int kept = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i] == Background)
                    {
                        continue;
                    }

                    if (pixels[i] == new Color((byte)0, (byte)255, (byte)0, pixels[i].A))
                    {
                        edge++;
                    }
                    else
                    {
                        Assert.True(pixels[i] == body[i], $"{technique}: pixel {i} is neither the edge colour nor the body ({pixels[i]} against {body[i]})");
                        kept++;
                    }
                }

                Assert.True(edge > 0 && kept > 0 && edge < kept, $"{technique}: {edge} edge pixels, {kept} body pixels");
            }
        });
    }

    [GpuFact]
    public void TheDepthTechniques_RejectThePixelsTheColourTechniquesReject()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (float amount in new[] { 0.3f, 0.5f, 0.7f })
            foreach (bool dualQuaternion in new[] { false, true })
            {
                string suffix = dualQuaternion ? "DualQuaternion" : string.Empty;
                bool[] colour = Kept(rig.Draw("RiggedModelDraw" + suffix, false, amount, EdgeColor, 0.1f, Noise));
                foreach (string depth in new[] { "RiggedModelShadowDepth" + suffix, "RiggedModelSceneDepth" + suffix, "RiggedModelDrawPbr" + suffix })
                {
                    bool[] other = Kept(rig.Draw(depth, false, amount, EdgeColor, 0.1f, Noise));
                    int differences = 0;
                    for (int i = 0; i < colour.Length; i++)
                    {
                        differences += colour[i] != other[i] ? 1 : 0;
                    }

                    Assert.True(differences == 0, $"{depth}, amount={amount}: {differences} pixels kept differently from the colour technique");
                }
            }
        });
    }

    /// <summary>
    /// A double-sided mesh is drawn with <see cref="RasterizerState.CullNone"/>, which leaves the front face winding of the device as
    /// the last culled draw set it, while the shader flips the normal of a back face (VFACE): the light depends on what was drawn
    /// before. Fails today; also why the frozen images above are those of a flipped normal (ambient light only).
    /// </summary>
    [GpuFact(Skip = "Engine defect: the lighting of a double-sided skinned mesh depends on the cull mode of the draw before it.")]
    public void ADoubleSidedSquare_IsLitTheSame_WhateverTheCullModeDrawnBefore()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            rig.Draw("RiggedModelDraw", false, 0.0f, Vector3.One, 0.0f, Vector4.Zero, before: RasterizerState.CullCounterClockwise);
            Color[] afterCounterClockwise = rig.Draw("RiggedModelDraw", false, 0.0f, Vector3.One, 0.0f, Vector4.Zero);
            rig.Draw("RiggedModelDraw", false, 0.0f, Vector3.One, 0.0f, Vector4.Zero, before: RasterizerState.CullClockwise);
            Color[] afterClockwise = rig.Draw("RiggedModelDraw", false, 0.0f, Vector3.One, 0.0f, Vector4.Zero);

            Assert.True(afterCounterClockwise[0] == afterClockwise[0], $"{afterCounterClockwise[0]} against {afterClockwise[0]}");
        });
    }

    private static IEnumerable<string> AllTechniques()
    {
        foreach (string technique in ColourTechniques)
        {
            yield return technique;
        }

        foreach (string technique in DepthTechniques)
        {
            yield return technique;
        }
    }

    private static int CountWritten(Color[] pixels) => Count(Kept(pixels));

    private static bool[] Kept(Color[] pixels)
    {
        var kept = new bool[pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            kept[i] = pixels[i] != Background;
        }

        return kept;
    }

    private static int Count(bool[] values)
    {
        int count = 0;
        foreach (bool value in values)
        {
            count += value ? 1 : 0;
        }

        return count;
    }

    private static uint Hash(Color[] pixels)
    {
        uint hash = 2166136261u;
        foreach (Color pixel in pixels)
        {
            hash = (hash ^ pixel.R) * 16777619u;
            hash = (hash ^ pixel.G) * 16777619u;
            hash = (hash ^ pixel.B) * 16777619u;
            hash = (hash ^ pixel.A) * 16777619u;
        }

        return hash;
    }

    private static Vector3 Decode(Vector3 value) => new(MathF.Pow(value.X, 2.2f), MathF.Pow(value.Y, 2.2f), MathF.Pow(value.Z, 2.2f));

    private static void AssertRgb(Vector3 expected, Color actual, string label)
    {
        Vector4 value = actual.ToVector4();
        Assert.True(
            SkinnedGpuScene.Near(expected.X, value.X) && SkinnedGpuScene.Near(expected.Y, value.Y) && SkinnedGpuScene.Near(expected.Z, value.Z),
            $"{label}: expected RGB {expected * 255.0f} but was {actual}");
    }

    /// <summary>A clone of the compiled skinning effect, a 64 x 64 target, the square of the known texel on bone 0, and the lighting.</summary>
    private sealed class Rig : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly Effect _effect;
        private readonly ShaderWrapper _shader;
        private readonly RenderTarget2D _target;
        private readonly Texture2D _texture;
        private readonly CasaEngine.Framework.Rendering.Models.RiggedModel.RiggedModelMesh _mesh;
        private readonly SkinnedGpuScene.Pose _pose = new();
        private readonly RenderFrame _displayFrame;
        private readonly RenderFrame _linearFrame;
        private readonly LightingContext _lighting;

        public Rig()
        {
            _device = GpuDeviceHost.Instance.GraphicsDevice;
            _effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName).Clone();
            _shader = new ShaderWrapper(_effect);
            _target = new RenderTarget2D(_device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            _texture = new Texture2D(_device, 4, 4);
            _texture.SetData(TextureTexels());
            _mesh = SkinnedGpuScene.Quad(_device, Half);
            _lighting = new LightingContext { AmbientColor = new Vector3(0.5f) };
            _lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(new Vector3(-0.3f, -0.5f, -1.0f), new Vector3(0.6f), new Vector3(0.3f)));
            _displayFrame = new RenderFrame(
                Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(MathF.PI / 3.0f, 1.0f, 0.5f, 100.0f),
                Vector3.Zero,
                new Rectangle(0, 0, Size, Size)) with { Lighting = _lighting };
            _linearFrame = _displayFrame with { Environment = _displayFrame.Environment with { LinearColorActive = true } };
        }

        public Color[] Draw(string technique, bool linear, float amount, Vector3 edgeColor, float edgeWidth, Vector4 noise, bool finalTint = false, RasterizerState before = null)
        {
            _device.SetRenderTarget(_target);
            _device.Viewport = new Viewport(0, 0, Size, Size);
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = before ?? RasterizerState.CullNone;
            _device.SamplerStates[0] = SamplerState.PointClamp;
            _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Background, 1.0f, 0);

            var frame = linear ? _linearFrame : _displayFrame;
            var context = new RenderContext { Device = _device, Frame = frame, Lighting = _lighting, Environment = frame.Environment, Stats = new RenderStats() };
            new ShaderBindCache().BindGlobals(_shader, in context);
            Matrix world = Matrix.Identity;
            if (technique.Contains("Pbr", StringComparison.Ordinal))
            {
                new LitPbrMaterial { BaseColor = new Color(230, 179, 128, 255), Roughness = 0.6f }.Bind(_shader, in context, world);
                _effect.Parameters[ShaderParameterNames.HasBaseColorTexture]?.SetValue(1.0f);
            }
            else
            {
                new LitDiffuseMaterial { AmbientColor = Vector3.One, DiffuseColor = Color.White, SpecularColor = new Vector3(0.5f), SpecularPower = 8.0f }
                    .Bind(_shader, in context, world);
            }

            _effect.Parameters[ShaderParameterNames.BasColorTexture]?.SetValue(_texture);
            _effect.Parameters[ShaderParameterNames.Bones]?.SetValue(_pose.SkinningPalette);
            _effect.Parameters[ShaderParameterNames.BonesDualQuaternion]?.SetValue(_pose.DualQuaternionSkinningPalette);
            _effect.Parameters[ShaderParameterNames.SkinnedSourceCoverage]?.SetValue(Vector4.Zero);
            _effect.Parameters[ShaderParameterNames.SkinnedOverrideCoverage]?.SetValue(Vector4.Zero);
            _effect.Parameters[ShaderParameterNames.SkinnedDoubleSided]?.SetValue(1.0f);
            _effect.Parameters[ShaderParameterNames.SkinnedPremultiplyOutput]?.SetValue(0.0f);
            _effect.Parameters[ShaderParameterNames.SkinnedTintColor]?.SetValue(new Vector3(0.1f, 0.9f, 0.5f));
            _effect.Parameters[ShaderParameterNames.SkinnedTintAmount]?.SetValue(finalTint ? 0.5f : 0.0f);
            _effect.Parameters[ShaderParameterNames.SkinnedBaseTintAmount]?.SetValue(0.0f);
            _effect.Parameters[ShaderParameterNames.SkinnedDissolveAmount]?.SetValue(amount);
            _effect.Parameters[ShaderParameterNames.SkinnedDissolveEdgeColor]?.SetValue(edgeColor);
            _effect.Parameters[ShaderParameterNames.SkinnedDissolveEdgeWidth]?.SetValue(edgeWidth);
            _effect.Parameters[ShaderParameterNames.SkinnedDissolveNoise]?.SetValue(noise);

            _effect.CurrentTechnique = _effect.Techniques[technique];
            _effect.CurrentTechnique.Passes[0].Apply();
            _device.SetVertexBuffer(_mesh.VertexBuffer);
            _device.Indices = _mesh.IndexBuffer;
            _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _mesh.NumberOfIndices / 3);

            _device.SetRenderTarget(null);
            var pixels = new Color[Size * Size];
            _target.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            _texture.Dispose();
            _target.Dispose();
            _effect.Dispose();
            _mesh.VertexBuffer?.Dispose();
            _mesh.IndexBuffer?.Dispose();
        }
    }
}
