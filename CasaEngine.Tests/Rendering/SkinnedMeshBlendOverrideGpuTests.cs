using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0295 on a real device: a component that sets <see cref="SkinnedMeshComponent.BlendModeOverride"/> draws its opaque, masked and
/// legacy primitives in the transparent queue, in the blend mode it asks (<c>dst * (1 - c) + rgb * c</c>, <c>dst + rgb * c</c> bounded at 1,
/// <c>dst - rgb * c</c> bounded at 0, with c = alpha * opacity); a primitive already <c>BLEND</c> in the asset keeps its own mode and only
/// takes the opacity (P1, option (a)); without a mode nothing changes; a blended component leaves the depth pre-pass and casts no shadow.
/// The target is 8-bit, the lighting a white ambient and no light, so the shader colour is the vertex colour. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshBlendOverrideGpuTests
{
    private const int Size = SkinnedGpuScene.Size;

    // The coverage of a primitive before the opacity: the vertex alpha of the quads of the first test, the factor of the BLEND material of the second.
    private const float VertexAlpha = 0.8f;
    private const float SourceBlendAlpha = 0.5f;

    private static readonly Vector3 MeshColor = SkinnedGpuScene.MeshColor;
    private static readonly Color BackgroundBytes = SkinnedGpuScene.BackgroundBytes;

    private enum Kind
    {
        Legacy,
        Opaque,
        Mask,
        Blend,
    }

    private static readonly RiggedMaterialBlendMode[] Modes =
    {
        RiggedMaterialBlendMode.Alpha,
        RiggedMaterialBlendMode.Additive,
        RiggedMaterialBlendMode.Subtractive,
    };

    [GpuFact]
    public void ADrawnJointChild_BlendsAtItsSubmittedPositionThroughTheSharedQueue()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var guard = new GraphicsStateGuard(device);
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var source = RenderInterpolationDrawPathTests.CreatePlacementSource();
                source.LocalPosition = new Vector3(0f, -0.25f, -SkinnedGpuScene.Distance);
                var child = RenderInterpolationDrawPathTests.CreatePlacementSource();
                child.SkinnedMesh.RiggedModel.Meshes = [SkinnedGpuScene.Quad(device, 0.6f, VertexAlpha)];
                using var asset = child.SkinnedMesh;
                child.LocalPosition = new Vector3(0f, 0.25f, 2f);
                child.Opacity = 0.5f;
                child.BlendModeOverride = RiggedMaterialBlendMode.Subtractive;
                source.Owner.AddChild(child.Owner);
                RenderInterpolationDrawPathTests.SetSubmissionRenderer(child, renderer);
                var clock = RenderInterpolationDrawPathTests.StartPlacementSource(source);
                clock.Advance(0.25);
                source.SeekAnimation(1f);
                clock.Commit();
                clock.Advance(0.125);

                var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };
                int oldX = Size / 2;
                int drawnX = (int)new Viewport(frame.ViewportRect).Project(
                    new Vector3(MathF.Sqrt(2f), 0f, MathF.Sqrt(2f) - SkinnedGpuScene.Distance),
                    frame.Projection, frame.View, Matrix.Identity).X;
                int y = Size / 2;

                SkinnedGpuScene.Begin(device, target);
                DrawChild();
                Submit(renderer, device, frame, viewQueue: true);
                AssertBlended(RiggedMaterialBlendMode.Subtractive, VertexAlpha * child.Opacity,
                    SkinnedGpuScene.ReadPixel(device, target, oldX, y), "ordinary position");
                Assert.Equal(BackgroundBytes, SkinnedGpuScene.ReadPixel(device, target, drawnX, y));

                child.BindDrawnJointXZ(source, 1);
                SkinnedGpuScene.Begin(device, target);
                var queue = new ViewTransparentQueue();
                var stats = new RenderStats();
                DrawChild();
                renderer.FlushForView(in frame, stats, queue);

                // Submit again before the first queue is drawn: it still owns the original placement and material settings.
                child.ClearDrawnJointXZ();
                child.Opacity = 1f;
                DrawChild();
                queue.Draw(device, in frame, stats);
                Color attached = SkinnedGpuScene.ReadPixel(device, target, drawnX, y);
                AssertBlended(RiggedMaterialBlendMode.Subtractive, VertexAlpha * 0.5f, attached, "drawn joint position");
                Assert.Equal(BackgroundBytes, SkinnedGpuScene.ReadPixel(device, target, oldX, y));

                SkinnedGpuScene.Begin(device, target);
                Submit(renderer, device, frame, viewQueue: true);
                AssertBlended(RiggedMaterialBlendMode.Subtractive, VertexAlpha,
                    SkinnedGpuScene.ReadPixel(device, target, oldX, y), "second submission");

                child.LocalPosition = new Vector3(MathF.Sqrt(2f), 0.25f, MathF.Sqrt(2f));
                child.Opacity = 0.5f;
                SkinnedGpuScene.Begin(device, target);
                DrawChild();
                Submit(renderer, device, frame, viewQueue: true);
                Assert.Equal(SkinnedGpuScene.ReadPixel(device, target, drawnX, y), attached);

                void DrawChild()
                {
                    clock.OpenRenderScope();
                    try
                    {
                        child.Draw(0f);
                    }
                    finally
                    {
                        clock.CloseRenderScope();
                    }
                }
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    [GpuFact]
    public void SkinnedSubmissions_AllocateNothingAfterWarmup_OnBothDrawPaths()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            const int batchSize = 128;
            const int batches = 8;
            var game = GpuDeviceHost.Instance.Game;
            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var source = RenderInterpolationDrawPathTests.CreatePlacementSource();
                var child = RenderInterpolationDrawPathTests.CreatePlacementSource();
                child.LocalPosition = new Vector3(0f, 0.25f, 2f);
                source.Owner.AddChild(child.Owner);
                RenderInterpolationDrawPathTests.SetSubmissionRenderer(child, renderer);
                var clock = RenderInterpolationDrawPathTests.StartPlacementSource(source);
                var frame = SkinnedGpuScene.Frame();
                var stats = new RenderStats();
                var queue = new ViewTransparentQueue();
                foreach (bool bound in new[] { false, true })
                {
                    if (bound)
                    {
                        child.BindDrawnJointXZ(source, 1);
                    }

                    for (int batch = 0; batch < 2; batch++)
                    {
                        PoseBatch(batch);
                        DrawBatch();
                        DrainBatch();
                    }

                    long bytes = 0;
                    for (int batch = 0; batch < batches; batch++)
                    {
                        PoseBatch(batch);
                        long before = AllocationWindow.Start();
                        DrawBatch();
                        bytes += GC.GetAllocatedBytesForCurrentThread() - before;
                        DrainBatch();
                    }
                    Assert.True(bytes == 0, $"{(bound ? "Bound" : "Ordinary")} draws allocated {bytes} bytes in {batchSize * batches} submissions.");
                }

                void PoseBatch(int batch)
                {
                    source.SeekAnimation(batch % 2);
                    source.LocalPosition = new Vector3(batch, 0f, 0f);
                    child.LocalPosition = new Vector3(batch, 0.25f, 2f);
                    clock.Commit();
                }

                void DrawBatch()
                {
                    for (int i = 0; i < batchSize; i++)
                    {
                        clock.OpenRenderScope();
                        child.Draw(0f);
                        clock.CloseRenderScope();
                        clock.Advance(clock.NominalStepSeconds / batchSize);
                    }
                }

                void DrainBatch()
                {
                    queue.RetainSkinnedShadowCasters = true;
                    renderer.FlushForView(in frame, stats, queue);
                    queue.Clear();
                }
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    [GpuFact]
    public void AComponentMode_BlendsOpaqueMaskedAndLegacyPrimitives_ByTheRuleOfEachMode()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var mesh = SkinnedGpuScene.Quad(device, 100.0f, VertexAlpha);
                var model = new RiggedModel { Meshes = new[] { mesh } };
                var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };

                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (bool pbr in new[] { false, true })
                foreach (var kind in new[] { Kind.Legacy, Kind.Opaque, Kind.Mask })
                foreach (bool viewQueue in new[] { false, true })
                foreach (var blendMode in Modes)
                foreach (float opacity in new[] { 1.0f, 0.5f })
                {
                    mesh.ImportedMaterial = Material(kind);
                    SkinnedGpuScene.Begin(device, target);
                    var previousBlend = device.BlendState;
                    var previousDepth = device.DepthStencilState;
                    renderer.AddMesh(model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, pbr ? new LitPbrMaterial() : null,
                        Vector3.One, 0.0f, blendMode, opacity);
                    Submit(renderer, device, frame, viewQueue);

                    Assert.Same(previousBlend, device.BlendState);
                    Assert.Same(previousDepth, device.DepthStencilState);
                    AssertBlended(blendMode, VertexAlpha * opacity, SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2),
                        $"{mode}, pbr={pbr}, {kind}, viewQueue={viewQueue}, {blendMode}, opacity={opacity}");
                }
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    [GpuFact]
    public void ASourceBlendPrimitive_KeepsItsOwnMode_AndOnlyTakesTheOpacity()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var mesh = SkinnedGpuScene.Quad(device, 100.0f);
                var model = new RiggedModel { Meshes = new[] { mesh } };
                var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };

                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (bool pbr in new[] { false, true })
                foreach (bool viewQueue in new[] { false, true })
                foreach (var sourceMode in Modes)
                foreach (var componentMode in Modes)
                foreach (float opacity in new[] { 1.0f, 0.5f })
                {
                    mesh.ImportedMaterial = new RiggedModelMaterial
                    {
                        AlphaMode = RiggedMaterialAlphaMode.Blend,
                        BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, SourceBlendAlpha),
                        BlendMode = sourceMode,
                    };
                    SkinnedGpuScene.Begin(device, target);
                    renderer.AddMesh(model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, pbr ? new LitPbrMaterial() : null,
                        Vector3.One, 0.0f, componentMode, opacity);
                    Submit(renderer, device, frame, viewQueue);

                    // The mode of the asset wins; the opacity multiplies its alpha.
                    AssertBlended(sourceMode, SourceBlendAlpha * opacity, SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2),
                        $"{mode}, pbr={pbr}, viewQueue={viewQueue}, source {sourceMode}, component {componentMode}, opacity={opacity}");
                }
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    [GpuFact]
    public void WithoutAMode_TheOpacityChangesNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var mesh = SkinnedGpuScene.Quad(device, 100.0f, VertexAlpha);
                var model = new RiggedModel { Meshes = new[] { mesh } };
                var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };

                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (bool pbr in new[] { false, true })
                foreach (var kind in new[] { Kind.Legacy, Kind.Opaque, Kind.Mask, Kind.Blend })
                foreach (bool viewQueue in new[] { false, true })
                {
                    mesh.ImportedMaterial = Material(kind);

                    SkinnedGpuScene.Begin(device, target);
                    renderer.AddMesh(model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, pbr ? new LitPbrMaterial() : null);
                    Submit(renderer, device, frame, viewQueue);
                    var without = SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2);

                    SkinnedGpuScene.Begin(device, target);
                    renderer.AddMesh(model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, pbr ? new LitPbrMaterial() : null,
                        Vector3.One, 0.0f, null, 0.3f);
                    Submit(renderer, device, frame, viewQueue);
                    var withOpacity = SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2);

                    Assert.True(without == withOpacity, $"{mode}, pbr={pbr}, {kind}, viewQueue={viewQueue}: {without} then {withOpacity}");
                }
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    [GpuFact]
    public void ATintAndAMode_Combine_WithTheTintBeforeThePremultiplication()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var mesh = SkinnedGpuScene.Quad(device, 100.0f);
                mesh.ImportedMaterial = Material(Kind.Opaque);
                var model = new RiggedModel { Meshes = new[] { mesh } };
                var frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };
                var tint = new Vector3(0.1f, 0.9f, 0.5f);
                const float amount = 0.5f;
                const float opacity = 0.5f;

                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (bool pbr in new[] { false, true })
                foreach (var blendMode in Modes)
                {
                    SkinnedGpuScene.Begin(device, target);
                    renderer.AddMesh(model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, pbr ? new LitPbrMaterial() : null,
                        tint, amount, blendMode, opacity);
                    Submit(renderer, device, frame, viewQueue: true);

                    AssertBlended(blendMode, opacity, SkinnedGpuScene.ReadPixel(device, target, Size / 2, Size / 2),
                        $"{mode}, pbr={pbr}, {blendMode}", Vector3.Lerp(MeshColor, tint, amount));
                }
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    [GpuFact]
    public void ABlendedComponent_LeavesTheDepthPrepass_AndCastsNoShadow()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var game = GpuDeviceHost.Instance.Game;
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var target = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            using var depth = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            using var atlas = new RenderTarget2D(device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var renderer = new SkinnedMeshRendererComponent(game);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                var mesh = SkinnedGpuScene.Quad(device, 100.0f);
                mesh.ImportedMaterial = Material(Kind.Opaque);
                var model = new RiggedModel { Meshes = new[] { mesh } };
                var plainFrame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };
                var shadows = new ForwardShadowResources { ShadowMapAtlas = atlas };
                shadows.AddVisibleLight(new ShadowLight(ShadowLightType.Directional, 0, plainFrame.ViewProjection,
                    new Rectangle(0, 0, Size, Size), 0.0f, 0.0f));

                foreach (var mode in new[] { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion })
                foreach (bool blended in new[] { false, true })
                {
                    // The depth pre-pass.
                    var prepass = new SceneDepthPrepass();
                    SkinnedGpuScene.Begin(device, target);
                    Assert.True(prepass.Activate(device, depth));
                    var frame = plainFrame with { SceneDepth = prepass };
                    renderer.AddMesh(model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, null,
                        Vector3.One, 0.0f, blended ? RiggedMaterialBlendMode.Additive : null, 1.0f);
                    renderer.Flush(in frame, new RenderStats());
                    prepass.Deactivate();
                    device.SetRenderTarget(null);
                    var depthValues = new float[Size * Size];
                    depth.GetData(depthValues);
                    bool written = depthValues[(Size / 2) * Size + Size / 2] != SceneDepthPrepass.BackgroundDepth;
                    Assert.Equal(!blended, written);

                    // The shadow of the directional light.
                    SkinnedGpuScene.Begin(device, target);
                    device.SetRenderTarget(atlas);
                    device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1.0f, 0);
                    device.SetRenderTarget(target);
                    renderer.AddMesh(model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, null, null,
                        Vector3.One, 0.0f, blended ? RiggedMaterialBlendMode.Additive : null, 1.0f);
                    var context = new RenderContext { Device = device, Frame = plainFrame, Stats = new RenderStats(), Shadows = shadows };
                    renderer.DrawShadowCasters(in context);
                    renderer.Flush(in plainFrame, new RenderStats());
                    device.SetRenderTarget(null);
                    var shadowValues = new float[Size * Size];
                    atlas.GetData(shadowValues);
                    bool casts = shadowValues[(Size / 2) * Size + Size / 2] < 0.999f;
                    Assert.Equal(!blended, casts);
                }
            }
            finally
            {
                game.Components.Remove(renderer);
                renderer.Dispose();
            }
        });
    }

    private static void Submit(SkinnedMeshRendererComponent renderer, GraphicsDevice device, RenderFrame frame, bool viewQueue)
    {
        var stats = new RenderStats();
        if (viewQueue)
        {
            var queue = new ViewTransparentQueue();
            renderer.FlushForView(in frame, stats, queue);
            queue.Draw(device, in frame, stats);
        }
        else
        {
            renderer.Flush(in frame, stats);
        }
    }

    private static void AssertBlended(RiggedMaterialBlendMode blendMode, float coverage, Color actual, string label)
        => AssertBlended(blendMode, coverage, actual, label, MeshColor);

    private static void AssertBlended(RiggedMaterialBlendMode blendMode, float coverage, Color actual, string label, Vector3 colour)
    {
        Vector4 background = BackgroundBytes.ToVector4();
        var backgroundRgb = new Vector3(background.X, background.Y, background.Z);
        Vector3 premultiplied = colour * coverage;
        Vector3 expected;
        float expectedAlpha;
        switch (blendMode)
        {
            case RiggedMaterialBlendMode.Additive:
                expected = Vector3.Min(backgroundRgb + premultiplied, Vector3.One);
                expectedAlpha = background.W;
                break;
            case RiggedMaterialBlendMode.Subtractive:
                expected = Vector3.Max(backgroundRgb - premultiplied, Vector3.Zero);
                expectedAlpha = background.W;
                break;
            default:
                // BlendState.AlphaBlend on a premultiplied output.
                expected = premultiplied + backgroundRgb * (1.0f - coverage);
                expectedAlpha = coverage + background.W * (1.0f - coverage);
                break;
        }

        Vector4 value = actual.ToVector4();
        Assert.True(SkinnedGpuScene.Near(expected.X, value.X) && SkinnedGpuScene.Near(expected.Y, value.Y) && SkinnedGpuScene.Near(expected.Z, value.Z),
            $"{label}: expected RGB {expected * 255.0f} but was {actual}");
        Assert.True(SkinnedGpuScene.Near(expectedAlpha, value.W), $"{label}: expected alpha {expectedAlpha * 255.0f} but was {actual.A}");
        if (blendMode != RiggedMaterialBlendMode.Alpha)
        {
            // The target alpha is kept exactly (ADR-0292), not only within the tolerance.
            Assert.Equal(BackgroundBytes.A, actual.A);
        }
    }

    private static RiggedModelMaterial Material(Kind kind) => kind switch
    {
        Kind.Legacy => null,
        Kind.Opaque => new RiggedModelMaterial
        {
            AlphaMode = RiggedMaterialAlphaMode.Opaque,
            BaseColorFactor = Vector4.One,
        },
        Kind.Mask => new RiggedModelMaterial
        {
            AlphaMode = RiggedMaterialAlphaMode.Mask,
            AlphaCutoff = 0.5f,
            BaseColorFactor = Vector4.One,
        },
        _ => new RiggedModelMaterial
        {
            AlphaMode = RiggedMaterialAlphaMode.Blend,
            BaseColorFactor = new Vector4(1.0f, 1.0f, 1.0f, SourceBlendAlpha),
        },
    };
}
