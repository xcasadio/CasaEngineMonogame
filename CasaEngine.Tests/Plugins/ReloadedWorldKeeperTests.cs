using CasaEngine.Editor.Extensibility;
using CasaEngine.EditorServices;
using CasaEngine.Engine;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>The unsaved changes of the edited world survive a reload whose new code cannot open it (ADR-0406).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ReloadedWorldKeeperTests
{
    private readonly ReloadedWorldKeeper _keeper = new();
    private World _current = NewWorld("Edited", "track.world", "Unsaved entity");

    [Fact]
    public void AWorldThatOpens_IsGivenBack_AndNothingIsKept()
    {
        _keeper.Capture(_current);

        Assert.Null(_keeper.TryRestore(Open, ShowPlaceholder));

        AssertIsTheEditedWorld();
        Assert.False(_keeper.IsWaiting(_current));
    }

    [Fact]
    public void AWorldThatDoesNotOpen_IsKept_UntilAReloadOpensIt()
    {
        _keeper.Capture(_current);

        Assert.Equal("on purpose", _keeper.TryRestore(OpenAndThrow, ShowPlaceholder));
        Assert.Equal("Empty", _current.Name);
        Assert.True(_keeper.IsWaiting(_current));

        // The next reload fails too, then one succeeds: the placeholder never takes the place of the content.
        _keeper.Capture(_current);
        Assert.NotNull(_keeper.TryRestore(OpenAndThrow, ShowPlaceholder));
        _keeper.Capture(_current);
        Assert.Null(_keeper.TryRestore(Open, ShowPlaceholder));

        AssertIsTheEditedWorld();
    }

    [Fact]
    public void Saving_WritesTheKeptContent_NotThePlaceholder()
    {
        string previousProjectPath = EngineEnvironment.ProjectPath;
        var folder = Directory.CreateTempSubdirectory("casa-kept-world-");
        try
        {
            EngineEnvironment.ProjectPath = folder.FullName;
            _keeper.Capture(_current);
            _keeper.TryRestore(OpenAndThrow, ShowPlaceholder);

            _keeper.Save("first.world");

            var saved = JObject.Parse(File.ReadAllText(Path.Combine(folder.FullName, "track.world")));
            Assert.Contains("Unsaved entity", saved.ToString());
            Assert.False(File.Exists(Path.Combine(folder.FullName, "first.world")));
            Assert.True(_keeper.IsWaiting(_current));
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void AnotherWorldOpenedMeanwhile_ReplacesTheKeptOne()
    {
        _keeper.Capture(_current);
        _keeper.TryRestore(OpenAndThrow, ShowPlaceholder);

        _current = NewWorld("Other", "other.world", "Other entity");
        Assert.False(_keeper.IsWaiting(_current));
        _keeper.Capture(_current);
        Assert.Null(_keeper.TryRestore(Open, ShowPlaceholder));

        Assert.Equal("Other", _current.Name);
        Assert.Equal("other.world", _current.FileName);
    }

    [Fact]
    public void AWorldThatNeverOpened_WaitsWithItsFile_WhichIsNeverWritten()
    {
        InAProject(folder =>
        {
            string file = WriteWorld(folder, "broken.world", "In the file");
            string before = File.ReadAllText(file);

            Assert.Equal("on purpose", _keeper.TryOpen("broken.world", _current, () => OpenAndThrow(new World()), ShowPlaceholder));
            Assert.True(_keeper.IsWaiting(_current));
            Assert.False(_keeper.KeepsContent(_current));
            _keeper.Save("broken.world");
            Assert.Equal(before, File.ReadAllText(file));

            // Repaired: the file is read again, with what was changed in it meanwhile.
            WriteWorld(folder, "broken.world", "Changed in the file");
            _keeper.Capture(_current);
            Assert.Null(_keeper.TryRestore(Open, ShowPlaceholder));
            Assert.Equal("broken.world", _current.FileName);
            Assert.Equal("Changed in the file", Assert.Single(EditorEntityJsonSerializer.GetEntityReferences(_current)).Entity.Name);
            Assert.False(_keeper.IsWaiting(_current));
        });
    }

    [Fact]
    public void AMissingWorldFile_IsReadAgainByARetry_OnceItIsBack()
    {
        InAProject(folder =>
        {
            Assert.NotNull(_keeper.TryOpen("missing.world", _current, () => OpenAndThrow(new World()), ShowPlaceholder));

            Assert.True(_keeper.TryRetry(_current, Open, ShowPlaceholder, out string error));
            Assert.NotNull(error);
            Assert.True(_keeper.IsWaiting(_current));

            WriteWorld(folder, "missing.world", "Back");
            Assert.True(_keeper.TryRetry(_current, Open, ShowPlaceholder, out error));
            Assert.Null(error);
            Assert.Equal("missing.world", _current.FileName);
            Assert.False(_keeper.IsWaiting(_current));

            Assert.False(_keeper.TryRetry(_current, OpenAndThrow, ShowPlaceholder, out error));
            Assert.Null(error);
        });
    }

    [Fact]
    public void TheUnsavedContent_SurvivesAnotherWorldThatDoesNotOpen()
    {
        _keeper.Capture(_current);
        _keeper.TryRestore(OpenAndThrow, ShowPlaceholder);

        Assert.NotNull(_keeper.TryOpen("other.world", _current, () => OpenAndThrow(new World()), ShowPlaceholder));

        Assert.True(_keeper.KeepsContent(_current));
        _keeper.Capture(_current);
        Assert.Null(_keeper.TryRestore(Open, ShowPlaceholder));
        AssertIsTheEditedWorld();
    }

    [Fact]
    public void AWorldThatOpens_ReplacesTheKeptOne()
    {
        _keeper.Capture(_current);
        _keeper.TryRestore(OpenAndThrow, ShowPlaceholder);

        Assert.Null(_keeper.TryOpen("other.world", _current, () => _current = NewWorld("Other", "other.world", "Other entity"), ShowPlaceholder));

        Assert.False(_keeper.IsWaiting(_current));
        Assert.Null(_keeper.TryRestore(OpenAndThrow, ShowPlaceholder));
        Assert.Equal("Other", _current.Name);
    }

    private static void InAProject(Action<string> test)
    {
        string previousProjectPath = EngineEnvironment.ProjectPath;
        var folder = Directory.CreateTempSubdirectory("casa-kept-world-");
        try
        {
            EngineEnvironment.ProjectPath = folder.FullName;
            test(folder.FullName);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            folder.Delete(recursive: true);
        }
    }

    private static string WriteWorld(string folder, string fileName, string entityName)
    {
        string file = Path.Combine(folder, fileName);
        File.WriteAllText(file, CasaEngine.EditorServices.PlayMode.EditorWorldPlaySnapshot.Capture(NewWorld("Broken", fileName, entityName)).ToString());
        return file;
    }

    // What the load of the world does with an entity written in it.
    private void Open(World world)
    {
        foreach (var reference in EditorEntityJsonSerializer.GetEntityReferences(world))
        {
            reference.Load(new AssetContentManager());
        }

        _current = world;
    }

    private void OpenAndThrow(World world)
    {
        _current = world;
        throw new System.Reflection.TargetInvocationException(new InvalidOperationException("on purpose"));
    }

    private World ShowPlaceholder() => _current = new World { Name = "Empty" };

    private void AssertIsTheEditedWorld()
    {
        Assert.Equal("Edited", _current.Name);
        Assert.Equal("track.world", _current.FileName);
        Assert.Equal("Unsaved entity", Assert.Single(EditorEntityJsonSerializer.GetEntityReferences(_current)).Entity.Name);
    }

    private static World NewWorld(string name, string fileName, string entityName)
    {
        var world = new World { Name = name, FileName = fileName };
        EditorWorldEditingService.AddEntityReference(world, new EntityReference
        {
            AssetId = Guid.Empty,
            Entity = new Entity { Name = entityName },
        });
        return world;
    }
}
