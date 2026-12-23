using CasaEngine.Engine.Plugins;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>The load order of the plugins and the reasons to leave one out (ADR-0393).</summary>
public class PluginLoadPlanTests
{
    [Fact]
    public void WithoutDependencies_TheOrderOfTheProjectIsKept()
        => Assert.Equal(new[] { "C", "A", "B" }, Order(Plan(Manifest("C"), Manifest("A"), Manifest("B"))));

    [Fact]
    public void ADependencyListedAfter_IsPlacedBefore_AndTheOthersKeepTheirOrder()
    {
        var plan = Plan(Manifest("A", "c"), Manifest("B"), Manifest("C"), Manifest("D"));

        Assert.Equal(new[] { "B", "C", "A", "D" }, Order(plan));
        Assert.Empty(plan.Failures);
    }

    [Fact]
    public void AMissingDependency_FailsItsUsers_InChain()
    {
        var plan = Plan(Manifest("Top", "Middle"), Manifest("Middle", "Missing"), Manifest("Other"));

        Assert.Equal(new[] { "Other" }, Order(plan));
        AssertFailure(plan.Failures[0], "Top", PluginStage.Dependency, "'Middle' failed");
        AssertFailure(plan.Failures[1], "Middle", PluginStage.Dependency, "'Missing' is not in the project");
    }

    [Fact]
    public void ADisabledDependency_IsNamedAsDisabled()
    {
        var plan = PluginLoadPlan.Create(new[] { Manifest("A", "B") }, new[] { "b" });

        AssertFailure(Assert.Single(plan.Failures), "A", PluginStage.Dependency, "'B' is disabled");
    }

    [Theory]
    [InlineData(new[] { "A:B", "B:A", "Free" }, "A -> B -> A", 2)]
    [InlineData(new[] { "A:B", "B:C", "C:A", "Free" }, "A -> B -> C -> A", 3)]
    [InlineData(new[] { "A:A", "Free" }, "A -> A", 1)]
    [InlineData(new[] { "A:B,Missing", "B:A", "Free" }, "A -> B -> A", 2)]
    public void ACycle_FailsAllItsMembers_AndIsWritten(string[] graph, string cycle, int members)
    {
        var plan = Plan(graph.Select(Parse).ToArray());

        Assert.Equal(new[] { "Free" }, Order(plan));
        Assert.Equal(members, plan.Failures.Count);
        AssertFailure(plan.Failures[0], "A", PluginStage.Dependency, cycle);
        Assert.All(plan.Failures, failure => Assert.Contains("cycle", failure.Message));
    }

    [Fact]
    public void AUserOfACycle_FailsForItsDependency_NotAsAMember()
    {
        var plan = Plan(Manifest("User", "A"), Manifest("A", "B"), Manifest("B", "A"));

        AssertFailure(plan.Failures[0], "User", PluginStage.Dependency, "'A' failed");
    }

    [Fact]
    public void ADuplicateId_WhateverItsCase_KeepsTheFirst()
    {
        var first = Manifest("Sample.A");
        var second = Manifest("sample.a");

        var plan = Plan(first, second);

        Assert.Same(first, Assert.Single(plan.Plugins));
        AssertFailure(Assert.Single(plan.Failures), "sample.a", PluginStage.Manifest, first.FilePath);
    }

    private static PluginLoadPlan Plan(params PluginManifest[] manifests) => PluginLoadPlan.Create(manifests);

    private static IEnumerable<string> Order(PluginLoadPlan plan) => plan.Plugins.Select(plugin => plugin.Id);

    private static void AssertFailure(PluginFailure failure, string id, PluginStage stage, string message)
    {
        Assert.Equal((id, stage), (failure.PluginId, failure.Stage));
        Assert.Contains(message, failure.Message);
    }

    private static PluginManifest Parse(string text)
    {
        var parts = text.Split(':');
        return Manifest(parts[0], parts.Length == 1 ? Array.Empty<string>() : parts[1].Split(','));
    }

    private static PluginManifest Manifest(string id, params string[] dependencies)
        => new(Path.GetFullPath($"{id}/{id}.casaplugin"), id, id, dependencies, new PluginModuleDescriptor(Path.GetFullPath($"{id}/{id}.dll"), null), false);
}
