using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

[Collection(ProjectEnvironmentCollection.Name)]
public class EditorAssetWriterServiceTests
{
    [Theory]
    [InlineData(typeof(LitDiffuseMaterial))]
    [InlineData(typeof(UnlitTextureMaterial))]
    public void SaveAsset_RefusesAnOldMaterialDocument_AndSaysWhy(Type type)
    {
        string directory = CreateTempDirectory();
        string? previous = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            var material = Activator.CreateInstance(type)!;

            var error = Assert.Throws<InvalidOperationException>(() => EditorAssetWriterService.SaveAsset("old.material", material));

            Assert.Contains(type.Name, error.Message);
            Assert.Contains("old material document", error.Message);
            Assert.Contains("does not open", error.Message);
            Assert.False(File.Exists(Path.Combine(directory, "old.material")));
        }
        finally
        {
            EngineEnvironment.ProjectPath = previous;
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void EntityHierarchy_RoundTripsThroughTheEditorAssetPath()
    {
        string directory = CreateTempDirectory();
        string? previous = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            var root = new Entity { Name = "Rig", RootComponent = new PlayerStartComponent { LocalPosition = new Vector3(1, 2, 3) } };
            var child = new Entity { Name = "Arm", RootComponent = new PlayerStartComponent { LocalPosition = new Vector3(4, 5, 6) } };
            var leaf = new Entity { Name = "Lamp", RootComponent = new PlayerStartComponent { LocalPosition = new Vector3(7, 8, 9) } };
            child.AddChild(leaf);
            root.AddChild(child);
            root.AddChild(new Entity { Name = "Other", RootComponent = new PlayerStartComponent() });

            EditorAssetWriterService.SaveAsset("rig.entity", root, EditorAssetSaveSource.EntityAssetEditorPanel);
            var original = JObject.Parse(File.ReadAllText(Path.Combine(directory, "rig.entity")));
            var loaded = new Entity();
            loaded.Load(original);
            var children = loaded.Children.ToArray();
            var loadedLeaf = Assert.Single(children[0].Children);
            Assert.Equal(new[] { "Arm", "Other" }, children.Select(entity => entity.Name));
            Assert.Same(loaded, children[0].Parent);
            Assert.Same(children[0], loadedLeaf.Parent);
            Assert.Equal(leaf.Id, loadedLeaf.Id);
            Assert.Equal(leaf.RootComponent.LocalPosition, loadedLeaf.RootComponent.LocalPosition);

            var world = new World();
            world.AddEntity(loaded);
            world.Update(0f);
            Assert.Equal(new Vector3(12, 15, 18), loadedLeaf.RootComponent.Position);
            loadedLeaf.RootComponent.LocalPosition = new Vector3(11, 12, 13);
            EditorAssetWriterService.SaveAsset("rig.entity", loaded, EditorAssetSaveSource.EntityAssetEditorPanel);
            var reloaded = new Entity();
            reloaded.Load(JObject.Parse(File.ReadAllText(Path.Combine(directory, "rig.entity"))));
            Assert.Equal(new Vector3(11, 12, 13), Assert.Single(reloaded.Children.First().Children).RootComponent.LocalPosition);
            Assert.Equal(leaf.Id, Assert.Single(reloaded.Children.First().Children).Id);

            var firstClone = reloaded.Clone();
            var secondClone = reloaded.Clone();
            Assert.Null(firstClone.Parent);
            Assert.NotEqual(firstClone.Id, secondClone.Id);
            Assert.NotEqual(firstClone.Children.First().Id, secondClone.Children.First().Id);
            Assert.NotSame(firstClone.Children.First(), secondClone.Children.First());
        }
        finally
        {
            EngineEnvironment.ProjectPath = previous;
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[null]")]
    [InlineData("[{}]")]
    public void EntityHierarchy_InvalidChildrenAreRejectedWithContext(string children)
    {
        var source = new Entity { Name = "Root" };
        var document = new JObject();
        EditorEntityJsonSerializer.SaveEntity(source, document);
        document["children"] = JToken.Parse(children);
        var error = Assert.Throws<InvalidDataException>(() => new Entity().Load(document));
        Assert.Contains("children", error.Message);
    }

    [Fact]
    public void SaveAsset_WithEntity_RaisesAssetSavedWithEntitySaveSource()
    {
        string tempDirectory = CreateTempDirectory();
        string assetDirectory = Path.Combine(tempDirectory, "Entities");
        string relativePath = Path.Combine("Entities", "Box.entity");
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        EditorAssetSavedEventArgs? raisedEvent = null;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            Directory.CreateDirectory(assetDirectory);

            var entity = new Entity
            {
                AssetId = Guid.Parse("1961629e-6215-47be-961b-854befa6c235"),
                Name = "Box",
                FileName = relativePath,
                RootComponent = new PlayerStartComponent
                {
                    Name = "Root",
                },
            };

            void OnAssetSaved(object? sender, EditorAssetSavedEventArgs e)
            {
                raisedEvent = e;
            }

            EditorAssetWriterService.AssetSaved += OnAssetSaved;
            try
            {
                EditorAssetWriterService.SaveAsset(relativePath, entity, EditorAssetSaveSource.EntityAssetEditorPanel);
            }
            finally
            {
                EditorAssetWriterService.AssetSaved -= OnAssetSaved;
            }

            string fullPath = Path.Combine(tempDirectory, relativePath);
            Assert.True(File.Exists(fullPath));

            Assert.NotNull(raisedEvent);
            Assert.Equal(relativePath, raisedEvent!.RelativePath);
            Assert.Equal(fullPath, raisedEvent.FullPath);
            Assert.Equal(entity.Id, raisedEvent.AssetId);
            Assert.Equal(EditorAssetSaveSource.EntityAssetEditorPanel, raisedEvent.SaveSource);

            var document = JObject.Parse(File.ReadAllText(fullPath));
            Assert.Equal(entity.Id, (Guid?)document["id"]);
            Assert.Equal("Box", (string?)document["name"]);
            Assert.NotNull(document["root_component"]);
            Assert.Equal("PlayerStartComponent", (string?)document["root_component"]?["type"]);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void SaveAsset_WithEntitySceneTransforms_PersistsRootAndChildCoordinates()
    {
        string tempDirectory = CreateTempDirectory();
        string assetDirectory = Path.Combine(tempDirectory, "Entities");
        string relativePath = Path.Combine("Entities", "TransformedBox.entity");
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            Directory.CreateDirectory(assetDirectory);

            var rootComponent = new PlayerStartComponent
            {
                Name = "Root",
                LocalPosition = new Vector3(1.5f, -2.0f, 3.25f),
                LocalScale = new Vector3(1.25f, 2.5f, 0.75f),
                LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.35f, -0.2f, 0.5f),
            };

            var childComponent = new PlayerStartComponent
            {
                Name = "Child",
                LocalPosition = new Vector3(-4.0f, 5.5f, 6.75f),
                LocalScale = new Vector3(0.5f, 0.75f, 1.5f),
                LocalOrientation = Quaternion.CreateFromYawPitchRoll(-0.15f, 0.4f, -0.25f),
            };
            rootComponent.AddChildComponent(childComponent);

            var entity = new Entity
            {
                Name = "TransformedBox",
                FileName = relativePath,
                RootComponent = rootComponent,
            };

            EditorAssetWriterService.SaveAsset(relativePath, entity, EditorAssetSaveSource.EntityAssetEditorPanel);

            string fullPath = Path.Combine(tempDirectory, relativePath);
            var document = JObject.Parse(File.ReadAllText(fullPath));
            var rootCoordinates = document["root_component"]?["local_transform"];
            var childCoordinates = document["root_component"]?["children_component"]?[0]?["local_transform"];

            Assert.NotNull(rootCoordinates);
            Assert.NotNull(childCoordinates);

            AssertVector3(rootCoordinates!["position"], rootComponent.LocalPosition);
            AssertVector3(rootCoordinates["scale"], rootComponent.LocalScale);
            AssertQuaternion(rootCoordinates["rotation"], rootComponent.LocalOrientation);

            AssertVector3(childCoordinates!["position"], childComponent.LocalPosition);
            AssertVector3(childCoordinates["scale"], childComponent.LocalScale);
            AssertQuaternion(childCoordinates["rotation"], childComponent.LocalOrientation);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void AssertVector3(JToken? token, Vector3 expected)
    {
        Assert.NotNull(token);
        Assert.Equal(expected.X, (float?)token!["x"]);
        Assert.Equal(expected.Y, (float?)token["y"]);
        Assert.Equal(expected.Z, (float?)token["z"]);
    }

    private static void AssertQuaternion(JToken? token, Quaternion expected)
    {
        Assert.NotNull(token);
        Assert.Equal(expected.X, (float?)token!["x"]);
        Assert.Equal(expected.Y, (float?)token["y"]);
        Assert.Equal(expected.Z, (float?)token["z"]);
        Assert.Equal(expected.W, (float?)token["w"]);
    }
}