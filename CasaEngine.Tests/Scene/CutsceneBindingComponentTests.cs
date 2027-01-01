using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The bindings of a cutscene in a demo world (ADR-0313): the cutscene id, role to entity name, parameter to value; saved in
/// ordinal order, read back, cloned, and invalid entries reported at load and left out.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class CutsceneBindingComponentTests
{
    private static readonly Guid CutsceneId = Guid.Parse("00000000-0000-0000-0000-00000000b310");
    private static readonly Guid FirstCompanionId = Guid.Parse("00000000-0000-0000-0000-00000000b356");
    private static readonly Guid SecondCompanionId = Guid.Parse("00000000-0000-0000-0000-00000000b357");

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
            Logs.RemoveLogger(logger);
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
    private static CutsceneBindingComponent WithCompanions()
    {
        var binding = NewBinding();
        binding.AddCompanion(FirstCompanionId);
        binding.AddCompanion(SecondCompanionId, -1.25f);
        return binding;
    }

    [Fact]
    public void Companions_RoundTripInTheirOrder_WithTheirStarts()
    {
        var loaded = Loaded(SavedComponent(WithCompanions()));

        Assert.Equal(
            new[] { new CutscenePreviewCompanion(FirstCompanionId, 0f), new CutscenePreviewCompanion(SecondCompanionId, -1.25f) },
            loaded.Companions);
    }

    [Fact]
    public void Save_WritesNoCompanionKey_WhenThereIsNone_AndNoStartOfZero()
    {
        var withoutCompanions = ComponentNode(SavedComponent(NewBinding()));
        Assert.Null(withoutCompanions[CutsceneBindingComponent.CompanionsKey]);

        var companions = (JArray)ComponentNode(SavedComponent(WithCompanions()))[CutsceneBindingComponent.CompanionsKey]!;
        Assert.Equal(2, companions.Count);
        Assert.Null(companions[0][CutsceneBindingComponent.CompanionStartSecondsKey]);
        Assert.Equal(-1.25f, companions[1][CutsceneBindingComponent.CompanionStartSecondsKey]!.Value<float>());
        Assert.Equal(FirstCompanionId, companions[0][CutsceneBindingComponent.CutsceneAssetIdKey]!.GetGuid());
    }

    [Fact]
    public void AFileWithoutCompanions_IsSavedAsItWas()
    {
        // The entity gets a new id when it is loaded: the component nodes are compared, without the ids.
        var first = SavedComponent(NewBinding());
        var second = SavedComponent(Loaded(first));
        var firstComponent = WithoutIds(ComponentNode(first));
        var secondComponent = WithoutIds(ComponentNode(second));

        Assert.True(JToken.DeepEquals(firstComponent, secondComponent), secondComponent.ToString());
    }

    private static JObject WithoutIds(JObject node)
    {
        var copy = (JObject)node.DeepClone();
        foreach (var id in copy.Descendants().OfType<JProperty>().Where(property => property.Name == "id").ToList())
        {
            id.Remove();
        }

        return copy;
    }

    [Fact]
    public void Load_LeavesOutAndReportsInvalidCompanions_WithTheirIndex()
    {
        var entityNode = SavedComponent(WithCompanions());
        var companions = (JArray)ComponentNode(entityNode)[CutsceneBindingComponent.CompanionsKey]!;
        companions.Add(new JObject { [CutsceneBindingComponent.CutsceneAssetIdKey] = Guid.Empty.ToString() });
        companions.Add(new JObject { [CutsceneBindingComponent.CutsceneAssetIdKey] = CutsceneId.ToString() });
        companions.Add(new JObject { [CutsceneBindingComponent.CutsceneAssetIdKey] = FirstCompanionId.ToString() });
        companions.Add(new JObject
        {
            [CutsceneBindingComponent.CutsceneAssetIdKey] = Guid.NewGuid().ToString(),
            [CutsceneBindingComponent.CompanionStartSecondsKey] = "soon",
        });
        companions.Add(new JObject { [CutsceneBindingComponent.CutsceneAssetIdKey] = "not a guid" });
        companions.Add(3);

        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        CutsceneBindingComponent loaded;
        try
        {
            loaded = Loaded(entityNode);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Equal(new[] { FirstCompanionId, SecondCompanionId }, loaded.Companions.Select(companion => companion.CutsceneAssetId));
        Assert.Equal(6, logger.Warnings.Count);
        for (int index = 2; index < 8; index++)
        {
            Assert.Contains(logger.Warnings, warning => warning.Contains($"companion {index} ", StringComparison.Ordinal));
        }

        Assert.Contains(logger.Warnings, warning => warning.Contains("empty", StringComparison.Ordinal));
        Assert.Contains(logger.Warnings, warning => warning.Contains("the bound cutscene itself", StringComparison.Ordinal));
        Assert.Contains(logger.Warnings, warning => warning.Contains("already a companion", StringComparison.Ordinal));
        Assert.Contains(logger.Warnings, warning => warning.Contains("'soon' is not a finite number", StringComparison.Ordinal));
        Assert.Contains(logger.Warnings, warning => warning.Contains("not a GUID", StringComparison.Ordinal));
        Assert.Contains(logger.Warnings, warning => warning.Contains("not an object", StringComparison.Ordinal));
    }

    [Fact]
    public void CompanionSetters_RefuseInvalidEntries()
    {
        var binding = WithCompanions();

        Assert.Throws<ArgumentException>(() => binding.AddCompanion(Guid.Empty));
        Assert.Throws<ArgumentException>(() => binding.AddCompanion(CutsceneId));
        Assert.Throws<ArgumentException>(() => binding.AddCompanion(FirstCompanionId));
        Assert.Throws<ArgumentException>(() => binding.AddCompanion(Guid.NewGuid(), float.NaN));
        Assert.Throws<ArgumentException>(() => binding.SetCompanionStart(0, float.PositiveInfinity));
        Assert.Throws<ArgumentException>(() => binding.SetCompanionCutscene(0, SecondCompanionId));
        Assert.Throws<ArgumentOutOfRangeException>(() => binding.SetCompanionStart(2, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => binding.RemoveCompanionAt(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => binding.MoveCompanion(0, 2));
        Assert.Equal(2, binding.Companions.Count);
    }

    [Fact]
    public void CompanionSetters_ChangeMoveAndRemoveOneEntry()
    {
        var binding = WithCompanions();
        var third = Guid.NewGuid();

        binding.SetCompanionStart(0, 2f);
        binding.SetCompanionCutscene(1, third);
        binding.SetCompanionCutscene(0, FirstCompanionId);
        binding.MoveCompanion(1, 0);

        Assert.Equal(new[] { new CutscenePreviewCompanion(third, -1.25f), new CutscenePreviewCompanion(FirstCompanionId, 2f) }, binding.Companions);

        binding.RemoveCompanionAt(0);

        Assert.Equal(new[] { new CutscenePreviewCompanion(FirstCompanionId, 2f) }, binding.Companions);
    }

    [Fact]
    public void Clone_KeepsTheCompanions_InAListOfItsOwn()
    {
        var binding = WithCompanions();

        var clone = binding.Clone();
        binding.RemoveCompanionAt(0);

        Assert.Equal(2, clone.Companions.Count);
        Assert.Equal(FirstCompanionId, clone.Companions[0].CutsceneAssetId);
    }
}
