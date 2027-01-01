using CasaEngine.EditorServices.Animations;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Materials.Authoring;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.Scene;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
    private static readonly Guid SkeletonId = Guid.Parse("60695565-8ccf-4e25-b7fc-8fc4c1a8c4ba");
    private static readonly Guid IdleClipId = Guid.Parse("b9da5c5a-cfbd-41fb-a001-3aeccdaa6698");
    private static readonly Guid RunClipId = Guid.Parse("4eb14b7a-d5a4-4f30-a51b-285bce24ea9d");
    private static readonly Guid WalkClipId = Guid.Parse("55fed703-904e-4056-9563-76647a95f926");
    private static readonly Guid ImageId = Guid.Parse("8ed1c091-cca6-4150-a98d-ab9fabb27190");
    private static readonly Guid MaterialId = Guid.Parse("1fb5d6a9-c54d-4491-a89e-dbdc873d9950");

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

    [GpuFact]
    public void ASkeletonAlone_ReloadsTheClipsMadeOfIt() => AssertSkeletonReload(SkeletonId);

    [GpuFact]
    public void ASkeletonWithSomeOfItsClips_ReloadsTheOtherClips()
        => AssertSkeletonReload(SkeletonId, IdleClipId, RunClipId, WalkClipId);

    private static void AssertSkeletonReload(params Guid[] changed)
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            var soldier = new SkinnedMeshComponent { SkinnedMeshAssetId = SoldierId };
            project.Enter(world, soldier);
            SkinnedMesh old = soldier.SkinnedMesh;

            ModelAssetReloader.Reload(assets, changed, new[] { world });

            Assert.NotSame(old, soldier.SkinnedMesh);
            Assert.NotSame(old.SkeletonDefinition, soldier.SkinnedMesh.SkeletonDefinition);
            Assert.All(soldier.SkinnedMesh.AnimationClips, clip => Assert.Same(soldier.SkinnedMesh.SkeletonDefinition, clip.Skeleton));
            Assert.Equal(0, assets.RetiredCount);
        });
    }

    [GpuFact]
    public void ADefaultClipOutOfTheList_ReloadsItsModel_AndASkeletonReloadsARetargetProfile()
    {
        using var project = new ModelProject();
        project.Edit("Models/Soldier.model", json => ((JArray)json["animation_clip_asset_ids"]!).RemoveAt(0));
        Guid profileId = project.AddRetargetProfile(SkeletonId);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            var soldier = new SkinnedMeshComponent { SkinnedMeshAssetId = SoldierId };
            project.Enter(world, soldier);
            SkinnedMesh old = soldier.SkinnedMesh;
            using AssetHandle<RetargetProfile> profile = assets.Acquire<RetargetProfile>(profileId);

            ModelAssetReloader.Reload(assets, new[] { IdleClipId }, new[] { world });
            Assert.NotSame(old, soldier.SkinnedMesh);

            ModelAssetReloader.Reload(assets, new[] { SkeletonId }, new[] { world });
            using AssetHandle<RetargetProfile> reloaded = assets.Acquire<RetargetProfile>(profileId);
            Assert.NotSame(profile.Asset, reloaded.Asset);
        });
    }

    // What the undo of a reimport does to a clip it had added: the file and its entry are gone while it is still held.
    [GpuFact]
    public void AHeldAssetThatLeftTheCatalogue_DoesNotFailTheReload()
    {
        using var project = new ModelProject();
        Guid profileId = project.AddRetargetProfile(SkeletonId);
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            using AssetHandle<RetargetProfile> held = assets.Acquire<RetargetProfile>(profileId);
            project.Remove(profileId);

            ModelAssetReloader.Reload(assets, new[] { profileId }, new[] { world });

            Assert.Equal(1, assets.RetiredCount);
        });
    }

    [GpuFact]
    public void AnUnreadableImage_FailsAndKeepsTheOldTexture()
        => AssertFailureKeepsTheModel(project => project.Break("Images/box.png"), ImageId);

    [GpuFact]
    public void AnUnreadableMaterial_FailsAndKeepsTheOldMaterial()
        => AssertFailureKeepsTheModel(project => project.Break("Models/box.material"), MaterialId);

    // A failure elsewhere must not let the textures of the old compiled materials go.
    [GpuFact]
    public void AFailureWithATextureChange_KeepsTheTexturesOfTheOldMaterials()
        => AssertFailureKeepsTheModel(project => project.Break("Models/Soldier.glb"), ImageId, SoldierGeometryId);

    private static void AssertFailureKeepsTheModel(Action<ModelProject> damage, params Guid[] changed)
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            project.MakeReloadable(world);
            var box = new StaticModelComponent { StaticModelAssetId = BoxId };
            var soldier = new SkinnedMeshComponent { SkinnedMeshAssetId = SoldierId };
            project.Enter(world, box, soldier);
            StaticModel oldBox = box.StaticModel;
            Texture2D oldTexture = TextureOf(box);
            Assert.NotNull(oldTexture);

            damage(project);
            Assert.ThrowsAny<Exception>(() => world.Game.ReloadModelAssets(changed));
            assets.CollectUnreferenced();

            Assert.Same(oldBox, box.StaticModel);
            Assert.Same(oldTexture, TextureOf(box));
            Assert.False(oldTexture.IsDisposed);
        });
    }

    [GpuFact]
    public void AReloadedImage_LeavesNoFreedTextureInAHeldMaterial()
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            project.MakeReloadable(world);
            // The copy of a model document, and a component that code gave a model to: neither holds the cached model.
            StaticModel document = assets.LoadCopy<StaticModel>(BoxId);
            document.Initialize(assets);
            StaticModel fromCode = assets.LoadCopy<StaticModel>(BoxId);
            var code = new StaticModelComponent { StaticModel = fromCode };
            project.Enter(world, code);
            Texture2D oldTexture = TextureOf(code);

            world.Game.ReloadModelAssets(new[] { ImageId });

            Assert.False(((UnlitTextureMaterial)document.Meshes[0].Material).BasColor.IsDisposed);
            Assert.NotSame(oldTexture, TextureOf(code));

            // The old texture goes with the next collection, once no refreshed material uses it.
            assets.CollectUnreferenced();
            Assert.True(oldTexture.IsDisposed);
            Assert.False(TextureOf(code).IsDisposed);
        });
    }

    [GpuFact]
    public void AModelWithoutRootNode_LeavesNoPartOfTheOldOne()
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            var box = new StaticModelComponent { StaticModelAssetId = BoxId };
            project.Enter(world, box);
            Assert.Single(box.Children);
            project.Edit("Models/box.staticModel", json => json.Remove("root_node"));

            ModelAssetReloader.Reload(assets, new[] { BoxId }, new[] { world });

            Assert.Empty(box.Children);
        });
    }

    [GpuFact]
    public void AComponentThatCannotTakeTheNewModel_DoesNotStopTheOthers()
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            var failing = new FailingStaticModelComponent { StaticModelAssetId = BoxId };
            var box = new StaticModelComponent { StaticModelAssetId = BoxId };
            project.Enter(world, failing, box);
            StaticModel old = box.StaticModel;
            var oldBuffer = old.Meshes[0].VertexBuffer;
            failing.Fails = true;

            ModelAssetReloader.Reload(assets, new[] { BoxId }, new[] { world });

            Assert.NotSame(old, box.StaticModel);
            Assert.Null(failing.StaticModel);
            Assert.Empty(failing.Children);
            Assert.Equal(0, assets.RetiredCount);
            Assert.True(oldBuffer.IsDisposed);
        });
    }

    [GpuFact]
    public void AConstraintOnAJointTheNewSkeletonLacks_IsDisabled()
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            var soldier = new SkinnedMeshComponent { SkinnedMeshAssetId = SoldierId };
            project.Enter(world, soldier);
            Assert.True(soldier.PlayAnimation("Soldier_Run", loop: true));
            SkinnedMesh old = soldier.SkinnedMesh;
            // As after a new skeleton that is shorter: the constraint names a joint past its end.
            soldier.SetBoneRotationConstraint(0, new BoneRotationConstraint(10_000, Quaternion.Identity, 1.0f));

            ModelAssetReloader.Reload(assets, new[] { SoldierGeometryId }, new[] { world });
            soldier.Update(0.1f);

            Assert.NotSame(old, soldier.SkinnedMesh);
            Assert.False(Assert.Single(soldier.BoneRotationConstraints).Enabled);
            Assert.Equal(0, assets.RetiredCount);
        });
    }

    [GpuFact]
    public void ACachedModelNobodyHolds_IsDroppedWithoutBeingLoadedAgain()
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            assets.Acquire<StaticModel>(BoxId).Dispose();
            project.Break("Models/box.staticModel");

            ModelAssetReloader.Reload(assets, new[] { BoxId }, new[] { world });

            Assert.Null(assets.GetCached(BoxId));
            Assert.Equal(0, assets.RetiredCount);
        });
    }

    [GpuFact]
    public void AComponentWhoseModelCouldNotBeLoaded_TakesTheRepairedOne()
    {
        using var project = new ModelProject();
        byte[] staticModel = File.ReadAllBytes(Path.Combine(project.Root, "Models", "box.staticModel"));
        byte[] geometry = File.ReadAllBytes(Path.Combine(project.Root, "Models", "Soldier.glb"));
        project.Break("Models/box.staticModel");
        project.Break("Models/Soldier.glb");
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            var box = new StaticModelComponent { StaticModelAssetId = BoxId };
            var soldier = new SkinnedMeshComponent { SkinnedMeshAssetId = SoldierId };
            foreach (SceneComponent component in new SceneComponent[] { box, soldier })
            {
                Assert.ThrowsAny<Exception>(() => project.Enter(world, component));
                world.Entities.Add(component.Owner);
            }

            File.WriteAllBytes(Path.Combine(project.Root, "Models", "box.staticModel"), staticModel);
            File.WriteAllBytes(Path.Combine(project.Root, "Models", "Soldier.glb"), geometry);
            ModelAssetReloader.Reload(assets, new[] { BoxId, SoldierGeometryId }, new[] { world });

            Assert.Single(box.Children);
            Assert.NotNull(soldier.SkinnedMesh.RiggedModel);
        });
    }

    [GpuFact]
    public void TheGame_GivesAChangedMaterialToTheModels()
    {
        using var project = new ModelProject();
        GpuDeviceHost.Instance.Invoke(() =>
        {
            AssetContentManager assets = project.NewManager();
            World world = project.NewWorld(assets);
            project.MakeReloadable(world);
            var box = new StaticModelComponent { StaticModelAssetId = BoxId };
            project.Enter(world, box);
            Assert.False(box.StaticModel.Meshes[0].Material.CastShadows);
            project.Edit("Models/box.material", json => json["cast_shadows"] = true);

            world.Game.ReloadModelAssets(new[] { MaterialId });

            Assert.True(box.StaticModel.Meshes[0].Material.CastShadows);

            project.Break("Models/box.material");
            Assert.ThrowsAny<Exception>(() => world.Game.ReloadModelAssets(new[] { MaterialId }));
            Assert.True(box.StaticModel.Meshes[0].Material.CastShadows);
        });
    }

    private static Texture2D TextureOf(StaticModelComponent component)
        => ((UnlitTextureMaterial)Assert.IsType<StaticModelSubMeshComponent>(Assert.Single(component.Children)).ModelMesh.Material).BasColor;

    private sealed class FailingStaticModelComponent : StaticModelComponent
    {
        public bool Fails { get; set; }

        public override void InitializeWithWorld(World world)
        {
            if (Fails)
            {
                throw new InvalidOperationException("No.");
            }

            base.InitializeWithWorld(world);
        }
    }

    private static ParticleEffectAsset MeshParticles()
    {
        var asset = new ParticleEffectAsset();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "boxes", MaxParticles = 1, Looping = false };
        emitter.FindModule<DrawModule>().RenderMode = ParticleRenderMode.Mesh;
        emitter.FindModule<DrawModule>().ModelAssetId = BoxId;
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
            // The box of the sample has no material: give it the textured one that sits next to it.
            Edit("Models/box.staticModel", json => json["meshes"]![0]!["material_asset_id"] = MaterialId.ToString());
        }

        public void Edit(string file, Action<JObject> change)
        {
            string path = Path.Combine(Root, file);
            JObject json = JObject.Parse(File.ReadAllText(path));
            change(json);
            File.WriteAllText(path, json.ToString());
        }

        public void Break(string file) => File.WriteAllText(Path.Combine(Root, file), "not a file of this kind");

        public Guid AddRetargetProfile(Guid skeletonId)
        {
            var id = Guid.NewGuid();
            var profile = new RetargetProfileAsset { SourceSkeletonAssetId = skeletonId, TargetSkeletonAssetId = skeletonId };
            var json = new JObject();
            RetargetProfileAssetJsonWriter.Save(profile, json);
            File.WriteAllText(Path.Combine(Root, "Models", "Soldier.retarget"), json.ToString());
            _infos[id] = new AssetInfo(id) { Name = "Soldier_Retarget", FileName = "Models\\Soldier.retarget" };
            return id;
        }

        public void Remove(Guid id) => _infos.Remove(id);

        // What CasaEngineGame.ReloadModelAssets reads besides the content.
        public void MakeReloadable(World world)
        {
            CasaEngineGame game = world.Game;
            var manager = (GameManager)RuntimeHelpers.GetUninitializedObject(typeof(GameManager));
            SetBackingField(manager, nameof(GameManager.ViewManager), new ViewManager());
            typeof(GameManager).GetField("_currentWorld", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(manager, world);
            SetBackingField(game, nameof(CasaEngineGame.GameManager), manager);
            SetBackingField(game, nameof(CasaEngineGame.RuntimeContext), game.AssetContentManager.RuntimeContext);
            SetBackingField(game, nameof(CasaEngineGame.MaterialCache), game.AssetContentManager.RuntimeContext.MaterialCache);
            typeof(CasaEngineGame).GetField("_materialDependencyIndex", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(game, Activator.CreateInstance(typeof(CasaEngineGame).Assembly.GetType("CasaEngine.Framework.Materials.Authoring.MaterialDependencyIndex")!, true));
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
                RuntimeContext = new EngineRuntimeContext(null, Root, id => _infos.GetValueOrDefault(id))
                {
                    MaterialCache = new MaterialCache(),
                    MaterialAuthoringCache = new MaterialAuthoringAssetCache(),
                },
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
