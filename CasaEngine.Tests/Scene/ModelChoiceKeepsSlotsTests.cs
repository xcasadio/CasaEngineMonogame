using System.Reflection;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Materials.Serialization;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>ADR-0533: choosing a model never rewrites the material slots the author chose, so undo gives them back.</summary>
public class ModelChoiceKeepsSlotsTests
{
    internal static readonly Guid TwoId = Guid.Parse("a1111111-1111-1111-1111-111111111111");
    internal static readonly Guid ShiftedId = Guid.Parse("a2222222-2222-2222-2222-222222222222");
    private static readonly Guid FewerId = Guid.Parse("a3333333-3333-3333-3333-333333333333");
    internal static readonly Guid MoreId = Guid.Parse("a4444444-4444-4444-4444-444444444444");
    private static readonly Guid BrokenId = Guid.Parse("a5555555-5555-5555-5555-555555555555");
    internal static readonly Guid MaterialA = Guid.Parse("b1111111-1111-1111-1111-111111111111");
    internal static readonly Guid MaterialB = Guid.Parse("b2222222-2222-2222-2222-222222222222");

    private static readonly Dictionary<Guid, string[]> Slots = new()
    {
        [TwoId] = ["Wall", "Roof"],
        [ShiftedId] = ["Door", "Wall"],
        [FewerId] = ["Roof"],
        [MoreId] = ["Door", "Window", "Wall", "Roof"],
        [BrokenId] = ["Door", "Wall"],
    };

    private sealed class Loader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var id = Guid.Parse(Path.GetFileNameWithoutExtension(fileName));
            var model = NewModel(Slots[id]);
            if (id == BrokenId)
            {
                model.RootNode.Children.Add(null);
            }

            return model;
        }

        public bool IsFileSupported(string fileName) => true;
    }

    private static StaticModel NewModel(params string[] names)
    {
        var model = new StaticModel { RootNode = new StaticModelNode { Name = "root" } };
        for (int index = 0; index < names.Length; index++)
        {
            model.Meshes.Add(new StaticModelMesh { Name = names[index], SlotName = names[index], MaterialSlotIndex = index });
        }

        // Buffers need a GraphicsDevice, and the parts of this model draw nothing.
        typeof(StaticModel).GetField("_isInitialized", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, true);
        return model;
    }

    // What a reimport does to a component: the same asset, a model with other slots.
    private static void Reimport(StaticModelComponent component, params string[] names)
    {
        component.StaticModel = NewModel(names);
        component.InitializeWithWorld(component.Owner.World);
    }

    private static StaticModelComponent Enter(Guid modelId, params (string Name, int Index, Guid Material)[] overrides)
    {
        var assets = new AssetContentManager
        {
            RuntimeContext = new CasaEngine.Framework.Application.EngineRuntimeContext(null, Path.GetTempPath(),
                id => Slots.ContainsKey(id) ? new AssetInfo(id) { Name = "m", FileName = id + ".staticModel" } : null),
        };
        assets.RegisterAssetLoader(typeof(StaticModel), new Loader());

        var component = new StaticModelComponent { StaticModelAssetId = modelId };
        foreach (var (name, index, material) in overrides)
        {
            component.MaterialOverrides.Add(new MaterialSlotOverride { SlotName = name, SlotIndex = index, MaterialAssetId = material });
        }

        return AssetChosenInWorldTests.Enter(assets, component);
    }

    internal static string Saved(StaticModelComponent component)
    {
        var array = new JArray();
        foreach (var materialOverride in component.MaterialOverrides)
        {
            var node = new JObject();
            MaterialSlotOverrideJsonWriter.Save(materialOverride, node);
            array.Add(node);
        }

        return array.ToString();
    }

    internal static Guid[] Shown(StaticModelComponent component)
        => component.GetMaterialSlots().Select(component.GetMaterialOverrideAssetId).ToArray();

    internal static StaticModelComponent TwoSlots()
        => Enter(TwoId, ("Wall", 0, MaterialA), ("Roof", 1, MaterialB));

    // ADR-0541: the name of every part first, then the numbers of the overrides left, on the parts nothing took.

    [Fact]
    public void AReimportThatPutsAPartBefore_LeavesTheMaterialOnTheNamedPart()
    {
        var component = Enter(TwoId, ("Wall", 0, MaterialA));

        Reimport(component, "Door", "Wall");

        Assert.Equal([Guid.Empty, MaterialA], Shown(component));
        Assert.Equal(
            [("Wall", 1, MaterialA)],
            component.MaterialOverrides.Select(o => (o.SlotName, o.SlotIndex, o.MaterialAssetId)).ToArray());
    }

    [Fact]
    public void AChosenModel_GivesEachNamedPartItsMaterial_AndNoOtherPartThatMaterial()
    {
        var component = TwoSlots();

        component.StaticModelAssetId = ShiftedId;

        Assert.Equal([Guid.Empty, MaterialA], Shown(component));
        Assert.Equal("Roof", Assert.Single(component.GetOrphanMaterialOverrides()).SlotName);
    }

    [Theory]
    [InlineData("Facade")]
    [InlineData("")]
    public void AnOverrideWhoseNameNoPartHas_GoesByItsNumberToAFreePart(string name)
    {
        var component = Enter(TwoId, (name, 1, MaterialA));

        Assert.Equal([Guid.Empty, MaterialA], Shown(component));
        Assert.Empty(component.GetOrphanMaterialOverrides());
    }

    [Fact]
    public void AChoiceOnAPart_KeepsTheOverrideStoredWithItsNumber()
    {
        var component = Enter(TwoId, ("Gone", 0, MaterialA), ("Wall", 0, MaterialB));
        Assert.Equal("Gone", Assert.Single(component.GetOrphanMaterialOverrides()).SlotName);

        component.SetMaterialOverride(component.GetMaterialSlots()[0], MaterialA);

        Assert.Equal(
            [("Gone", 0, MaterialA), ("Wall", 0, MaterialA)],
            component.MaterialOverrides.Select(o => (o.SlotName, o.SlotIndex, o.MaterialAssetId)).ToArray());
    }

    [Theory]
    [InlineData("a2222222-2222-2222-2222-222222222222")]
    [InlineData("a3333333-3333-3333-3333-333333333333")]
    [InlineData("a4444444-4444-4444-4444-444444444444")]
    public void ChoosingAndGoingBack_LeavesTheSavedSlotsAsTheyWere(string other)
    {
        var component = TwoSlots();
        var saved = Saved(component);

        component.StaticModelAssetId = Guid.Parse(other);
        Assert.Equal(saved, Saved(component));

        component.StaticModelAssetId = TwoId;
        Assert.Equal(saved, Saved(component));
        Assert.Equal([MaterialA, MaterialB], Shown(component));
    }

    [Fact]
    public void SeveralChoicesInARow_WithNoneAmongThem_LeaveTheSavedSlots()
    {
        var component = TwoSlots();
        var saved = Saved(component);

        foreach (var id in new[] { ShiftedId, MoreId, Guid.Empty, FewerId, ShiftedId, TwoId })
        {
            component.StaticModelAssetId = id;
            Assert.Equal(saved, Saved(component));
        }

        Assert.Equal([MaterialA, MaterialB], Shown(component));
    }

    [Fact]
    public void ARefusedModel_LeavesTheSavedSlots()
    {
        var component = TwoSlots();
        var saved = Saved(component);

        component.StaticModelAssetId = BrokenId;

        Assert.Equal(TwoId, component.StaticModelAssetId);
        Assert.Equal(saved, Saved(component));
        Assert.Equal([MaterialA, MaterialB], Shown(component));
    }

    [Theory]
    [InlineData("a2222222-2222-2222-2222-222222222222")]
    [InlineData("a4444444-4444-4444-4444-444444444444")]
    public void AChosenModel_ShowsWhatReopeningTheSavedSlotsShows(string other)
    {
        var component = TwoSlots();
        component.StaticModelAssetId = Guid.Parse(other);
        var reopened = Enter(Guid.Parse(other), ("Wall", 0, MaterialA), ("Roof", 1, MaterialB));

        Assert.Equal(Shown(reopened), Shown(component));
    }

    [Fact]
    public void RestoringTheOverrides_AfterAnEditThatFollowedAChoice_ShowsAndSavesWhatWasThere()
    {
        var component = TwoSlots();
        component.StaticModelAssetId = ShiftedId;
        var saved = Saved(component);
        var shown = Shown(component);
        var previous = component.MaterialOverrides.Select(materialOverride => materialOverride.Clone()).ToArray();
        component.SetMaterialOverride(component.GetMaterialSlots()[0], MaterialB);

        component.RestoreMaterialOverrides(previous);

        Assert.Equal(saved, Saved(component));
        Assert.Equal(shown, Shown(component));
    }

    [Fact]
    public void AfterAnUndoWithNoModelChosen_TheKeptSlotNamesStillFollowReimports()
    {
        var component = TwoSlots();
        var previous = component.MaterialOverrides.Select(materialOverride => materialOverride.Clone()).ToArray();
        component.SetMaterialOverride(component.GetMaterialSlots()[0], MaterialB);
        component.RestoreMaterialOverrides(previous);

        Reimport(component, "Door", "Roof");
        Reimport(component, "Roof", "Door");

        Assert.Equal([MaterialB, MaterialA], Shown(component));
        Assert.Equal(
            [("Door", 1, MaterialA), ("Roof", 0, MaterialB)],
            component.MaterialOverrides.Select(o => (o.SlotName, o.SlotIndex, o.MaterialAssetId)).ToArray());
    }

    [Fact]
    public void RestoringItsOwnList_KeepsIt()
    {
        var component = TwoSlots();
        var saved = Saved(component);

        component.RestoreMaterialOverrides(component.MaterialOverrides);

        Assert.Equal(saved, Saved(component));
        Assert.Equal([MaterialA, MaterialB], Shown(component));
    }

    [Fact]
    public void AnOverrideEditedAfterAChoice_IsWrittenOnTheSlotShown()
    {
        var component = TwoSlots();
        component.StaticModelAssetId = ShiftedId;
        var door = component.GetMaterialSlots()[0];

        component.SetMaterialOverride(door, MaterialB);

        Assert.Equal(MaterialB, component.GetMaterialOverrideAssetId(door));
        Assert.Contains("\"Door\"", Saved(component));
    }
}
