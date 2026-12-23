using CasaEngine.Editor;
using CasaEngine.Editor.History;
using CasaEngine.Editor.PlayMode;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Core.Math;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// Plan offline-world-writer T1: <see cref="EditorWorldWriter.SaveWorld(World, IReadOnlyList{Entity})"/> writes a world from
/// entities that are neither initialized nor added to the world, in the format <see cref="EditorWorldWriter.SaveWorld(World)"/> writes.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class EditorWorldWriterTests
{
    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public void TryPersistWorld_ReportsAFileError_InsteadOfThrowing(Type exceptionType)
    {
        var failure = (Exception)Activator.CreateInstance(exceptionType, "DefaultWorld.world is locked")!;
        var refusals = new List<string>();

        Assert.False(GameEditor.TryPersistWorld(() => throw failure, refusals.Add));

        Assert.Equal("DefaultWorld.world is locked", Assert.Single(refusals));
    }

    [Fact]
    public void TryPersistWorld_LetsAnyOtherExceptionThrough()
    {
        Assert.Throws<ArgumentException>(() => GameEditor.TryPersistWorld(() => throw new ArgumentException("bug"), _ => { }));
    }

    [Fact]
    public void SaveWorld_RejectsBypassedReferenceEditsWithoutChangingTheFile()
    {
        WithProject(projectPath =>
        {
            var source = new Entity { Name = "Rig" };
            source.AddChild(new Entity { Name = "Lamp", RootComponent = new LightComponent() });
            var instance = source.Clone();
            var assetId = Guid.NewGuid();
            var world = CreateWorld();
            EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = assetId, Entity = instance });

            EditorWorldWriter.SaveWorld(world);
            var placement = new EntityWorldPlacement(instance, null);
            placement.Leave(world);
            placement.Enter(world);
            EditorWorldWriter.SaveWorld(world);
            Assert.Equal(assetId, (Guid?)ReadWorld(projectPath)["entity_references"]![0]!["asset_id"]);
            placement.Leave(world);
            placement.Enter(world);
            EditorWorldWriter.SaveWorld(world);
            Assert.Equal(assetId, (Guid?)ReadWorld(projectPath)["entity_references"]![0]!["asset_id"]);
            var before = File.ReadAllBytes(Path.Combine(projectPath, WorldFile));
            instance.AddChild(new Entity { Name = "Unsaved" });
            var error = Assert.Throws<InvalidOperationException>(() => EditorWorldWriter.SaveWorld(world));
            Assert.Contains("Rig", error.Message);
            Assert.Equal(before, File.ReadAllBytes(Path.Combine(projectPath, WorldFile)));
        });
    }

    [Fact]
    public void EditingTheSourceAsset_AllowsSavingPlayingAndReloadingTheWorld()
    {
        WithReferencedWorld((world, game, source, assetId) =>
        {
            var root = Assert.Single(world.Entities);
            var child = Assert.Single(root.Children);
            var newPosition = new Vector3(3, 5, 7);
            Assert.Single(source.Children).RootComponent.LocalPosition = newPosition;
            EditorAssetWriterService.SaveAsset("rig.entity", source, EditorAssetSaveSource.EntityAssetEditorPanel);

            var refusals = new List<string>();
            Assert.True(GameEditor.TryPersistWorld(() =>
            {
                EditorWorldWriter.SaveWorld(world);
                return true;
            }, refusals.Add));
            Assert.Equal(assetId, (Guid?)ReadWorld(EngineEnvironment.ProjectPath)["entity_references"]![0]!["asset_id"]);
            Assert.Equal(Vector3.Zero, child.RootComponent.LocalPosition);

            var controller = new EditorPlaySessionController(() => game);
            var playMode = new EditorPlayModeService(controller);
            Assert.True(GameEditor.TryPersistWorld(playMode.TryStartPlay, refusals.Add));
            controller.PlayWorld.LoadContent(game);
            Assert.Equal(newPosition, Assert.Single(Assert.Single(controller.PlayWorld.Entities).Children).RootComponent.LocalPosition);
            Assert.True(playMode.TryStopPlay());
            Assert.Same(world, game.GameManager.CurrentWorld);
            Assert.Equal(Vector3.Zero, child.RootComponent.LocalPosition);

            bool historyCleared = false;
            Assert.True(GameEditor.TryPersistWorld(() =>
            {
                GameEditor.PrepareWorldsForScriptReload(game.GameManager, () => historyCleared = true);
                return true;
            }, refusals.Add));
            Assert.True(historyCleared);
            var reloaded = game.GameManager.CurrentWorld;
            Assert.NotSame(world, reloaded);
            reloaded.LoadContent(game);
            Assert.Equal(newPosition, Assert.Single(Assert.Single(reloaded.Entities).Children).RootComponent.LocalPosition);
            EditorWorldWriter.SaveWorld(reloaded);
            Assert.Empty(refusals);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EditingAReferencedChild_ReportsRefusalsWithoutChangingTheEditorState(bool gizmoEdit)
    {
        WithReferencedWorld((world, game, _, _) =>
        {
            var child = Assert.Single(Assert.Single(world.Entities).Children);
            var destination = Path.Combine(EngineEnvironment.ProjectPath, WorldFile);
            var before = File.ReadAllBytes(destination);
            if (gizmoEdit)
            {
                child.RootComponent.LocalPosition = Vector3.One;
            }
            else
            {
                child.RootComponent.Name = "Edited in inspector";
            }

            var refusals = new List<string>();
            Assert.False(GameEditor.TryPersistWorld(() =>
            {
                EditorWorldWriter.SaveWorld(world);
                return true;
            }, refusals.Add));
            var controller = new EditorPlaySessionController(() => game);
            var playMode = new EditorPlayModeService(controller);
            Assert.False(GameEditor.TryPersistWorld(playMode.TryStartPlay, refusals.Add));
            Assert.False(GameEditor.TryPersistWorld(() =>
            {
                GameEditor.PrepareWorldsForScriptReload(game.GameManager, () => throw new Exception("History must be kept."));
                return true;
            }, refusals.Add));

            Assert.Equal(3, refusals.Count);
            Assert.All(refusals, refusal => Assert.Contains("Rig/Lamp", refusal));
            Assert.Equal(before, File.ReadAllBytes(destination));
            Assert.Equal(EditorPlayModeState.Editing, playMode.State);
            Assert.Null(controller.HeldEditWorld);
            Assert.False(world.IsAsleep);
            Assert.Same(world, game.GameManager.CurrentWorld);
            Assert.Same(child, Assert.Single(Assert.Single(world.Entities).Children));
            if (gizmoEdit)
            {
                Assert.Equal(Vector3.One, child.RootComponent.LocalPosition);
            }
            else
            {
                Assert.Equal("Edited in inspector", child.RootComponent.Name);
            }
        });
    }

    [Fact]
    public void DuplicatingAReferencedRoot_SavesAnotherReferenceAfterRedo()
    {
        WithReferencedWorld((world, _, _, assetId) =>
        {
            var context = new EditorHistoryContext(EditorHistoryContextKind.World, nameof(DuplicatingAReferencedRoot_SavesAnotherReferenceAfterRedo));
            try
            {
                var source = Assert.Single(world.Entities);
                source.RootComponent.LocalPosition = new Vector3(4, 5, 6);
                source.Name = "Placed Rig";
                var clone = source.Clone();
                clone.Name = "Rig Copy";
                Entity? duplicate = null;
                Assert.True(EditorWorldOperations.DuplicateEntity(context, world, clone, null, source, entity => duplicate = entity, source));
                Assert.NotNull(duplicate);
                Assert.NotSame(Assert.Single(source.Children), Assert.Single(duplicate.Children));
                Assert.Equal(source.RootComponent.LocalPosition, duplicate.RootComponent.LocalPosition);
                var history = EditorHistoryService.Current.GetOrCreate(context);
                history.Undo();
                Assert.Same(source, Assert.Single(world.Entities));
                history.Redo();
                Assert.Contains(duplicate, world.Entities);

                EditorWorldWriter.SaveWorld(world);
                var references = (JArray)ReadWorld(EngineEnvironment.ProjectPath)["entity_references"]!;
                Assert.Equal(new[] { "Placed Rig", "Rig Copy" }, references.Select(reference => (string?)reference["name"]));
                Assert.All(references, reference =>
                {
                    Assert.Equal(assetId, (Guid?)reference["asset_id"]);
                    Assert.Null(reference["entity"]);
                });
            }
            finally
            {
                EditorHistoryService.Current.Remove(context);
            }
        });
    }

    private static void WithReferencedWorld(Action<World, CasaEngineGame, Entity, Guid> test)
    {
        WithProject(projectPath =>
        {
            var info = new AssetInfo(Guid.NewGuid()) { Name = "Rig", FileName = "rig.entity" };
            var source = new Entity { Name = "Rig", RootComponent = new PlayerStartComponent() };
            source.AddChild(new Entity { Name = "Lamp", RootComponent = new PlayerStartComponent() });
            EditorAssetWriterService.SaveAsset(info.FileName, source, EditorAssetSaveSource.EntityAssetEditorPanel);

            var world = CreateWorld();
            var node = new JObject();
            EditorEntityJsonSerializer.SaveWorld(world, node);
            var transform = new JObject();
            new LocalTransform().Save(transform);
            node["entity_references"] = new JArray(new JObject
            {
                ["asset_id"] = info.Id,
                ["name"] = info.Name,
                ["initial_local_transform"] = transform,
            });
            File.WriteAllText(Path.Combine(projectPath, WorldFile), node.ToString());
            world.Load(node);

            var context = new EngineRuntimeContext(new ProjectSettings(), projectPath, id => id == info.Id ? info : null)
            {
                WorldContentLoaded = EditorEntityJsonSerializer.CaptureLoadedReferences,
            };
            var manager = new AssetContentManager { RuntimeContext = context };
            manager.RegisterAssetLoader(typeof(Entity), new AssetLoader<Entity>());
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            var gameManager = new GameManager(null);
            SetGameField(nameof(CasaEngineGame.GameManager), gameManager);
            SetGameField(nameof(CasaEngineGame.RuntimeContext), context);
            SetGameField(nameof(CasaEngineGame.AssetContentManager), manager);
            var physics = (PhysicsSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(PhysicsSystemComponent));
            typeof(PhysicsSystemComponent).GetField("_physicsWorldContexts", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(physics, new Dictionary<World, PhysicsWorld>());
            SetGameField(nameof(CasaEngineGame.PhysicsSystemComponent), physics);
            game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            var catalogPath = Path.Combine(projectPath, "AssetInfos.json");
            File.WriteAllText(catalogPath, "{}");
            AssetCatalog.Load(catalogPath);
            try
            {
                world.LoadContent(game);
                gameManager.SetWorldToLoad(world);
                test(world, game, source, info.Id);
            }
            finally
            {
                gameManager.CurrentWorld?.Clear();
                AssetCatalog.ClearInternal();
            }

            void SetGameField(string name, object value) => typeof(CasaEngineGame)
                .GetField($"<{name}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, value);
        });
    }

    private const string WorldFile = "Offline.world";

    private static World CreateWorld(string name = "Offline")
    {
        var world = new World { Name = name, FileName = WorldFile };
        world.EnvironmentSettings.Shadows.FilterTaps = 64;
        world.EnvironmentSettings.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
        return world;
    }

    private static List<Entity> CreateMixedEntities()
    {
        var light = new Entity { Name = "Sun", RootComponent = new LightComponent { Name = "SunLight" } };
        var empty = new Entity { Name = "Empty" };
        var annotated = new Entity { Name = "Holder" };
        annotated.AddComponent(new SerializedPropertiesTestComponent { Name = "Annotated", LapCount = 7, Label = "Beginner" });
        return [light, empty, annotated];
    }

    private static List<Entity> CreateLights()
    {
        return
        [
            new Entity(Guid.Parse("11111111-1111-1111-1111-111111111111")) { Name = "A", RootComponent = new LightComponent { Name = "LA" } },
            new Entity(Guid.Parse("22222222-2222-2222-2222-222222222222")) { Name = "B", RootComponent = new LightComponent { Name = "LB" } },
        ];
    }

    private static void WithProject(Action<string> body)
    {
        string projectPath = Path.Combine(Path.GetTempPath(), "casa-world-writer-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(projectPath);
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = projectPath;
            body(projectPath);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(projectPath, recursive: true);
        }
    }

    private static JObject ReadWorld(string projectPath) => JObject.Parse(File.ReadAllText(Path.Combine(projectPath, WorldFile)));

    private static void RemoveIds(JToken token)
    {
        if (token is JObject obj)
        {
            obj.Remove("id");
        }

        foreach (var child in token.Children().ToList())
        {
            RemoveIds(child);
        }
    }

    [Fact]
    public void SaveWorld_WithEntities_WritesOneInlineReferencePerEntityInOrder()
    {
        WithProject(projectPath =>
        {
            var world = CreateWorld();
            var entities = CreateMixedEntities();

            EditorWorldWriter.SaveWorld(world, entities);

            var document = ReadWorld(projectPath);
            var references = Assert.IsType<JArray>(document["entity_references"]);
            Assert.Equal(3, references.Count);
            Assert.Equal(new[] { "Sun", "Empty", "Holder" }, references.Select(r => (string?)r["entity"]!["name"]));
            Assert.All(references, r => Assert.Equal(Guid.Empty.ToString(), (string?)r["asset_id"]));

            var holderComponents = Assert.IsType<JArray>(references[2]["entity"]!["components"]);
            var annotated = Assert.IsType<JObject>(Assert.Single(holderComponents));
            Assert.Equal(7, (int?)annotated["lap_count"]);
            Assert.Equal("Beginner", (string?)annotated["label"]);

            // The world-level keys are those of SaveWorld(World), in the same order.
            var expectedKeys = new JObject();
            EditorEntityJsonSerializer.SaveWorld(world, expectedKeys);
            Assert.Equal(expectedKeys.Properties().Select(p => p.Name), document.Properties().Select(p => p.Name));

            Assert.Equal(64, (int?)document["environment"]!["shadows"]!["filter_taps"]);
            Assert.Equal("LinearHdr", (string?)document["environment"]!["color_pipeline"]!["mode"]);
        });
    }

    [Fact]
    public void SaveWorld_WithEntities_EqualsTheExistingPathForAWorldOfLights()
    {
        WithProject(projectPath =>
        {
            // Component ids cannot be fixed (LightComponent has no id constructor), so every "id" is removed from both documents.
            var offlineWorld = CreateWorld();
            EditorWorldWriter.SaveWorld(offlineWorld, CreateLights());
            var offlineDocument = ReadWorld(projectPath);

            var existingWorld = CreateWorld();
            foreach (var entity in CreateLights())
            {
                EditorWorldEditingService.AddEntityReference(existingWorld, new EntityReference { AssetId = Guid.Empty, Entity = entity });
            }

            EditorWorldWriter.SaveWorld(existingWorld);
            var existingDocument = ReadWorld(projectPath);

            RemoveIds(offlineDocument);
            RemoveIds(existingDocument);
            Assert.True(JToken.DeepEquals(existingDocument, offlineDocument), offlineDocument + Environment.NewLine + existingDocument);
        });
    }

    [Fact]
    public void SaveWorld_WithEntities_WritesEachEntityLikeTheEntityWriter()
    {
        WithProject(projectPath =>
        {
            var entities = CreateMixedEntities();

            EditorWorldWriter.SaveWorld(CreateWorld(), entities);

            var references = (JArray)ReadWorld(projectPath)["entity_references"]!;
            for (var i = 0; i < entities.Count; i++)
            {
                var expected = new JObject();
                EditorEntityJsonSerializer.SaveEntity(entities[i], expected);
                Assert.Equal(expected.ToString(), references[i]["entity"]!.ToString());
            }
        });
    }

    [Fact]
    public void SaveWorld_WithEntities_LoadsBackAndSavesTheSameBytes()
    {
        WithProject(projectPath =>
        {
            var world = CreateWorld();
            var entities = CreateMixedEntities();

            EditorWorldWriter.SaveWorld(world, entities);
            var firstBytes = File.ReadAllBytes(Path.Combine(projectPath, WorldFile));

            var loaded = new World();
            loaded.Load(ReadWorld(projectPath));
            Assert.Equal(world.Name, loaded.Name);
            Assert.Equal(64, loaded.EnvironmentSettings.Shadows.FilterTaps);

            EditorWorldWriter.SaveWorld(world, entities);
            Assert.Equal(firstBytes, File.ReadAllBytes(Path.Combine(projectPath, WorldFile)));
        });
    }

    [Fact]
    public void SaveWorld_WithEntities_HasNoSideEffectOnTheWorldNorTheEntities()
    {
        WithProject(_ =>
        {
            var world = CreateWorld();
            var entities = CreateMixedEntities();

            EditorWorldWriter.SaveWorld(world, entities);

            Assert.Empty(world.Entities);
            Assert.Empty(EditorEntityJsonSerializer.GetEntityReferences(world));
            Assert.All(entities, entity => Assert.False(entity.IsInitialized));
            Assert.Equal(new[] { "Sun", "Empty", "Holder" }, entities.Select(e => e.Name));
        });
    }

    [Fact]
    public void SaveWorld_WithEntities_RejectsNullsAndAWorldThatAlreadyHoldsReferences()
    {
        WithProject(projectPath =>
        {
            var world = CreateWorld();
            var entities = CreateMixedEntities();

            Assert.Throws<ArgumentNullException>(() => EditorWorldWriter.SaveWorld(null!, entities));
            Assert.Throws<ArgumentNullException>(() => EditorWorldWriter.SaveWorld(world, null!));
            Assert.Throws<ArgumentNullException>(() => EditorWorldWriter.SaveWorld(world, new List<Entity> { entities[0], null! }));

            var worldWithReference = CreateWorld();
            EditorWorldEditingService.AddEntityReference(worldWithReference, new EntityReference
            {
                AssetId = Guid.Empty,
                Entity = new Entity { Name = "Held", RootComponent = new LightComponent() },
            });
            Assert.Throws<InvalidOperationException>(() => EditorWorldWriter.SaveWorld(worldWithReference, entities));

            Assert.False(File.Exists(Path.Combine(projectPath, WorldFile)));
        });
    }
}
