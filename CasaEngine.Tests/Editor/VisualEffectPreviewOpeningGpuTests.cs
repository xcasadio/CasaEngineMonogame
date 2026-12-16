using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

[Collection(GpuDeviceCollection.Name)]
public sealed class VisualEffectPreviewOpeningGpuTests
{
    [GpuFact]
    public void TheCataloguedEffectFramesVisibleGeometryRatherThanTheStandInOrAZeroScaleMesh()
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

            viewport.SetStandIn(infos.Values.Single(info => info.Name == "SoldierHierarchy").Id);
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

            void SetGameField(string property, object value)
                => typeof(CasaEngineGame).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(runtime, value);
        });
    }
}
