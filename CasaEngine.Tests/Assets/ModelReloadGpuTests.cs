using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.Scene;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Assets;

/// <summary>
/// ADR-0515: a reload gives the new instances of a static and of a skinned model to the components that show them, the mesh of
/// an effect (a static model component with an effect draw) and the mesh particles included, and frees the old ones.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ModelReloadGpuTests
{
    private static readonly Guid BoxId = Guid.Parse("5cbc44f3-ae47-429f-bc20-de1bc8ee9ae6");
    private static readonly Guid SoldierId = Guid.Parse("9c8d225a-99d2-4102-9fd2-b4e73ecba8cf");
    private static readonly Guid SoldierGeometryId = Guid.Parse("eb9e781c-76b4-434c-9ee2-b0d46900e7e1");

    [GpuFact]
    public void EveryUser_ShowsTheNewInstance_AndTheOldOnesAreFreed()
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);

            var box = new StaticModelComponent { StaticModelAssetId = BoxId, LocalPosition = new Vector3(1.0f, 2.0f, 3.0f) };
            box.MaterialOverrides.Add(new MaterialSlotOverride { SlotName = "Mesh", SlotIndex = 0, MaterialAssetId = Guid.NewGuid() });
            var chosen = box.MaterialOverrides[0].MaterialAssetId;
            var effect = new StaticModelComponent { StaticModelAssetId = BoxId, EffectDraw = new StaticModelEffectDraw() };
            var soldier = new SkinnedMeshComponent { SkinnedMeshAssetId = SoldierId };
            var particles = new ParticleSystemComponent { PlayOnStart = false };
            project.Enter(world, box, effect, soldier, particles);
            particles.SetParticleEffectAsset(MeshParticles());
            Assert.True(soldier.PlayAnimation("Soldier_Run", loop: true));
            soldier.Update(0.3f);
            int clip = soldier.CurrentAnimationIndex;

            StaticModel oldBox = box.StaticModel;
            SkinnedMesh oldSoldier = soldier.SkinnedMesh;
            RiggedModel oldGeometry = oldSoldier.RiggedModel;
            var oldBuffer = oldBox.Meshes[0].VertexBuffer;

            ModelAssetReloader.Reload(assets, new[] { BoxId, SoldierGeometryId }, new[] { world });

            Assert.NotSame(oldBox, box.StaticModel);
            Assert.Same(box.StaticModel, effect.StaticModel);
            Assert.Equal(new Vector3(1.0f, 2.0f, 3.0f), box.LocalPosition);
            Assert.Equal(chosen, Assert.Single(box.MaterialOverrides).MaterialAssetId);
            Assert.NotNull(effect.EffectDraw);
            Assert.Same(box.StaticModel.Meshes[0], Assert.IsType<StaticModelSubMeshComponent>(Assert.Single(box.Children)).ModelMesh);

            Assert.NotSame(oldSoldier, soldier.SkinnedMesh);
            Assert.NotSame(oldGeometry, soldier.SkinnedMesh.RiggedModel);
            Assert.Equal(clip, soldier.CurrentAnimationIndex);
            Assert.True(soldier.IsAnimationPlaying);
            Assert.Equal(0.0f, soldier.AnimationTimeSeconds);

            var emitter = Assert.Single(particles.RuntimeInstance.Emitters);
            Assert.Same(box.StaticModel.Meshes[0], Assert.Single(emitter.MeshResources.Parts).Mesh);

            Assert.Equal(0, assets.RetiredCount);
            Assert.True(oldBuffer.IsDisposed);
            Assert.False(box.StaticModel.Meshes[0].VertexBuffer.IsDisposed);
        });
    }

    [GpuFact]
    public void AnOldInstanceSomeoneStillHolds_IsFreedOnlyOnceGivenBack()
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            AssetHandle<StaticModel> held = assets.Acquire<StaticModel>(BoxId);
            held.Asset.Initialize(assets);
            var buffer = held.Asset.Meshes[0].VertexBuffer;

            ModelAssetReloader.Reload(assets, new[] { BoxId }, new[] { world });
            Assert.Equal(1, assets.RetiredCount);
            Assert.False(buffer.IsDisposed);

            held.Dispose();
            assets.CollectUnreferenced();
            Assert.Equal(0, assets.RetiredCount);
            Assert.True(buffer.IsDisposed);
        });
    }

    [GpuFact]
    public void AFileThatCannotBeLoaded_LeavesTheOldModelsInUse()
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            var box = new StaticModelComponent { StaticModelAssetId = BoxId };
            var soldier = new SkinnedMeshComponent { SkinnedMeshAssetId = SoldierId };
            project.Enter(world, box, soldier);
            StaticModel oldBox = box.StaticModel;
            SkinnedMesh oldSoldier = soldier.SkinnedMesh;
            var oldBuffer = oldBox.Meshes[0].VertexBuffer;

            File.WriteAllText(Path.Combine(project.Root, "Models", "Soldier.glb"), "not a model");

            Assert.ThrowsAny<Exception>(() => ModelAssetReloader.Reload(assets, new[] { BoxId, SoldierGeometryId }, new[] { world }));

            Assert.Same(oldBox, box.StaticModel);
            Assert.Same(oldSoldier, soldier.SkinnedMesh);
            Assert.False(oldBuffer.IsDisposed);
            Assert.Equal(0, assets.RetiredCount);
            using AssetHandle<StaticModel> current = assets.Acquire<StaticModel>(BoxId);
            Assert.Same(oldBox, current.Asset);
        });
    }

    private static ParticleEffectAsset MeshParticles()
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Name = "boxes", MaxParticles = 1, Looping = false };
        emitter.Renderer.RenderMode = ParticleRenderMode.Mesh;
        emitter.Renderer.ModelAssetId = BoxId;
        asset.Emitters.Add(emitter);
        return asset;
    }

    /// <summary>A temporary project with the box of one sample and the soldier of another.</summary>
    private sealed class ModelProject : IDisposable
    {
        private readonly Dictionary<Guid, AssetInfo> _infos = new();

        public string Root { get; } = Directory.CreateTempSubdirectory("casa-model-reload").FullName;

        public ModelProject()
        {
            string repository = LegacyCameraEntityDataTests.FindRepositoryRoot();
            Add(Path.Combine(repository, "Projects", "BufferedResolutionSample"), "box-", "Models", "Images");
            Add(Path.Combine(repository, "Projects", "SkinnedAnimationSample"), "Soldier", "Models");
        }

        private void Add(string source, string namePrefix, params string[] folders)
        {
            foreach (string folder in folders)
            {
                string destination = Directory.CreateDirectory(Path.Combine(Root, folder)).FullName;
                foreach (string file in Directory.GetFiles(Path.Combine(source, folder)))
                {
                    File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);
                }
            }

            JObject catalogue = JObject.Parse(File.ReadAllText(Path.Combine(source, "AssetInfos.json")));
            foreach (JToken entry in catalogue["asset_infos"]!)
            {
                string name = (string)entry["name"]!;
                if (name.StartsWith(namePrefix, StringComparison.Ordinal))
                {
                    var id = Guid.Parse((string)entry["id"]!);
                    _infos[id] = new AssetInfo(id) { Name = name, FileName = (string)entry["file_name"]! };
                }
            }
        }

        public AssetContentManager NewManager()
        {
            var manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, Root, id => _infos.GetValueOrDefault(id)),
            };
            manager.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
            AssetLoaderRegistry.RegisterLoaders(manager);
            return manager;
        }

        // A game that only has what the components read when they enter a world.
        public World NewWorld(AssetContentManager assets)
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
            SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), assets);
            var world = new World();
            SetBackingField(world, nameof(World.Game), game);
            return world;
        }

        public void Enter(World world, params SceneComponent[] components)
        {
            foreach (SceneComponent component in components)
            {
                var entity = new Entity { RootComponent = component };
                entity.InitializeWithWorld(world);
                world.Entities.Add(entity);
            }
        }

        private static void SetBackingField(object instance, string propertyName, object value)
            => instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);

        public void Dispose() => Directory.Delete(Root, true);
    }
}
