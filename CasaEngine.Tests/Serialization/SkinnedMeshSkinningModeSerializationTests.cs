using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Serialization;

public class SkinnedMeshSkinningModeSerializationTests
{
    private static JObject Save(SkinnedMeshComponent component)
    {
        var entity = new Entity { RootComponent = component };
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        return (JObject)node["root_component"]!;
    }

    [Theory]
    [InlineData(SkinningModeSelection.LinearBlend)]
    [InlineData(SkinningModeSelection.DualQuaternion)]
    public void SaveThenLoad_KeepsTheChosenSkinningMode(SkinningModeSelection selection)
    {
        var node = Save(new SkinnedMeshComponent { SkinningModeSelection = selection });

        var loaded = (SkinnedMeshComponent)ElementFactory.Load<EntityComponent>(node);

        Assert.Equal(selection, loaded.SkinningModeSelection);
    }

    [Fact]
    public void Save_WithTheModelDefault_WritesNoSkinningKey()
    {
        var node = Save(new SkinnedMeshComponent());

        Assert.False(node.ContainsKey("skinning_mode_selection"));
    }
}
