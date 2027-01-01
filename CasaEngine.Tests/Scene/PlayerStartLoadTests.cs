using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>A player start with an index no player has keeps the first player and says so.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PlayerStartLoadTests : IDisposable
{
    private readonly WarningLogger _log = new();

    public PlayerStartLoadTests() => Logs.AddLogger(_log);

    public void Dispose() => Logs.RemoveLogger(_log);

    [Theory]
    [InlineData("99")]
    [InlineData("-1")]
    [InlineData("\"two\"")]
    public void AnIndexNoPlayerHas_IsWarnedAbout_AndTheFirstPlayerIsKept(string value)
    {
        var entity = new Entity { Name = "spawn" };
        entity.AddComponent(new PlayerStartComponent { Name = "start", PlayerIndex = PlayerIndex.Two });
        var document = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, document);
        JObject node = document.DescendantsAndSelf().OfType<JObject>().Single(candidate => candidate.ContainsKey("player_index"));
        node["player_index"] = JToken.Parse(value);
        var reloaded = new Entity();

        reloaded.Load(document);

        var component = Assert.IsType<PlayerStartComponent>(Assert.Single(reloaded.Components, x => x is PlayerStartComponent));
        Assert.Equal(PlayerIndex.One, component.PlayerIndex);
        Assert.Contains(_log.Warnings, warning => warning.Contains("'player_index'") && warning.Contains("'start'"));
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
