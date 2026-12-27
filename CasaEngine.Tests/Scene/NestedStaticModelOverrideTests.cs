using System.Reflection;
using CasaEngine.Framework.Materials;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>A material chosen on a static model changes the parts that model generated, not those of a model attached under it.</summary>
public class NestedStaticModelOverrideTests
{
    private static readonly Guid Material = Guid.Parse("c1111111-1111-1111-1111-111111111111");

    // Two generated parts, the second under the first.
    internal static StaticModelComponent NewModel()
    {
        var model = new StaticModel { RootNode = new StaticModelNode { Name = "root", MeshIndex = 0 } };
        model.RootNode.Children.Add(new StaticModelNode { Name = "child", MeshIndex = 0 });
        model.Meshes.Add(new StaticModelMesh { Name = "Body", SlotName = "Body", MaterialSlotIndex = 0 });
        // Buffers need a GraphicsDevice, and the parts of this model draw nothing.
        typeof(StaticModel).GetField("_isInitialized", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, true);
        return new StaticModelComponent { StaticModel = model };
    }

    private static StaticModelSubMeshComponent[] Parts(StaticModelComponent component)
    {
        var first = component.Children.OfType<StaticModelSubMeshComponent>().Single(part => part.IsGeneratedFromModel);
        var second = first.Children.OfType<StaticModelSubMeshComponent>().Single(part => part.IsGeneratedFromModel);
        return [first, second];
    }

    private static void Attach(SceneComponent parent, StaticModelComponent model)
    {
        parent.AddChildComponent(model);
        model.InitializeWithWorld(parent.Owner.World);
    }

    // Stands for what a part is drawn with: a refresh of the part replaces it.
    private static Dictionary<int, MaterialBase>[] Mark(StaticModelSubMeshComponent[] parts)
        => parts.Select(part =>
        {
            var drawn = new Dictionary<int, MaterialBase>();
            part.MaterialOverridesBySlotIndex = drawn;
            return drawn;
        }).ToArray();

    [Theory]
    [InlineData("child")]
    [InlineData("part")]
    [InlineData("deepPart")]
    [InlineData("plain")]
    [InlineData("secondLevel")]
    public void AChoiceOnTheOuterModel_LeavesTheInnerModelAsItIsDrawn(string place)
    {
        var outer = AssetChosenInWorldTests.Enter(AssetChosenInWorldTests.NewManager(), NewModel());
        var outerParts = Parts(outer);
        var inner = NewModel();
        SceneComponent parent = outer;
        switch (place)
        {
            case "part":
                parent = outerParts[0];
                break;
            case "deepPart":
                parent = outerParts[1];
                break;
            case "plain":
                parent = new StaticModelSubMeshComponent(); // made by hand, not by a model
                outer.AddChildComponent(parent);
                break;
            case "secondLevel":
                var middle = NewModel();
                Attach(outer, middle);
                parent = Parts(middle)[1];
                break;
        }

        Attach(parent, inner);
        var innerParts = Parts(inner);
        var innerDrawn = Mark(innerParts);
        var outerDrawn = Mark(outerParts);
        var slot = outer.GetMaterialSlots()[0];

        outer.SetMaterialOverride(slot, Material);

        Assert.All(innerParts.Zip(innerDrawn), pair => Assert.Same(pair.Second, pair.First.MaterialOverridesBySlotIndex));
        Assert.All(outerParts.Zip(outerDrawn), pair => Assert.NotSame(pair.Second, pair.First.MaterialOverridesBySlotIndex));

        outerDrawn = Mark(outerParts);
        outer.ClearMaterialOverride(slot);

        Assert.All(innerParts.Zip(innerDrawn), pair => Assert.Same(pair.Second, pair.First.MaterialOverridesBySlotIndex));
        Assert.All(outerParts.Zip(outerDrawn), pair => Assert.NotSame(pair.Second, pair.First.MaterialOverridesBySlotIndex));
    }
}
