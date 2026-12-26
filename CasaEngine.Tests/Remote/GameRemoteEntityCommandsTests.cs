using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Remote;
using CasaEngine.Tests.Application;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Remote;

/// <summary>Reading the entities of a game run alone, with the commands of the editor.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameRemoteEntityCommandsTests
{
    [Fact]
    public void WorldEntities_AndEntityGet_AnswerInTheShapeOfTheEditor()
    {
        var world = new World { Name = "Level" };
        var parent = new Entity { Name = "Parent", RootComponent = new StaticModelComponent() };
        var child = new Entity { Name = "Child", RootComponent = new StaticModelComponent() };
        parent.AddChild(child);
        world.AddEntity(parent);
        world.EnterPendingEntities();
        var registry = Registry(() => world);

        var listed = Result(Call(registry, "world.entities"));

        Assert.Equal("Level", listed.GetProperty("world_name").GetString());
        var entities = listed.GetProperty("entities").EnumerateArray().ToList();
        Assert.Equal(new[] { "Parent", "Parent/Child" }, entities.Select(entity => entity.GetProperty("path").GetString()));
        Assert.Equal("root", entities[0].GetProperty("components")[0].GetProperty("placement").GetString());

        var read = Result(Call(registry, "entity.get", new { entity_id = child.Id }));

        Assert.Equal(parent.Id, read.GetProperty("parent_id").GetGuid());
        var names = read.GetProperty("components")[0].GetProperty("properties").EnumerateArray()
            .Select(property => property.GetProperty("name").GetString());
        Assert.NotEmpty(names);
    }

    [Theory]
    [InlineData(null, null, null, "Goblin 1,Goblin 2,Hero,Goblin 3", 4)]
    [InlineData("goblin", null, null, "Goblin 1,Goblin 2,Goblin 3", 3)]
    [InlineData("goblin", 1, 1, "Goblin 2", 3)]
    [InlineData(null, 3, 10, "Goblin 3", 4)]
    [InlineData(null, 9, null, "", 4)]
    public void WorldEntities_KeepsTheAskedNames_AndTheAskedPage(string? name, int? start, int? count, string expected, int total)
    {
        var world = new World();
        foreach (string entity in new[] { "Goblin 1", "Goblin 2", "Hero", "Goblin 3" })
        {
            world.AddEntity(new Entity { Name = entity });
        }

        world.EnterPendingEntities();
        var parameters = new Dictionary<string, object>();
        if (name != null) parameters["name"] = name;
        if (start != null) parameters["start"] = start;
        if (count != null) parameters["count"] = count;

        var listed = Result(Call(Registry(() => world), "world.entities", parameters));

        Assert.Equal(expected, string.Join(",", listed.GetProperty("entities").EnumerateArray()
            .Select(entity => entity.GetProperty("name").GetString())));
        Assert.Equal(total, listed.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData("start", -1)]
    [InlineData("count", 0)]
    [InlineData("page", 1)]
    public void WorldEntities_RefusesAWrongArgument(string name, int value)
    {
        var world = new World();

        var call = Call(Registry(() => world), "world.entities", new Dictionary<string, object> { [name] = value });

        Assert.Equal(RemoteErrorCodes.InvalidParams, call.Completion.Result.Error!.Code);
    }

    [Fact]
    public void WithoutAWorld_OrWithAnUnknownEntity_TheCommandIsRefused()
    {
        var world = new World();
        var none = Call(Registry(() => null), "world.entities");
        var unknown = Call(Registry(() => world), "entity.get", new { entity_id = Guid.NewGuid() });

        Assert.Equal("No world is open.", Error(none));
        Assert.StartsWith("No entity ", Error(unknown));
    }

    [Fact]
    public void APropertyThatThrows_IsReportedAlone_WithoutItsMessage()
    {
        var world = new World();
        var entity = new Entity { Name = "Faulty", RootComponent = new FaultyComponent() };
        world.AddEntity(entity);
        world.EnterPendingEntities();

        var read = Result(Call(Registry(() => world), "entity.get", new { entity_id = entity.Id }));

        var properties = read.GetProperty("components")[0].GetProperty("properties").EnumerateArray().ToList();
        var faulty = properties.Single(property => property.GetProperty("name").GetString() == nameof(FaultyComponent.FaultyRead));
        Assert.Equal("It cannot be read (InvalidOperationException).", faulty.GetProperty("error").GetString());
        Assert.DoesNotContain("secret", read.GetRawText());
        var sound = properties.Single(property => property.GetProperty("name").GetString() == nameof(FaultyComponent.Sound));
        Assert.Equal(2f, sound.GetProperty("value").GetSingle());
        Assert.False(sound.TryGetProperty("error", out _));
    }

    [Theory]
    [InlineData(nameof(FaultyComponent.FaultyWrite), "'FaultyWrite' refused the value (InvalidOperationException).")]
    [InlineData(nameof(FaultyComponent.FaultyRead), null)]
    public void APropertyThatThrows_WhenSet_AnswersWithoutItsMessage(string property, string? refusal)
    {
        var world = new World();
        var entity = new Entity { Name = "Faulty", RootComponent = new FaultyComponent() };
        world.AddEntity(entity);
        world.EnterPendingEntities();

        var call = Call(Registry(() => world), "entity.set_live",
            new { entity_id = entity.Id, component_id = entity.RootComponent!.Id, property, value = 3f });

        string answer = refusal == null ? Result(call).GetRawText() : Error(call);
        Assert.DoesNotContain("secret", answer);
        if (refusal != null)
        {
            Assert.Equal(refusal, answer);
        }
        else
        {
            Assert.Equal("It cannot be read (InvalidOperationException).", Result(call).GetProperty("error").GetString());
        }
    }

    [Theory]
    [InlineData(nameof(FaultyComponent.Sound), "1e39")]
    [InlineData(nameof(SceneComponent.LocalPosition), "[0, -1e39, 0]")]
    public void ANumberTooLargeForTheProperty_IsRefused(string property, string json)
    {
        var world = new World();
        var component = new FaultyComponent();
        var entity = new Entity { Name = "Faulty", RootComponent = component };
        world.AddEntity(entity);
        world.EnterPendingEntities();

        var call = Call(Registry(() => world), "entity.set_live",
            new { entity_id = entity.Id, component_id = component.Id, property, value = JsonDocument.Parse(json).RootElement });

        Assert.Contains("in the float range", Error(call));
        Assert.Equal(2f, component.Sound);
        Assert.Equal(0f, component.LocalPosition.Y);
    }

    private sealed class FaultyComponent : SceneComponent
    {
        public float Sound { get; set; } = 2f;

        public float FaultyRead
        {
            get => throw new InvalidOperationException(@"C:\secret\read");
            set { }
        }

        public float FaultyWrite
        {
            get => 1f;
            set => throw new InvalidOperationException(@"C:\secret\write");
        }

        public override EntityComponent Clone() => new FaultyComponent();
    }

    [Fact]
    public void AGame_ServesTheCommands_OverItsCurrentWorld()
    {
        var directory = Path.Combine(Path.GetTempPath(), "casa-remote-entities-" + Guid.NewGuid().ToString("N"));
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.UpdateWorld();
        rig.Update();
        try
        {
            using var host = GameRemoteHost.OpenIfAsked(
                rig.Game, @"C:\game\Game.json", _ => "1", directory, refuseWhenElevated: false)!;

            Assert.True(host.Access.Registry.TryGet("world.entities", out _));
            Assert.True(host.Access.Registry.TryGet("entity.get", out _));
        }
        finally
        {
            rig.Game.DebugTools.IsEnabled = false;
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static RemoteCommandRegistry Registry(Func<World?> world)
    {
        var registry = new RemoteCommandRegistry();
        RemoteEntityCommands.Register(registry, world, () => null, refusesUnknownArguments: true);
        return registry;
    }

    private static RemoteCall Call(RemoteCommandRegistry registry, string method, object? parameters = null)
    {
        var dispatcher = new RemoteDispatcher(registry);
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = method,
            Params = parameters == null ? null : RemoteMessageCodec.ToElement(parameters),
        });
        dispatcher.Enqueue(call);
        dispatcher.Pump();
        return call;
    }

    private static JsonElement Result(RemoteCall call)
    {
        var response = call.Completion.Result;
        Assert.Null(response.Error);
        return response.Result!.Value;
    }

    private static string Error(RemoteCall call) => call.Completion.Result.Error!.Message;
}
