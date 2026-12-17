using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

[Collection(GpuDeviceCollection.Name)]
public sealed class VisualEffectPreviewOpeningGpuTests
{
    [GpuFact]
    public void TheCataloguedEffectFramesVisibleGeometryRatherThanTheStandInOrAZeroScaleMesh()
    {
        WithSample((viewport, sample, standInId) =>
        {
            string path = Path.Combine(sample, "Effects", "HandSparkPreview.vfx");
            string original = File.ReadAllText(path);
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(original));
            var mesh = Assert.IsType<VisualEffectMeshElement>(effect.Elements[0]);
            var origin = new BoundingBox(new Vector3(-1), Vector3.One);

            Assert.True(viewport.Start(effect));
            Assert.Equal(VisualEffectPreviewState.Degraded, viewport.Assessment.State);
            Assert.Equal(origin, viewport.GetFocusBounds());
            viewport.Open(effect);
            Assert.True(viewport.Playback.IsPaused);
            Assert.True(viewport.Playback.StepIndex > 0);
            Assert.NotEqual(origin, viewport.GetFocusBounds());
            Assert.Contains("First visible", viewport.OpeningNote);
            Assert.Equal("$actor", mesh.Anchor.Target);

            viewport.SetStandIn(standInId);
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.True(viewport.Playback.IsPaused);
            Assert.NotEqual(viewport.StandIn!.GetBoundingBox(), viewport.GetFocusBounds());

            mesh.Anchor.Bone = "missing-bone";
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Degraded, viewport.Assessment.State);
            Assert.Contains(viewport.Assessment.Problems, problem => problem.Contains("missing-bone"));
            mesh.Anchor.Bone = "mixamorig:LeftHand";
            effect.DurationSeconds = 5;
            foreach (var element in effect.Elements)
            {
                element.StartSeconds = 4;
            }

            viewport.Open(effect);
            Assert.True(viewport.Playback.HasEffect);
            Assert.True(viewport.Playback.IsPaused);
            Assert.Equal(2, viewport.Playback.ElapsedSeconds);
            Assert.Equal(origin, viewport.GetFocusBounds());
            Assert.Contains("Play continues", viewport.OpeningNote);
            Assert.Equal(original, File.ReadAllText(path));
        });
    }

    [GpuFact]
    public void TheCataloguedSoldierFadeBlendsTheOpaqueSoldierWithoutAnExplicitBlendTrack()
    {
        WithSample((viewport, sample, standInId) =>
        {
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, "Effects", "SoldierFade.vfx"))));
            Assert.DoesNotContain(Assert.Single(effect.Elements).Tracks, track => track.Property == VisualEffectProperty.Blend);
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Blocked, viewport.Assessment.State);

            viewport.SetStandIn(standInId);
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            Assert.True(viewport.Playback.IsPaused);
            var soldier = Assert.Single(Assert.Single(viewport.StandIn!.Children).Children);
            var mesh = Assert.IsType<SkinnedMeshComponent>(soldier.RootComponent);
            var opaquePrimitives = mesh.SkinnedMesh.RiggedModel.Meshes
                .Where(primitive => !SkinnedMaterialCoverage.Resolve(primitive, mesh.Material, mesh.PbrMaterial).IsBlend)
                .ToArray();
            Assert.NotEmpty(opaquePrimitives);
            Assert.All(opaquePrimitives, primitive =>
                Assert.True(SkinnedMaterialCoverage.Resolve(primitive, mesh.Material, mesh.PbrMaterial, mesh.BlendModeOverride, mesh.Opacity).IsComponentBlend));

            float openingOpacity = mesh.Opacity;
            viewport.Playback.StepOnce();
            Assert.InRange(mesh.Opacity, 0.01f, openingOpacity - 0.001f);
            viewport.Playback.Stop();
            Assert.Equal(1f, mesh.Opacity);
            Assert.Null(mesh.BlendModeOverride);
        });
    }

    [GpuFact]
    public void TheSoldierFadeBlendsTheSameVisibleSurfaceAsExplicitNearestLayer()
    {
        WithSample((viewport, sample, standInId) =>
        {
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, "Effects", "SoldierFade.vfx"))));
            viewport.SetStandIn(standInId);
            viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Ready, viewport.Assessment.State);
            var soldier = Assert.Single(Assert.Single(viewport.StandIn!.Children).Children);
            var mesh = Assert.IsType<SkinnedMeshComponent>(soldier.RootComponent);
            var host = GpuDeviceHost.Instance;
            var device = host.GraphicsDevice;
            using var renderer = new SkinnedMeshRendererComponent(host.Game);
            using var target = new RenderTarget2D(device, 128, 128, false, SurfaceFormat.Color, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            var rendererField = typeof(SkinnedMeshComponent).GetField("_skinnedMeshRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var previousRenderer = rendererField.GetValue(mesh);
            try
            {
                renderer.Initialize();
                renderer.MountShaders(new AssetContentManager());
                rendererField.SetValue(mesh, renderer);
                var bounds = mesh.GetBoundingBox();
                var center = (bounds.Min + bounds.Max) * 0.5f;
                float radius = Vector3.Distance(center, bounds.Max);
                Assert.True(radius > 0f);
                var eye = center + Vector3.Normalize(new Vector3(1f, 0.25f, 2f)) * radius * 2.8f;
                var frame = new RenderFrame(Matrix.CreateLookAt(eye, center, Vector3.Up),
                    Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1f, radius * 0.1f, radius * 8f),
                    eye, new Rectangle(0, 0, target.Width, target.Height))
                {
                    Lighting = new LightingContext { AmbientColor = Vector3.One },
                };

                Color[] implicitFade = Draw();
                mesh.BlendModeOverride = RiggedMaterialBlendMode.Alpha;
                mesh.BlendLayering = SkinnedBlendLayering.AllLayers;
                Color[] allLayers = Draw();
                mesh.BlendLayering = SkinnedBlendLayering.NearestLayer;
                Color[] nearest = Draw();

                Assert.True(allLayers.Where((pixel, index) => pixel != nearest[index]).Count() > 25,
                    "The catalogued model must actually overlap itself in this view.");
                Assert.Equal(nearest, implicitFade);

                Color[] Draw()
                {
                    device.SetRenderTarget(target);
                    device.Clear(Color.CornflowerBlue);
                    mesh.Draw(0f);
                    renderer.Flush(in frame, new RenderStats());
                    device.SetRenderTarget(null);
                    var pixels = new Color[target.Width * target.Height];
                    target.GetData(pixels);
                    return pixels;
                }
            }
            finally
            {
                device.SetRenderTarget(null);
                rendererField.SetValue(mesh, previousRenderer);
                host.Game.Components.Remove(renderer);
            }
        });
    }

    private static void WithSample(Action<VisualEffectPreviewViewport, string, Guid> test)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root != null && !File.Exists(Path.Combine(root.FullName, "CasaEngine.MonoGame.sln")))
            {
                root = root.Parent;
            }

            Assert.NotNull(root);
            string sample = Path.Combine(root.FullName, "Projects", "SkinnedAnimationSample");
            var entries = Assert.IsType<JArray>(JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")))["asset_infos"]);
            var infos = entries.Cast<JObject>().Select(data =>
            {
                var info = new AssetInfo();
                info.Load(data);
                return info;
            }).ToDictionary(info => info.Id);
            var content = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, sample, id => infos.GetValueOrDefault(id)),
            };
            content.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
            AssetLoaderRegistry.RegisterLoaders(content);

            var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
            runtime.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(runtime, new GameComponentCollection());
            SetGameField(nameof(CasaEngineGame.PhysicsSystemComponent), new PhysicsSystemComponent(runtime));
            SetGameField(nameof(CasaEngineGame.AssetContentManager), content);

            using var viewport = new VisualEffectPreviewViewport(runtime);
            test(viewport, sample, infos.Values.Single(info => info.Name == "SoldierHierarchy").Id);

            void SetGameField(string property, object value)
                => typeof(CasaEngineGame).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(runtime, value);
        });
    }
}
