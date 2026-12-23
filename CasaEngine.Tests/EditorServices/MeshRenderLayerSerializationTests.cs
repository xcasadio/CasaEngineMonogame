using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

public class MeshRenderLayerSerializationTests
{
    private static PrimitiveComponent CreateComponent(bool skinned) =>
        skinned ? new SkinnedMeshComponent() : new StaticModelComponent();

    private static void Configure(PrimitiveComponent component, MeshRenderLayer layer, int priority)
    {
        if (component is StaticModelComponent model)
        {
            model.RenderLayer = layer;
            model.BackgroundPriority = priority;
        }
        else
        {
            var mesh = (SkinnedMeshComponent)component;
            mesh.RenderLayer = layer;
            mesh.BackgroundPriority = priority;
        }
    }

    private static (MeshRenderLayer Layer, int Priority) Settings(PrimitiveComponent component) =>
        component is StaticModelComponent model
            ? (model.RenderLayer, model.BackgroundPriority)
            : (((SkinnedMeshComponent)component).RenderLayer, ((SkinnedMeshComponent)component).BackgroundPriority);

    private static JObject Save(PrimitiveComponent component)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { RootComponent = component }, node);
        return node;
    }

    private static PrimitiveComponent Load(JObject node)
    {
        var entity = new Entity();
        entity.Load(node);
        return (PrimitiveComponent)entity.RootComponent;
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 17)]
    [InlineData(false, -17)]
    [InlineData(false, int.MinValue)]
    [InlineData(false, int.MaxValue)]
    [InlineData(true, 0)]
    [InlineData(true, 17)]
    [InlineData(true, -17)]
    [InlineData(true, int.MinValue)]
    [InlineData(true, int.MaxValue)]
    public void Background_RoundTripsAndClones(bool skinned, int priority)
    {
        var component = CreateComponent(skinned);
        Configure(component, MeshRenderLayer.Background, priority);

        var node = Save(component);
        var root = node["root_component"]!;
        Assert.Equal("background", root["render_layer"]!.Value<string>());
        if (priority == 0)
        {
            Assert.Null(root["background_priority"]);
        }
        else
        {
            Assert.Equal(priority, root["background_priority"]!.Value<int>());
        }

        var loaded = Load(node);
        Assert.Equal((MeshRenderLayer.Background, priority), Settings(loaded));
        Assert.Equal((MeshRenderLayer.Background, priority), Settings((PrimitiveComponent)loaded.Clone()));

        Configure(loaded, MeshRenderLayer.Default, priority);
        var defaultRoot = Save(loaded)["root_component"]!;
        Assert.Null(defaultRoot["render_layer"]);
        Assert.Null(defaultRoot["background_priority"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegacyAndExplicitDefault_KeepDefaultsAndAcceptPriority(bool skinned)
    {
        var node = Save(CreateComponent(skinned));
        Assert.Equal((MeshRenderLayer.Default, 0), Settings(Load(node)));

        var root = node["root_component"]!;
        root["render_layer"] = "default";
        root["background_priority"] = -8;
        var loaded = Load(node);
        Assert.Equal((MeshRenderLayer.Default, -8), Settings(loaded));
        var saved = Save(loaded)["root_component"]!;
        Assert.Null(saved["render_layer"]);
        Assert.Null(saved["background_priority"]);
    }

    [Theory]
    [InlineData(false, "render_layer", "\"other\"")]
    [InlineData(false, "render_layer", "\"Background\"")]
    [InlineData(false, "render_layer", "null")]
    [InlineData(false, "render_layer", "1")]
    [InlineData(false, "background_priority", "null")]
    [InlineData(false, "background_priority", "1.5")]
    [InlineData(false, "background_priority", "1.0")]
    [InlineData(false, "background_priority", "\"1\"")]
    [InlineData(false, "background_priority", "2147483648")]
    [InlineData(false, "background_priority", "-2147483649")]
    [InlineData(false, "background_priority", "999999999999999999999999999999")]
    [InlineData(true, "render_layer", "\"other\"")]
    [InlineData(true, "render_layer", "\"Background\"")]
    [InlineData(true, "render_layer", "null")]
    [InlineData(true, "render_layer", "1")]
    [InlineData(true, "background_priority", "null")]
    [InlineData(true, "background_priority", "1.5")]
    [InlineData(true, "background_priority", "1.0")]
    [InlineData(true, "background_priority", "\"1\"")]
    [InlineData(true, "background_priority", "2147483648")]
    [InlineData(true, "background_priority", "-2147483649")]
    [InlineData(true, "background_priority", "999999999999999999999999999999")]
    public void InvalidData_FailsEntityLoadWithContext(bool skinned, string field, string json)
    {
        var node = Save(CreateComponent(skinned));
        var value = JToken.Parse(json);
        node["root_component"]![field] = value;

        var error = Assert.Throws<InvalidDataException>(() => Load(node));
        Assert.Contains(skinned ? nameof(SkinnedMeshComponent) : nameof(StaticModelComponent), error.Message);
        Assert.Contains(field, error.Message);
        Assert.Contains(value.ToString(Formatting.None), error.Message);
        Assert.Contains("expected", error.Message);
    }

    [Fact]
    public void ComponentsSharingModels_KeepIndependentSettings()
    {
        var staticModel = new StaticModel();
        var staticA = new StaticModelComponent { StaticModel = staticModel };
        var staticB = new StaticModelComponent { StaticModel = staticModel };
        var skinnedModel = new SkinnedMesh();
        var skinnedA = new SkinnedMeshComponent { SkinnedMesh = skinnedModel };
        var skinnedB = new SkinnedMeshComponent { SkinnedMesh = skinnedModel };

        Configure(staticA, MeshRenderLayer.Background, 3);
        Configure(skinnedA, MeshRenderLayer.Background, -3);

        Assert.Same(staticA.StaticModel, staticB.StaticModel);
        Assert.Same(skinnedA.SkinnedMesh, skinnedB.SkinnedMesh);
        Assert.Equal((MeshRenderLayer.Default, 0), Settings(staticB));
        Assert.Equal((MeshRenderLayer.Default, 0), Settings(skinnedB));
        Assert.Equal((MeshRenderLayer.Background, 3), Settings(Load(Save(staticA))));
        Assert.Equal((MeshRenderLayer.Background, -3), Settings(Load(Save(skinnedA))));
    }
}
