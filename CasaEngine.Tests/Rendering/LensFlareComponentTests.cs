using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0186: the settings of <see cref="LensFlareComponent"/>, its clone, its reading, and its writing by the editor
/// (<see cref="EditorEntityJsonSerializer"/> and <see cref="EditorWorldWriter"/>), keys at their default left out.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class LensFlareComponentTests
{
    private static readonly Guid SunTexture = Guid.Parse("0f1a0000-0000-4000-8000-000000000011");
    private static readonly Guid GlowTexture = Guid.Parse("0f1a0000-0000-4000-8000-000000000012");
    private static readonly Guid RingTexture = Guid.Parse("0f1a0000-0000-4000-8000-000000000013");

    private static LensFlareComponent CreateConfigured()
    {
        var component = new LensFlareComponent
        {
            Name = "Sun flare",
            CameraRelative = true,
            Intensity = 0.8f,
            Size = 250f / 1024f,
            EdgeFadeStart = 1f / 1.75f,
            LocalPosition = new Vector3(1f, 2f, 3f),
        };
        component.Elements.Add(new LensFlareElement
        {
            TextureAssetId = SunTexture,
            Position = 1f,
            Scale = 0.9f,
            Color = new Color((byte)255, (byte)255, (byte)255, (byte)255),
            Intensity = 0.75f,
            FadesAtScreenEdge = false,
        });
        component.Elements.Add(new LensFlareElement
        {
            TextureAssetId = GlowTexture,
            Position = 1.2f,
            Scale = 0.55f,
            Color = new Color((byte)255, (byte)200, (byte)100, (byte)200),
        });
        component.Elements.Add(new LensFlareElement
        {
            TextureAssetId = RingTexture,
            Position = -0.5f,
            Scale = 0.2f,
            Color = new Color((byte)10, (byte)20, (byte)30, (byte)40),
            Intensity = 0.5625f,
        });
        return component;
    }

    private static void AssertSameElements(IReadOnlyList<LensFlareElement> expected, IReadOnlyList<LensFlareElement> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].TextureAssetId, actual[i].TextureAssetId);
            Assert.Equal(expected[i].Position, actual[i].Position);
            Assert.Equal(expected[i].Scale, actual[i].Scale);
            Assert.Equal(expected[i].Color, actual[i].Color);
            Assert.Equal(expected[i].Intensity, actual[i].Intensity);
            Assert.Equal(expected[i].FadesAtScreenEdge, actual[i].FadesAtScreenEdge);
        }
    }

    private static void AssertSameSettings(LensFlareComponent expected, LensFlareComponent actual)
    {
        Assert.Equal(expected.CameraRelative, actual.CameraRelative);
        Assert.Equal(expected.Intensity, actual.Intensity);
        Assert.Equal(expected.Size, actual.Size);
        Assert.Equal(expected.EdgeFadeStart, actual.EdgeFadeStart);
        AssertSameElements(expected.Elements, actual.Elements);
    }

    // ---- settings and clone ----

    [Fact]
    public void TheDefaults_AreThoseOfTheContract()
    {
        var component = new LensFlareComponent();

        Assert.False(component.CameraRelative);
        Assert.Equal(1f, component.Intensity);
        Assert.Equal(0.25f, component.Size);
        Assert.Equal(LensFlareComponent.DefaultSize, component.Size);
        Assert.Equal(0f, component.EdgeFadeStart);
        Assert.Empty(component.Elements);
        Assert.Null(component.RegisteredRenderer);

        var element = new LensFlareElement();
        Assert.Equal(Guid.Empty, element.TextureAssetId);
        Assert.Equal(0f, element.Position);
        Assert.Equal(0f, element.Scale);
        Assert.Equal(Color.White, element.Color);
        Assert.Equal(1f, element.Intensity);
        Assert.True(element.FadesAtScreenEdge);
    }

    [Fact]
    public void Clone_CopiesTheSettings_AndTheElementsInDepth()
    {
        var original = CreateConfigured();

        var clone = original.Clone();

        AssertSameSettings(original, clone);
        Assert.Equal(original.LocalPosition, clone.LocalPosition);
        Assert.NotSame(original.Elements, clone.Elements);
        for (var i = 0; i < original.Elements.Count; i++)
        {
            Assert.NotSame(original.Elements[i], clone.Elements[i]);
        }

        clone.Elements[0].Scale = 0.1f;
        Assert.Equal(0.9f, original.Elements[0].Scale);
        Assert.Null(clone.RegisteredRenderer);
    }

    // ---- reading ----

    /// <summary>The node the editor writes for a default flare (with the transform a scene component requires), its
    /// <c>elements</c> removed, then <paramref name="keys"/> set.</summary>
    private static JObject ComponentNode(params (string Key, JToken Value)[] keys)
    {
        var node = (JObject)SaveAsRoot(new LensFlareComponent(), out _)["root_component"]!;
        node.Remove("elements");
        foreach (var (key, value) in keys)
        {
            node[key] = value;
        }

        return node;
    }

    private static JObject ElementNode(params (string Key, JToken Value)[] keys)
    {
        var node = new JObject
        {
            ["texture_asset_id"] = SunTexture.ToString(),
            ["position"] = 1f,
            ["scale"] = 0.5f,
            ["color"] = new JObject { ["r"] = 1, ["g"] = 2, ["b"] = 3, ["a"] = 4 },
        };
        foreach (var (key, value) in keys)
        {
            if (value == null)
            {
                node.Remove(key);
            }
            else
            {
                node[key] = value;
            }
        }

        return node;
    }

    [Fact]
    public void Load_WithoutTheOptionalKeys_GivesTheDefaults()
    {
        var component = new LensFlareComponent();

        component.Load(ComponentNode());

        Assert.False(component.CameraRelative);
        Assert.Equal(1f, component.Intensity);
        Assert.Equal(LensFlareComponent.DefaultSize, component.Size);
        Assert.Equal(0f, component.EdgeFadeStart);
        Assert.Empty(component.Elements);
    }

    [Fact]
    public void Load_AnElementWithoutItsOptionalKeys_GivesTheirDefaults()
    {
        var component = new LensFlareComponent();

        component.Load(ComponentNode(("elements", new JArray(ElementNode()))));

        var element = Assert.Single(component.Elements);
        Assert.Equal(SunTexture, element.TextureAssetId);
        Assert.Equal(1f, element.Position);
        Assert.Equal(0.5f, element.Scale);
        Assert.Equal(new Color((byte)1, (byte)2, (byte)3, (byte)4), element.Color);
        Assert.Equal(1f, element.Intensity);
        Assert.True(element.FadesAtScreenEdge);
    }

    [Theory]
    [InlineData("color")]
    [InlineData("texture_asset_id")]
    [InlineData("position")]
    [InlineData("scale")]
    public void Load_AnElementWithoutARequiredKey_Throws(string key)
    {
        var component = new LensFlareComponent();
        var node = ComponentNode(("elements", new JArray(ElementNode((key, null)))));

        Assert.Throws<InvalidDataException>(() => component.Load(node));
    }

    public static TheoryData<string, JToken> MalformedComponentValues => new()
    {
        { "camera_relative", "yes" },
        { "intensity", "bright" },
        { "size", true },
        { "edge_fade_start", new JArray() },
        { "elements", new JObject() },
    };

    [Theory]
    [MemberData(nameof(MalformedComponentValues))]
    public void Load_AMalformedSetting_Throws(string key, JToken value)
    {
        var component = new LensFlareComponent();

        Assert.Throws<InvalidDataException>(() => component.Load(ComponentNode((key, value))));
    }

    public static TheoryData<string, JToken> MalformedElementValues => new()
    {
        { "texture_asset_id", "not a guid" },
        { "position", "far" },
        { "scale", double.NaN },
        { "color", "white" },
        { "color", new JObject { ["r"] = 1, ["g"] = 2, ["b"] = 3 } },
        { "color", new JObject { ["r"] = 256, ["g"] = 2, ["b"] = 3, ["a"] = 4 } },
        { "color", new JObject { ["r"] = 1.5, ["g"] = 2, ["b"] = 3, ["a"] = 4 } },
        { "intensity", "half" },
        { "fades_at_screen_edge", 1 },
    };

    [Theory]
    [MemberData(nameof(MalformedElementValues))]
    public void Load_AMalformedElementValue_Throws(string key, JToken value)
    {
        var component = new LensFlareComponent();
        var node = ComponentNode(("elements", new JArray(ElementNode((key, value)))));

        Assert.Throws<InvalidDataException>(() => component.Load(node));
    }

    [Fact]
    public void Load_AnEntryOfTheElementsThatIsNotAnObject_Throws()
    {
        var component = new LensFlareComponent();

        Assert.Throws<InvalidDataException>(() => component.Load(ComponentNode(("elements", new JArray(1)))));
    }

    // ---- writing ----

    private static JObject SaveAsRoot(LensFlareComponent component, out Entity entity)
    {
        entity = new Entity { Name = "Sun", RootComponent = component };
        var document = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, document);
        return document;
    }

    [Fact]
    public void SaveThenLoad_KeepsEverySetting()
    {
        var original = CreateConfigured();
        var document = SaveAsRoot(original, out _);

        var reloaded = new Entity();
        reloaded.Load(document);

        var component = Assert.IsType<LensFlareComponent>(reloaded.RootComponent);
        AssertSameSettings(original, component);
        Assert.Equal(new Vector3(1f, 2f, 3f), component.LocalPosition);
        Assert.Equal("Sun flare", component.Name);
    }

    [Fact]
    public void Save_LeavesOutTheKeysAtTheirDefault_AndAlwaysWritesTheElements()
    {
        var component = new LensFlareComponent();
        component.Elements.Add(new LensFlareElement { TextureAssetId = SunTexture, Position = 1f, Scale = 0.5f });
        var node = (JObject)SaveAsRoot(component, out _)["root_component"]!;

        Assert.False(node.ContainsKey("camera_relative"));
        Assert.False(node.ContainsKey("intensity"));
        Assert.False(node.ContainsKey("size"));
        Assert.False(node.ContainsKey("edge_fade_start"));

        var element = Assert.IsType<JObject>(Assert.Single(Assert.IsType<JArray>(node["elements"])));
        Assert.Equal(new[] { "texture_asset_id", "position", "scale", "color" }, element.Properties().Select(p => p.Name));
        Assert.Equal(new JObject { ["r"] = 255, ["g"] = 255, ["b"] = 255, ["a"] = 255 }.ToString(), element["color"]!.ToString());
    }

    [Fact]
    public void Save_WritesTheKeysThatDifferFromTheirDefault()
    {
        var node = (JObject)SaveAsRoot(CreateConfigured(), out _)["root_component"]!;

        Assert.True((bool)node["camera_relative"]!);
        Assert.Equal(0.8f, (float)node["intensity"]!);
        Assert.Equal(250f / 1024f, (float)node["size"]!);
        Assert.Equal(1f / 1.75f, (float)node["edge_fade_start"]!);

        var elements = Assert.IsType<JArray>(node["elements"]);
        Assert.Equal(3, elements.Count);
        Assert.Equal(0.75f, (float)elements[0]["intensity"]!);
        Assert.False((bool)elements[0]["fades_at_screen_edge"]!);
        Assert.False(((JObject)elements[1]).ContainsKey("intensity"));
        Assert.False(((JObject)elements[1]).ContainsKey("fades_at_screen_edge"));
        Assert.Equal(0.5625f, (float)elements[2]["intensity"]!);
    }

    [Fact]
    public void Save_WithoutElements_WritesAnEmptyArray()
    {
        var node = (JObject)SaveAsRoot(new LensFlareComponent(), out _)["root_component"]!;

        Assert.Empty(Assert.IsType<JArray>(node["elements"]));
    }

    [Fact]
    public void Save_ALensFlareComponentInTheListOfTheEntity_KeepsItsSettings()
    {
        var original = CreateConfigured();
        var entity = new Entity { Name = "Holder" };
        entity.AddComponent(original);
        var document = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, document);

        var reloaded = new Entity();
        reloaded.Load(document);

        AssertSameSettings(original, Assert.IsType<LensFlareComponent>(Assert.Single(reloaded.Components, c => c is LensFlareComponent)));
    }

    // ---- through the world writer ----

    private const string WorldFile = "LensFlare.world";

    private static void WithProject(Action<string> body)
    {
        string projectPath = Path.Combine(Path.GetTempPath(), "casa-lens-flare-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(projectPath);
        string previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = projectPath;
            body(projectPath);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(projectPath, recursive: true);
        }
    }

    [Fact]
    public void TheWorldWriter_WritesTheComponent_AndItLoadsBack()
    {
        WithProject(projectPath =>
        {
            var original = CreateConfigured();
            var entity = new Entity { Name = "Sun", RootComponent = original };

            EditorWorldWriter.SaveWorld(new World { Name = "Flare", FileName = WorldFile }, [entity]);

            var document = JObject.Parse(File.ReadAllText(Path.Combine(projectPath, WorldFile)));
            var entityNode = (JObject)((JArray)document["entity_references"]!)[0]["entity"]!;
            var reloaded = new Entity();
            reloaded.Load(entityNode);

            AssertSameSettings(original, Assert.IsType<LensFlareComponent>(reloaded.RootComponent));
        });
    }

    [Fact]
    public void AWorldWithoutTheComponent_HoldsNoneOfItsKeys()
    {
        WithProject(projectPath =>
        {
            var light = new Entity { Name = "Sun", RootComponent = new LightComponent { Name = "SunLight" } };
            var empty = new Entity { Name = "Empty" };

            EditorWorldWriter.SaveWorld(new World { Name = "Plain", FileName = WorldFile }, [light, empty]);

            var text = File.ReadAllText(Path.Combine(projectPath, WorldFile));
            Assert.DoesNotContain(nameof(LensFlareComponent), text);
            Assert.DoesNotContain("\"elements\"", text);
        });
    }
}
