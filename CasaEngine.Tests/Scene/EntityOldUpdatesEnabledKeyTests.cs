using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>The old key 'updates_enabled' is applied as before and names the current setting (ADR-0529).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityOldUpdatesEnabledKeyTests
{
    private readonly WarningCapture _warnings = WarningCapture.Start();
    private readonly string _name = "entity " + Guid.NewGuid().ToString("N");

    private JObject Node() => new()
    {
        ["id"] = Guid.NewGuid().ToString(),
        ["name"] = _name,
        ["root_component"] = "null",
        ["components"] = new JArray()
    };

    [Theory]
    [InlineData(true, TickPolicy.EveryFrame)]
    [InlineData(false, TickPolicy.Never)]
    public void TheOldKey_IsApplied_AndWarnsOnce(bool value, TickPolicy expected)
    {
        var node = Node();
        node["updates_enabled"] = value;
        var entity = new Entity();

        entity.Load(node);

        Assert.Equal(expected, EntityPolicyResolver.ResolveConfiguredPolicySet(entity).TickPolicy);
        string warning = Assert.Single(_warnings.Containing(_name), message => message.Contains("updates_enabled"));

        Assert.Contains("'tick_policy'", warning);
    }

    [Fact]
    public void AnEntityWithoutTheOldKey_WarnsNothingAboutIt()
    {
        new Entity().Load(Node());

        Assert.DoesNotContain(_warnings.Containing(_name), warning => warning.Contains("updates_enabled"));
    }
}
