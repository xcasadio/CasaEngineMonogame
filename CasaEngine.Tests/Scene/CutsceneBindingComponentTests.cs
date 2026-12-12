using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The bindings of a cutscene in a demo world (ADR-0310): the cutscene id, role to entity name, parameter to value; saved in
/// ordinal order, read back, cloned, and invalid entries reported at load and left out.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class CutsceneBindingComponentTests
{
    private static readonly Guid CutsceneId = Guid.Parse("00000000-0000-0000-0000-00000000b310");

    private static JObject SavedComponent(CutsceneBindingComponent binding)
    {
        var entity = new Entity { Name = "Bindings" };
        entity.AddComponent(binding);
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        return node;
    }

    private static CutsceneBindingComponent Loaded(JObject entityNode)
    {
        var loaded = new Entity();
        loaded.Load(entityNode);
        return Assert.IsType<CutsceneBindingComponent>(loaded.GetComponent<CutsceneBindingComponent>());
    }

    private static JObject ComponentNode(JObject entityNode)
    {
        return entityNode.Descendants().OfType<JObject>()
            .Single(node => node["type"]?.Value<string>() == nameof(CutsceneBindingComponent));
    }

    private static CutsceneBindingComponent NewBinding()
    {
        var binding = new CutsceneBindingComponent { CutsceneAssetId = CutsceneId };
        binding.SetRole("target", "Enemy");
        binding.SetRole("self", "Hero");
        binding.SetParameter("reach", 1.5f);
        binding.SetParameter("phase", 0f);
        return binding;
    }

    [Fact]
    public void SaveThenLoad_RoundTripsTheCutsceneTheRolesAndTheParameters()
    {
        var loaded = Loaded(SavedComponent(NewBinding()));

        Assert.Equal(CutsceneId, loaded.CutsceneAssetId);
        Assert.Equal(new[] { "self", "target" }, loaded.Roles.Keys);
        Assert.Equal("Hero", loaded.Roles["self"]);
        Assert.Equal("Enemy", loaded.Roles["target"]);
        Assert.Equal(1.5f, loaded.Parameters["reach"]);
        Assert.Equal(0f, loaded.Parameters["phase"]);
    }

    [Fact]
    public void Save_WritesTheMapsInOrdinalOrder()
    {
        var component = ComponentNode(SavedComponent(NewBinding()));

        Assert.Equal(new[] { "self", "target" }, ((JObject)component[CutsceneBindingComponent.RolesKey]!).Properties().Select(p => p.Name));
        Assert.Equal(new[] { "phase", "reach" }, ((JObject)component[CutsceneBindingComponent.ParametersKey]!).Properties().Select(p => p.Name));
    }

    [Fact]
    public void AnEmptyBinding_RoundTripsEmpty()
    {
        var loaded = Loaded(SavedComponent(new CutsceneBindingComponent()));

        Assert.Equal(Guid.Empty, loaded.CutsceneAssetId);
        Assert.Empty(loaded.Roles);
        Assert.Empty(loaded.Parameters);
    }

    [Fact]
    public void Clone_KeepsTheBindings_InMapsOfItsOwn()
    {
        var binding = NewBinding();

        var clone = binding.Clone();
        binding.SetRole("self", "Other");

        Assert.NotSame(binding, clone);
        Assert.Equal(CutsceneId, clone.CutsceneAssetId);
        Assert.Equal("Hero", clone.Roles["self"]);
        Assert.Equal(1.5f, clone.Parameters["reach"]);
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    [Fact]
    public void Load_LeavesOutAndReportsInvalidEntries()
    {
        var entityNode = SavedComponent(NewBinding());
        var component = ComponentNode(entityNode);
        var roles = (JObject)component[CutsceneBindingComponent.RolesKey]!;
        roles["bad name"] = "Somebody";
        roles["empty"] = "";
        roles["number"] = 3;
        var parameters = (JObject)component[CutsceneBindingComponent.ParametersKey]!;
        parameters["text"] = "1.0";
        parameters["$bad"] = 2;

        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        CutsceneBindingComponent loaded;
        try
        {
            loaded = Loaded(entityNode);
        }
        finally
        {
            Logs.Close();
        }

        Assert.Equal(new[] { "self", "target" }, loaded.Roles.Keys);
        Assert.Equal(new[] { "phase", "reach" }, loaded.Parameters.Keys);
        Assert.Equal(5, logger.Warnings.Count);
        Assert.Contains(logger.Warnings, warning => warning.Contains("'bad name'", StringComparison.Ordinal));
        Assert.Contains(logger.Warnings, warning => warning.Contains("'text'", StringComparison.Ordinal));
    }

    [Fact]
    public void Setters_RefuseInvalidNamesAndValues()
    {
        var binding = new CutsceneBindingComponent();

        Assert.Throws<ArgumentException>(() => binding.SetRole("bad name", "Hero"));
        Assert.Throws<ArgumentException>(() => binding.SetRole("self", ""));
        Assert.Throws<ArgumentException>(() => binding.SetParameter("$bad", 1f));
        Assert.Throws<ArgumentException>(() => binding.SetParameter("reach", float.NaN));
        Assert.Throws<ArgumentException>(() => binding.SetParameter("reach", float.PositiveInfinity));
    }

    [Fact]
    public void Remove_DropsOneBinding()
    {
        var binding = NewBinding();

        Assert.True(binding.RemoveRole("self"));
        Assert.False(binding.RemoveRole("self"));
        Assert.True(binding.RemoveParameter("phase"));

        Assert.Equal(new[] { "target" }, binding.Roles.Keys);
        Assert.Equal(new[] { "reach" }, binding.Parameters.Keys);
    }
}
