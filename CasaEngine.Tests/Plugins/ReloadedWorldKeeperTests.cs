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
