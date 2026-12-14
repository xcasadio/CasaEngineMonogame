using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0296 on a real device: the base tint of a skinned mesh moves the modulation colour <c>m</c> towards the target before its product
/// with the texel, <c>texel * lerp(m, target, amount)</c>, in the display colour space (before the decoding). <c>m</c> is the vertex
/// colour for the diffuse shader and <c>BaseColor * vertex colour</c> for the PBR shader. Checked on the renderer (its own list, and the
/// transparent queue of a view) in both skinning modes and both materials, on an opaque, a blended and a legacy (no imported material)
/// mesh, with a texture of a known texel on the mesh. The target is 8-bit (<see cref="SurfaceFormat.Color"/>). The lighting is a white
/// ambient and no light, so the shader colour is the modulated colour. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshBaseTintGpuTests
{
    private const int Size = SkinnedGpuScene.Size;
    private const float Alpha = 0.5f;

    private static readonly Vector3 MeshColor = SkinnedGpuScene.MeshColor;
    private static readonly Color BackgroundBytes = SkinnedGpuScene.BackgroundBytes;

    /// <summary>The texel of the 1 x 1 texture of the mesh: a non-trivial value, neither 0, 1 nor a power of two.</summary>
    private static readonly Color TexelBytes = new(128, 204, 102, 255);

    /// <summary>The base colour of the PBR material: not white, so that the PBR modulation colour differs from the vertex colour.</summary>
    private static readonly Color PbrBaseColorBytes = new(230, 179, 128, 255);

    /// <summary>A target with a component above 1 (a gain), one component near 0 and one near 1.</summary>
    private static readonly Vector3 BaseTarget = new(1.5f, 0.1f, 0.9f);

    /// <summary>The target of the tint of the final colour (ADR-0295).</summary>
    private static readonly Vector3 FinalTarget = new(0.1f, 0.9f, 0.5f);

    private static Vector3 Texel => ToRgb(TexelBytes);

    private static Vector3 PbrBaseColor => ToRgb(PbrBaseColorBytes);

    private enum Kind
    {
        Legacy,
        Opaque,
        Blend,
    }

    private static readonly SkinningModeSelection[] Modes = { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion };
    private static readonly Kind[] Kinds = { Kind.Legacy, Kind.Opaque, Kind.Blend };
    private static readonly bool[] Booleans = { false, true };

    /// <summary>
    /// The central pixel the shader of before ADR-0296 gave for <see cref="TexelBytes"/> and the vertex colour of the scene (and
    /// <see cref="PbrBaseColorBytes"/> for the PBR shader), recorded before the shader was changed. Identical for both skinning
    /// modes and for the renderer list and the view queue.
    /// </summary>
    private static Color FrozenNeutral(bool pbr, Kind kind, bool linear) => (pbr, kind == Kind.Blend, linear) switch
    {
        (false, false, false) => new Color(102, 82, 20, 255),
        (false, false, true) => new Color(34, 21, 1, 255),
        (false, true, false) => new Color(153, 60, 74, 159),
        (false, true, true) => new Color(119, 29, 64, 159),
        (true, false, false) => new Color(92, 57, 10, 255),
        (true, false, true) => new Color(27, 10, 0, 255),
        (true, true, false) => new Color(148, 48, 69, 159),
        (true, true, true) => new Color(116, 24, 64, 159),
    };

    [GpuFact]
    public void ABaseTintAmountOfZero_GivesTheBytesOfTheShaderOfBefore_WhateverTheTarget()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            foreach (var kind in Kinds)
            foreach (bool viewQueue in Booleans)
            foreach (bool linear in Booleans)
            {
                string label = Key(mode, pbr, kind, viewQueue, linear);
                Color expected = FrozenNeutral(pbr, kind, linear);

                foreach (var target in new[] { BaseTarget, new Vector3(1000.0f, 0.0f, 3.0f), Vector3.Zero })
                {
                    Assert.Equal(expected, rig.DrawCentre(mode, pbr, kind, viewQueue, linear, target, 0.0f, Vector3.One, 0.0f, twelveArguments: false));
                }

                // The overload of 12 arguments (no base tint) gives the same bytes.
                Assert.True(expected == rig.DrawCentre(mode, pbr, kind, viewQueue, linear, BaseTarget, 0.0f, Vector3.One, 0.0f, twelveArguments: true), label);
            }
        });
    }

    [GpuFact]
    public void TheBaseTint_ModulatesTheTexel_OnEveryPath()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            foreach (var kind in Kinds)
            foreach (bool viewQueue in Booleans)
            foreach (float amount in new[] { 0.0f, 0.5f, 1.0f })
            {
                string label = $"{Key(mode, pbr, kind, viewQueue, false)}, amount={amount}";
                Color actual = rig.DrawCentre(mode, pbr, kind, viewQueue, false, BaseTarget, amount, Vector3.One, 0.0f, twelveArguments: false);

                AssertPixel(kind, Expected(pbr, BaseTarget, amount, Vector3.One, 0.0f, false), actual, label);
                // The alpha is not touched: the bytes of the alpha are those of the neutral draw.
                Assert.True(FrozenNeutral(pbr, kind, false).A == actual.A, $"{label}: alpha {actual.A}");
            }
        });
    }

    [GpuFact]
    public void ATargetAboveOne_BrightensTheTexel_BeyondTheModulationColour()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var gain = new Vector3(1.5f, 1.2f, 2.0f);
            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            {
                Vector3 modulation = pbr ? PbrBaseColor * MeshColor : MeshColor;
                Color actual = rig.DrawCentre(mode, pbr, Kind.Opaque, false, false, gain, 1.0f, Vector3.One, 0.0f, twelveArguments: false);

                AssertPixel(Kind.Opaque, Texel * gain, actual, $"{mode}, pbr={pbr}");
                Vector3 untinted = Texel * modulation;
                Vector4 value = actual.ToVector4();
                Assert.True(value.X > untinted.X + 0.1f && value.Y > untinted.Y + 0.1f && value.Z > untinted.Z + 0.1f,
                    $"{mode}, pbr={pbr}: {actual} is not brighter than the texel times the modulation colour {untinted * 255.0f}");
            }
        });
    }

    [GpuFact]
    public void TheBaseTint_MixesBeforeTheDecoding_InLinearColour()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            foreach (var kind in Kinds)
            foreach (bool viewQueue in Booleans)
            {
                string label = $"{Key(mode, pbr, kind, viewQueue, true)}, amount=0.5";
                Color actual = rig.DrawCentre(mode, pbr, kind, viewQueue, true, BaseTarget, 0.5f, Vector3.One, 0.0f, twelveArguments: false);

                Vector3 mixedBeforeDecoding = Expected(pbr, BaseTarget, 0.5f, Vector3.One, 0.0f, true);
                AssertPixel(kind, mixedBeforeDecoding, actual, label);

                // The case tells a mix before the decoding from a mix after it, or from a decoded target.
                Vector3 modulation = pbr ? PbrBaseColor * MeshColor : MeshColor;
                Vector3 mixedAfterDecoding = Vector3.Lerp(Decode(Texel * modulation), Decode(Texel * BaseTarget), 0.5f);
                Vector3 decodedTarget = Decode(Texel * Vector3.Lerp(modulation, Decode(BaseTarget), 0.5f));
                Assert.True(MaxDifference(mixedBeforeDecoding, mixedAfterDecoding) > 3.0f * SkinnedGpuScene.Step, label);
                Assert.True(MaxDifference(mixedBeforeDecoding, decodedTarget) > 3.0f * SkinnedGpuScene.Step, label);
            }
        });
    }

    [GpuFact]
    public void TheBaseTintComesFirst_ThenTheTintOfTheFinalColour()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            foreach (var kind in Kinds)
            foreach (bool viewQueue in Booleans)
            foreach (bool linear in Booleans)
            {
                string label = Key(mode, pbr, kind, viewQueue, linear);
                Color actual = rig.DrawCentre(mode, pbr, kind, viewQueue, linear, BaseTarget, 0.5f, FinalTarget, 0.5f, twelveArguments: false);

                // lerp(texel * lerp(m, Tb, ab), Tf, af), the final tint before the premultiplication of a blended mesh.
                AssertPixel(kind, Expected(pbr, BaseTarget, 0.5f, FinalTarget, 0.5f, linear), actual, label);

                // The order of the two tints is observable here: a base tint added to the final colour, after the final tint, gives another colour.
                Vector3 modulation = pbr ? PbrBaseColor * MeshColor : MeshColor;
                Vector3 baseTintAfterTheFinalTint = Vector3.Lerp(Decoded(Texel * modulation, linear), Decoded(FinalTarget, linear), 0.5f)
                    + 0.5f * Texel * (BaseTarget - modulation);
                Assert.True(MaxDifference(Expected(pbr, BaseTarget, 0.5f, FinalTarget, 0.5f, linear), baseTintAfterTheFinalTint) > 3.0f * SkinnedGpuScene.Step, label);
            }
        });
    }

    [GpuFact]
    public void ABaseTintedComponent_DoesNotChangeTheNextOne()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            // Two small quads side by side: the left one tinted, the right one not, drawn in this order by the same flush.
            var left = SkinnedGpuScene.Quad(rig.Device, 2.0f);
            var right = SkinnedGpuScene.Quad(rig.Device, 2.0f);
            left.Texture = rig.Mesh.Texture;
            right.Texture = rig.Mesh.Texture;
            left.ImportedMaterial = Material(Kind.Opaque);
            right.ImportedMaterial = Material(Kind.Opaque);
            var leftModel = new RiggedModel { Meshes = new[] { left } };
            var rightModel = new RiggedModel { Meshes = new[] { right } };

            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            {
                SkinnedGpuScene.Begin(rig.Device, rig.Target);
                rig.Renderer.AddMesh(leftModel, Matrix.CreateTranslation(-3.0f, 0.0f, 0.0f), new SkinnedGpuScene.Pose(), mode, true, true, null,
                    pbr ? Rig.PbrMaterial() : null, Vector3.One, 0.0f, null, 1.0f, BaseTarget, 1.0f);
                rig.Renderer.AddMesh(rightModel, Matrix.CreateTranslation(3.0f, 0.0f, 0.0f), new SkinnedGpuScene.Pose(), mode, true, true, null,
                    pbr ? Rig.PbrMaterial() : null);
                rig.Submit(rig.DisplayFrame, new RenderStats(), viewQueue: false);

                var tinted = SkinnedGpuScene.ReadPixel(rig.Device, rig.Target, 8, Size / 2);
                var plain = SkinnedGpuScene.ReadPixel(rig.Device, rig.Target, 24, Size / 2);
                AssertPixel(Kind.Opaque, Texel * BaseTarget, tinted, $"{mode}, pbr={pbr}, tinted component");
                AssertPixel(Kind.Opaque, Expected(pbr, Vector3.One, 0.0f, Vector3.One, 0.0f, false), plain, $"{mode}, pbr={pbr}, component after the tinted one");
            }
        });
    }

    [GpuFact]
    public void TheConstants_AreNeutral_AfterAFlush_AndAfterClearingTheTransparentMeshes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var shader = (ShaderWrapper)typeof(SkinnedMeshRendererComponent)
                .GetField("_shader", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(rig.Renderer)!;

            foreach (bool viewQueue in Booleans)
            {
                rig.DrawCentre(SkinningModeSelection.LinearBlend, false, Kind.Opaque, viewQueue, false, BaseTarget, 1.0f, Vector3.One, 0.0f, twelveArguments: false);
                AssertNeutralConstants(shader, $"after a flush, viewQueue={viewQueue}");
            }

            shader.SetParameter(ShaderParameterNames.SkinnedBaseTintColor, BaseTarget);
            shader.SetParameter(ShaderParameterNames.SkinnedBaseTintAmount, 1.0f);
            rig.Renderer.ClearTransparentMeshes();
            AssertNeutralConstants(shader, "after ClearTransparentMeshes");
        });
    }

    [GpuFact]
    public void TheImmediateDraw_IsNotBaseTinted_EvenWhenTheEffectWasLeftTinted()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            var effect = GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.SkinEffectContentName);
            var shader = new ShaderWrapper(effect);
            var frame = SkinnedGpuScene.Frame();
            var context = new RenderContext
            {
                Device = device,
                Frame = frame,
                Lighting = new LightingContext { AmbientColor = Vector3.One },
                Stats = new RenderStats(),
            };
            new ShaderBindCache().BindGlobals(shader, in context);
            new LitDiffuseMaterial { AmbientColor = Vector3.One, DiffuseColor = Color.White }.Bind(shader, in context, Matrix.Identity);
            shader.SetParameter(ShaderParameterNames.SkinnedBaseTintColor, BaseTarget);
            shader.SetParameter(ShaderParameterNames.SkinnedBaseTintAmount, 1.0f);

            using var texture = new Texture2D(device, 1, 1);
            texture.SetData(new[] { TexelBytes });
            var mesh = SkinnedGpuScene.Quad(device, 100.0f);
            mesh.Texture = texture;
            mesh.ImportedMaterial = Material(Kind.Opaque);
            var model = new RiggedModel { Effect = effect, Meshes = new[] { mesh } };
            model.GlobalShaderMatrixs[0] = Matrix.CreateTranslation(0.0f, 0.0f, -SkinnedGpuScene.Distance);
            foreach (var mode in new[] { SkinningMode.LinearBlend, SkinningMode.DualQuaternion })
            {
                model.SkinningMode = mode;
                SkinnedGpuScene.Begin(device, target);
                model.Draw(device, Matrix.Identity, frame.ViewProjection);
                AssertPixel(Kind.Opaque, Texel * MeshColor, SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2), $"immediate {mode}");
            }
        });
    }

    private static void AssertNeutralConstants(ShaderWrapper shader, string label)
    {
        Assert.True(Vector3.One == shader.GetParameter(ShaderParameterNames.SkinnedBaseTintColor).GetValueVector3(), $"{label}: colour");
        Assert.True(0.0f == shader.GetParameter(ShaderParameterNames.SkinnedBaseTintAmount).GetValueSingle(), $"{label}: amount");
    }

    /// <summary>The colour of the pixel before the premultiplication: <c>lerp(texel * lerp(m, Tb, ab), Tf, af)</c>, decoded when the colour is linear.</summary>
    private static Vector3 Expected(bool pbr, Vector3 baseTarget, float baseAmount, Vector3 finalTarget, float finalAmount, bool linear)
    {
        Vector3 modulation = pbr ? PbrBaseColor * MeshColor : MeshColor;
        Vector3 modulated = Texel * Vector3.Lerp(modulation, baseTarget, baseAmount);
        return Vector3.Lerp(Decoded(modulated, linear), Decoded(finalTarget, linear), finalAmount);
    }

    private static Vector3 Decoded(Vector3 value, bool linear) => linear ? Decode(value) : value;

    private static Vector3 Decode(Vector3 value) => new(MathF.Pow(value.X, 2.2f), MathF.Pow(value.Y, 2.2f), MathF.Pow(value.Z, 2.2f));

    private static float MaxDifference(Vector3 left, Vector3 right)
    {
        Vector3 difference = new(MathF.Abs(left.X - right.X), MathF.Abs(left.Y - right.Y), MathF.Abs(left.Z - right.Z));
        return MathF.Max(difference.X, MathF.Max(difference.Y, difference.Z));
    }

    private static void AssertPixel(Kind kind, Vector3 shaderColour, Color actual, string label)
    {
        Vector4 background = BackgroundBytes.ToVector4();
        var backgroundRgb = new Vector3(background.X, background.Y, background.Z);
        Vector3 expected = kind == Kind.Blend
            ? shaderColour * Alpha + backgroundRgb * (1.0f - Alpha)
            : shaderColour;
        Vector4 value = actual.ToVector4();
        Assert.True(
            SkinnedGpuScene.Near(expected.X, value.X) && SkinnedGpuScene.Near(expected.Y, value.Y) && SkinnedGpuScene.Near(expected.Z, value.Z),
            $"{label}: expected RGB {expected * 255.0f} but was {actual}");
    }

    private static string Key(SkinningModeSelection mode, bool pbr, Kind kind, bool viewQueue, bool linear)
        => $"{mode}|pbr={pbr}|{kind}|view={viewQueue}|linear={linear}";

    private static Vector3 ToRgb(Color color)
    {
        Vector4 value = color.ToVector4();
        return new Vector3(value.X, value.Y, value.Z);
    }

    private static RiggedModelMaterial Material(Kind kind) => kind switch
    {
        Kind.Legacy => null,
        Kind.Opaque => new RiggedModelMaterial
        {
            AlphaMode = RiggedMaterialAlphaMode.Opaque,
            BaseColorFactor = Vector4.One,
        },
        _ => new RiggedModelMaterial
        {
            AlphaMode = RiggedMaterialAlphaMode.Blend,
            BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, Alpha),
        },
    };

    /// <summary>The renderer, a 32 x 32 target, a quad of the known texel, and the two frames (display and linear colour).</summary>
    private sealed class Rig : IDisposable
    {
        private readonly Game _game;
        private readonly RenderTarget2D _target;
        private readonly Texture2D _texture;

        public Rig()
        {
            _game = GpuDeviceHost.Instance.Game;
            Device = GpuDeviceHost.Instance.GraphicsDevice;
            _target = new RenderTarget2D(Device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            _texture = new Texture2D(Device, 1, 1);
            _texture.SetData(new[] { TexelBytes });
            Renderer = new SkinnedMeshRendererComponent(_game);
            Renderer.Initialize();
            Renderer.MountShaders(new AssetContentManager());
            Mesh = SkinnedGpuScene.Quad(Device, 100.0f);
            Mesh.Texture = _texture;
            Model = new RiggedModel { Meshes = new[] { Mesh } };
            var lighting = new LightingContext { AmbientColor = Vector3.One };
            DisplayFrame = SkinnedGpuScene.Frame() with { Lighting = lighting };
            LinearFrame = DisplayFrame with { Environment = DisplayFrame.Environment with { LinearColorActive = true } };
        }

        public GraphicsDevice Device { get; }

        public SkinnedMeshRendererComponent Renderer { get; }

        public RiggedModel.RiggedModelMesh Mesh { get; }

        public RiggedModel Model { get; }

        public RenderFrame DisplayFrame { get; }

        public RenderFrame LinearFrame { get; }

        public RenderTarget2D Target => _target;

        public void Dispose()
        {
            _game.Components.Remove(Renderer);
            Renderer.Dispose();
            _texture.Dispose();
            _target.Dispose();
        }

        public static LitPbrMaterial PbrMaterial() => new() { BaseColor = PbrBaseColorBytes };

        public void Submit(RenderFrame frame, RenderStats stats, bool viewQueue)
        {
            if (viewQueue)
            {
                var queue = new ViewTransparentQueue();
                Renderer.FlushForView(in frame, stats, queue);
                queue.Draw(Device, in frame, stats);
            }
            else
            {
                Renderer.Flush(in frame, stats);
            }
        }

        /// <summary>Draws the whole-target quad once and returns the central pixel.</summary>
        public Color DrawCentre(
            SkinningModeSelection mode,
            bool pbr,
            Kind kind,
            bool viewQueue,
            bool linear,
            Vector3 baseTarget,
            float baseAmount,
            Vector3 finalTarget,
            float finalAmount,
            bool twelveArguments)
        {
            Mesh.ImportedMaterial = Material(kind);
            SkinnedGpuScene.Begin(Device, _target);
            var previousBlend = Device.BlendState;
            var previousDepth = Device.DepthStencilState;
            var material = pbr ? PbrMaterial() : null;
            if (twelveArguments)
            {
                Renderer.AddMesh(Model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, material,
                    finalTarget, finalAmount, null, 1.0f);
            }
            else
            {
                Renderer.AddMesh(Model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, material,
                    finalTarget, finalAmount, null, 1.0f, baseTarget, baseAmount);
            }

            Submit(linear ? LinearFrame : DisplayFrame, new RenderStats(), viewQueue);
            Assert.Same(previousBlend, Device.BlendState);
            Assert.Same(previousDepth, Device.DepthStencilState);
            return SkinnedGpuScene.ReadPixel(Device, _target, Size / 2, Size / 2);
        }
    }
}
