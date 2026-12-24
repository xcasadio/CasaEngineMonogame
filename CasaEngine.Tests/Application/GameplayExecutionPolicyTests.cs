using System.Reflection;
using CasaEngine.Framework.Application;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>The policy of the full game played in the editor, next to the four others.</summary>
public class GameplayExecutionPolicyTests
{
    [Fact]
    public void EditorFullGame_DiffersFromEditorSimulation_ByTheScreensAndTheDemoWorldsOnly()
    {
        var different = typeof(GameplayExecutionPolicy)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => !Equals(
                property.GetValue(GameplayExecutionPolicies.EditorFullGame),
                property.GetValue(GameplayExecutionPolicies.EditorSimulation)))
            .Select(property => property.Name)
            .Order();

        Assert.Equal([nameof(GameplayExecutionPolicy.HostsGameUI), nameof(GameplayExecutionPolicy.RefusesDemoWorlds)], different);
        Assert.True(GameplayExecutionPolicies.EditorFullGame.HostsGameUI);
        Assert.True(GameplayExecutionPolicies.EditorFullGame.RefusesDemoWorlds);
    }

    [Fact]
    public void TheOtherPolicies_DoNotHostTheGameUI()
    {
        Assert.False(GameplayExecutionPolicies.Runtime.HostsGameUI);
        Assert.False(GameplayExecutionPolicies.EditorPreview.HostsGameUI);
        Assert.False(GameplayExecutionPolicies.EditorLivePreview.HostsGameUI);
        Assert.False(GameplayExecutionPolicies.EditorSimulation.HostsGameUI);
    }
}
