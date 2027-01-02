using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Compilation;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Materials.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ProjectMaterialDefinitionTests : IDisposable
{
    private static readonly Guid DefinitionId = new("6f3a1c52-0d7e-4e1a-9a10-2b6a5c1d9e01");
    private static readonly Guid ShaderId = new("6f3a1c52-0d7e-4e1a-9a10-2b6a5c1d9e02");

    private readonly string _folder = Directory.CreateTempSubdirectory("casa-matdef").FullName;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;

    public ProjectMaterialDefinitionTests()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _folder;
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_folder, true);
    }

    private const string Shield = """
        {
          "version": 1,
          "name": "Energy shield",
          "shader_asset_id": "6f3a1c52-0d7e-4e1a-9a10-2b6a5c1d9e02",
          "surface": "Transparent",
          "two_sided": false,
          "parameters": [
            { "key": "color", "name": "Shield color", "type": "Color", "shader_parameter": "P_color", "default": { "r": 64, "g": 160, "b": 255, "a": 255 } },
            { "key": "power", "name": "Edge width", "type": "Float", "shader_parameter": "P_power", "default": 3, "min": 0.5, "max": 8 },
            { "key": "pattern", "name": "Pattern", "type": "Texture", "shader_parameter": "P_pattern", "empty_texture": "White" }
          ]
        }
        """;

    private void Publish(string json, Guid? id = null, string fileName = "shield.matdef")
    {
        File.WriteAllText(Path.Combine(_folder, fileName), json);
        AssetCatalog.AddInternal(id ?? DefinitionId, fileName, fileName);
    }

    private static MaterialAsset LoadMaterial(string properties)
    {
        var material = new MaterialAsset();
        material.Load(JsonHelper.ParseObject(
            $$"""
            { "id": "{{Guid.NewGuid()}}", "name": "shield", "definition_id": "{{DefinitionId}}", "queue": "Transparent",
              "properties": {{properties}} }
            """));
        return material;
    }

    [Fact]
    public void AParameterAddedToTheFile_HasItsRowOnceTheTypeIsReadAgain()
    {
        Publish(Shield);
        var rows = new MaterialDefinitionEditorRegistry();
        Assert.Equal(3, rows.GetDescriptors(DefinitionId.ToString()).Count);
        var added = JsonHelper.ParseObject(Shield);
        ((JArray)added["parameters"]!).Add(JObject.Parse(
            """{ "key": "speed", "name": "Speed", "type": "Float", "shader_parameter": "P_speed", "default": 2 }"""));
        File.WriteAllText(Path.Combine(_folder, "shield.matdef"), added.ToString());

        Assert.True(MaterialDefinitionRegistry.ReloadProjectDefinition(DefinitionId, out var failure));
        rows.Forget(DefinitionId.ToString());

        Assert.Null(failure);
        Assert.Contains(rows.GetDescriptors(DefinitionId.ToString()), row => row.Definition.Key == "speed");
        Assert.Equal(MaterialValue.FromFloat(2f), LoadMaterial("{}").GetPropertyValueOrDefault("speed"));
    }

    [Fact]
    public void AFileThatCannotBeReadAnyMore_KeepsTheLastValidType()
    {
        Publish(Shield);
        var material = LoadMaterial("""{ "power": 5 }""");
        var valid = material.GetRequiredDefinition();
        File.WriteAllText(Path.Combine(_folder, "shield.matdef"), "{ \"version\": 1,");

        Assert.False(MaterialDefinitionRegistry.ReloadProjectDefinition(DefinitionId, out var failure));

        Assert.Contains("shield.matdef", failure);
        Assert.Same(valid, material.GetRequiredDefinition());
        Assert.Same(valid, LoadMaterial("{}").GetRequiredDefinition());

        File.WriteAllText(Path.Combine(_folder, "shield.matdef"), Shield);
        Assert.True(MaterialDefinitionRegistry.ReloadProjectDefinition(DefinitionId, out _));
        Assert.NotSame(valid, material.GetRequiredDefinition());
    }

    [Fact]
    public void AMaterialOfAProjectType_ReadsItsValuesAndTheDefaults()
    {
        Publish(Shield);

        var material = LoadMaterial("""{ "power": 5 }""");

        var definition = material.GetRequiredDefinition();
        Assert.Equal("Energy shield", definition.DisplayName);
        Assert.Equal(ShaderId, definition.Project.ShaderAssetId);
        Assert.Equal(MaterialSurfaceMode.Transparent, definition.Project.Surface);
        Assert.False(definition.Project.TwoSided);
        Assert.Equal(MaterialValue.FromFloat(5f), material.GetPropertyValueOrDefault("power"));
        Assert.Equal(MaterialValue.FromColor(new Color(64, 160, 255, 255)), material.GetPropertyValueOrDefault("color"));
        Assert.Equal(MaterialValue.FromTextureId(Guid.Empty), material.GetPropertyValueOrDefault("pattern"));
        Assert.Empty(material.Validate());
        Assert.Same(definition, MaterialDefinitionRegistry.GetRequiredById(DefinitionId.ToString().ToUpperInvariant()));
        Assert.DoesNotContain(MaterialDefinitionRegistry.All, other => other.Project != null);
    }

    [Theory]
    [InlineData("Opaque", RenderQueue.Opaque, "Opaque", "Default")]
    [InlineData("Masked", RenderQueue.AlphaTest, "Opaque", "Default")]
    [InlineData("Transparent", RenderQueue.Transparent, "NonPremultiplied", "Read")]
    [InlineData("Additive", RenderQueue.Transparent, "Additive", "Read")]
    public void TheSurfaceModeOfTheType_FixesTheStatesWhateverTheMaterialSays(string surface, RenderQueue queue, string blend, string depth)
    {
        Publish(Shield.Replace("\"surface\": \"Transparent\"", $"\"surface\": \"{surface}\""));
        var material = LoadMaterial("{}");
        material.Queue = RenderQueue.Overlay;
        material.BlendStateName = "AlphaBlend";

        var state = MaterialRenderStateResolver.Resolve(material, material.GetRequiredDefinition(), new Dictionary<string, MaterialValue>());

        Assert.Equal(queue, state.Queue);
        Assert.Equal(blend, state.BlendStateName);
        Assert.Equal(depth, state.DepthStencilStateName);
        Assert.Equal("CullCounterClockwise", state.RasterizerStateName);
    }

    [Fact]
    public void WithoutASurfaceMode_TheStatesOfTheMaterialApply()
    {
        Publish(Shield.Replace("\"surface\": \"Transparent\",", string.Empty).Replace("\"two_sided\": false,", string.Empty));
        var material = LoadMaterial("{}");
        material.Queue = RenderQueue.AlphaTest;

        var state = MaterialRenderStateResolver.Resolve(material, material.GetRequiredDefinition(), new Dictionary<string, MaterialValue>());

        Assert.Equal(RenderQueue.AlphaTest, state.Queue);
        Assert.Null(state.RasterizerStateName);
    }

    [Fact]
    public void ATypeWithoutAnyParameter_IsAccepted()
    {
        Publish("""{ "version": 1, "name": "Flat", "shader_asset_id": "6f3a1c52-0d7e-4e1a-9a10-2b6a5c1d9e02" }""");

        var definition = MaterialDefinitionRegistry.GetRequiredById(DefinitionId.ToString());

        Assert.Empty(definition.Properties);
        Assert.Null(definition.Project.Surface);
        Assert.Null(definition.Project.TwoSided);
    }

    [Fact]
    public void ARemovedParameterOrAValueOfAnotherType_LeavesTheOtherValuesAndIsNotSavedAgain()
    {
        Publish(Shield);

        var material = LoadMaterial("""{ "power": true, "gone": 2, "color": { "r": 1, "g": 2, "b": 3, "a": 4 } }""");

        Assert.Equal(MaterialValue.FromFloat(3f), material.GetPropertyValueOrDefault("power"));
        Assert.Equal(MaterialValue.FromColor(new Color(1, 2, 3, 4)), material.GetPropertyValueOrDefault("color"));
        var node = new JObject();
        MaterialAssetJsonWriter.Save(material, node);
        Assert.Equal(new[] { "color" }, ((JObject)node["properties"]!).Properties().Select(property => property.Name));
        Assert.Equal(DefinitionId.ToString(), node["definition_id"]!.Value<string>());
    }

    [Theory]
    [InlineData("Color", """{ "x": 1, "y": 2, "z": 3, "w": 4 }""")]
    [InlineData("Vector4", """{ "r": 1, "g": 2, "b": 3, "a": 4 }""")]
    [InlineData("Color", """{ "r": 300, "g": 2, "b": 3, "a": 4 }""")]
    [InlineData("Color", """{ "r": "red", "g": 2, "b": 3, "a": 4 }""")]
    [InlineData("Vector2", """{ "x": 1, "z": 2 }""")]
    [InlineData("Vector3", """{ "x": 1, "y": {}, "z": 2 }""")]
    [InlineData("Float", "99999999999999999999")]
    public void AValueWrittenForAnotherType_LeavesTheMaterialReadable(string type, string written)
    {
        Publish(Shield.Replace("\"type\": \"Color\"", $"\"type\": \"{type}\"")
            .Replace(", \"default\": { \"r\": 64, \"g\": 160, \"b\": 255, \"a\": 255 }", string.Empty));

        var material = LoadMaterial($$"""{ "color": {{written}}, "power": 5 }""");

        Assert.Equal(MaterialValue.FromFloat(5f), material.GetPropertyValueOrDefault("power"));
        var node = new JObject();
        MaterialAssetJsonWriter.Save(material, node);
        Assert.Equal(new[] { "power" }, ((JObject)node["properties"]!).Properties().Select(property => property.Name));
    }

    [Theory]
    [InlineData("\"version\": 1", "\"version\": 99999999999", "version")]
    [InlineData("\"version\": 1", "\"version\": 99999999999999999999", "version")]
    [InlineData("\"max\": 8", "\"max\": 99999999999999999999", "parameters[1].max")]
    [InlineData("\"default\": 3", "\"default\": 99999999999999999999", "parameters[1].default")]
    public void ANumberTooLargeInTheFile_KeepsTheLastValidType(string search, string replacement, string field)
    {
        Publish(Shield);
        var valid = MaterialDefinitionRegistry.GetRequiredById(DefinitionId.ToString());
        File.WriteAllText(Path.Combine(_folder, "shield.matdef"), Shield.Replace(search, replacement));

        Assert.False(MaterialDefinitionRegistry.ReloadProjectDefinition(DefinitionId, out var failure));

        Assert.Contains("shield.matdef", failure);
        Assert.Contains($"'{field}'", failure);
        Assert.Same(valid, MaterialDefinitionRegistry.GetRequiredById(DefinitionId.ToString()));
    }

    [Theory]
    [InlineData(20f, 8f)]
    [InlineData(0f, 0.5f)]
    public void AValueOutsideTheBounds_IsBroughtToTheNearestOne_AndSaidOnce(float read, float kept)
    {
        Publish(Shield);
        using var warnings = new Warnings();

        var material = LoadMaterial($$"""{ "power": {{read.ToString(CultureInfo.InvariantCulture)}} }""");
        var written = new JObject();
        MaterialAssetJsonWriter.Save(material, written);

        Assert.Equal(kept, written["properties"]!["power"]!.Value<float>());
        Assert.Equal(MaterialValue.FromFloat(kept), material.GetPropertyValueOrDefault("power"));
        var warning = Assert.Single(warnings.Of("power"));
        Assert.Contains("shield", warning);
        Assert.Contains($"{read.ToString(CultureInfo.InvariantCulture)} was read", warning);
        Assert.Contains($"{kept.ToString(CultureInfo.InvariantCulture)} is used", warning);
    }

    [Fact]
    public void AnObjectValueOutsideTheBounds_IsBroughtToTheNearestOne_SaidOnce_WithoutFurtherAllocation()
    {
        Publish(Shield);
        var material = LoadMaterial("""{ "power": 4 }""");
        var instance = new MaterialInstanceData();
        instance.SetPropertyOverride("power", MaterialValue.FromFloat(0f));
        var block = new MaterialPropertyBlock();
        using var warnings = new Warnings();

        MaterialInstancePropertyBlockMapper.Apply(block, material, instance);
        MaterialInstancePropertyBlockMapper.Apply(block, material, instance);

        // The block boxes its values: a value out of bounds must cost no more than one inside them.
        var inside = new MaterialInstanceData();
        inside.SetPropertyOverride("power", MaterialValue.FromFloat(2f));
        var insideBlock = new MaterialPropertyBlock();
        MaterialInstancePropertyBlockMapper.Apply(insideBlock, material, inside);

        Assert.Equal(AllocatedByApplying(insideBlock, material, inside), AllocatedByApplying(block, material, instance));
        Assert.True(block.TryGetFloat("P_power", out float power));
        Assert.Equal(0.5f, power);
        var warning = Assert.Single(warnings.Of("power"));
        Assert.Contains("0 was read", warning);
        Assert.Contains("0.5 is used", warning);
    }

    private static long AllocatedByApplying(MaterialPropertyBlock block, MaterialAsset material, MaterialInstanceData instance)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            MaterialInstancePropertyBlockMapper.Apply(block, material, instance);
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    // The bounds of a type that is read again may be narrower than a value the material already holds.
    [Fact]
    public void BoundsNarrowedAfterTheMaterialWasRead_BindItsValueToo()
    {
        Publish(Shield);
        var material = LoadMaterial("""{ "power": 7 }""");
        File.WriteAllText(Path.Combine(_folder, "shield.matdef"), Shield.Replace("\"max\": 8", "\"max\": 5"));
        Assert.True(MaterialDefinitionRegistry.ReloadProjectDefinition(DefinitionId, out _));
        using var warnings = new Warnings();

        var runtime = (ParameterMaterial)new MaterialCompiler().CompileRuntimeMaterial(material, new AssetContentManager());

        Assert.Equal(5f, runtime.ValueAt(1).X);
        Assert.Contains("7 was read", Assert.Single(warnings.Of("power")));
    }

    [Theory]
    [InlineData("Float", "NaN")]
    [InlineData("Float", "Infinity")]
    [InlineData("Float", "-Infinity")]
    [InlineData("Vector3", """{ "x": 1, "y": NaN, "z": 2 }""")]
    public void AValueThatIsNotAFiniteNumber_IsIgnoredWithAWarning_AndTheDefaultApplies(string type, string written)
    {
        Publish(Shield.Replace("\"type\": \"Color\"", $"\"type\": \"{type}\"")
            .Replace(", \"default\": { \"r\": 64, \"g\": 160, \"b\": 255, \"a\": 255 }", string.Empty));
        string key = type == "Float" ? "power" : "color";
        using var warnings = new Warnings();

        var material = LoadMaterial($$"""{ "{{key}}": {{written}} }""");

        Assert.False(material.HasLocalPropertyValue(key));
        Assert.Contains("finite", Assert.Single(warnings.Of(key)));
    }

    [Fact]
    public void AnObjectValueThatIsNotAFiniteNumber_IsIgnoredWithAWarning()
    {
        Publish(Shield);
        var material = LoadMaterial("""{ "power": 4 }""");
        var instance = new MaterialInstanceData();
        instance.SetPropertyOverride("power", MaterialValue.FromFloat(float.NaN));
        var block = new MaterialPropertyBlock();
        using var warnings = new Warnings();

        MaterialInstancePropertyBlockMapper.Apply(block, material, instance);

        Assert.True(block.IsEmpty);
        Assert.Contains("finite", Assert.Single(warnings.Of("power")));
    }

    [Fact]
    public void AValueGivenByCodeThatIsNotAFiniteNumber_IsNotDrawn()
    {
        Publish(Shield);
        var material = LoadMaterial("{}");
        material.SetPropertyValue("power", MaterialValue.FromFloat(float.NaN));
        using var warnings = new Warnings();

        var runtime = (ParameterMaterial)new MaterialCompiler().CompileRuntimeMaterial(material, new AssetContentManager());

        Assert.Equal(3f, runtime.ValueAt(1).X);
        Assert.Contains("finite", Assert.Single(warnings.Of("power")));
    }

    [Theory]
    [InlineData("\"default\": 3", "\"default\": NaN", "parameters[1].default")]
    [InlineData("\"min\": 0.5", "\"min\": -Infinity", "parameters[1].min")]
    [InlineData("\"max\": 8", "\"max\": NaN", "parameters[1].max")]
    public void ADefinitionWithANumberThatIsNotFinite_IsRefused(string search, string replacement, string field)
    {
        Publish(Shield.Replace(search, replacement));

        var exception = Assert.Throws<InvalidDataException>(() => MaterialDefinitionRegistry.GetRequiredById(DefinitionId.ToString()));

        Assert.Contains($"'{field}'", exception.Message);
    }

    [Theory]
    [InlineData(20f)]
    [InlineData(float.NaN)]
    public void AWarningAboutTheValueOfAnObject_NamesItsEntityAndComponent_ForEachObject(float given)
    {
        Publish(Shield);
        var material = LoadMaterial("""{ "power": 4 }""");
        var instance = new MaterialInstanceData();
        instance.SetPropertyOverride("power", MaterialValue.FromFloat(given));
        using var warnings = new Warnings();

        foreach (string name in new[] { "Left shield", "Right shield" })
        {
            var entity = new Entity { Name = name };
            var component = new StaticModelComponent();
            entity.AddComponent(component);
            MaterialInstancePropertyBlockMapper.Create(material, instance, null, component);
            MaterialInstancePropertyBlockMapper.Create(material, instance, null, component);
        }

        var said = warnings.Of("power").ToArray();
        Assert.Equal(2, said.Length);
        Assert.Contains("'Left shield'", said[0]);
        Assert.Contains("StaticModelComponent", said[0]);
        Assert.Contains("'Right shield'", said[1]);
    }

    [Fact]
    public void EachIgnoredValue_IsWarnedOncePerMaterialAndKey()
    {
        var material = Guid.NewGuid();

        Assert.True(MaterialDefinitionRegistry.ShouldWarnIgnoredValue(material, "gone"));
        Assert.False(MaterialDefinitionRegistry.ShouldWarnIgnoredValue(material, "gone"));
        Assert.True(MaterialDefinitionRegistry.ShouldWarnIgnoredValue(material, "other"));
        Assert.True(MaterialDefinitionRegistry.ShouldWarnIgnoredValue(Guid.NewGuid(), "gone"));
    }

    [Fact]
    public void ABuiltInType_StillRefusesAnUnknownKey()
    {
        var material = new MaterialAsset();

        Assert.Throws<KeyNotFoundException>(() => material.Load(JsonHelper.ParseObject(
            $$"""{ "id": "{{Guid.NewGuid()}}", "name": "m", "definition_id": "unlit-texture", "properties": { "gone": 1 } }""")));
    }

    [Fact]
    public void AnotherProject_ForgetsTheTypes()
    {
        Publish(Shield);
        var first = MaterialDefinitionRegistry.GetRequiredById(DefinitionId.ToString());

        AssetCatalog.ClearInternal();

        Assert.False(MaterialDefinitionRegistry.TryGetById(DefinitionId.ToString(), out _));
        Publish(Shield.Replace("Energy shield", "Other shield"));
        var second = MaterialDefinitionRegistry.GetRequiredById(DefinitionId.ToString());
        Assert.NotSame(first, second);
        Assert.Equal("Other shield", second.DisplayName);
    }

    [Theory]
    [InlineData("\"version\": 1", "\"version\": 2", "version")]
    [InlineData("\"key\": \"power\"", "\"key\": \"COLOR\"", "parameters[1].key")]
    [InlineData("\"type\": \"Float\"", "\"type\": \"Matrix\"", "parameters[1].type")]
    [InlineData("\"type\": \"Float\"", "\"type\": \"Enum\"", "parameters[1].type")]
    [InlineData("P_power", "FogColor", "parameters[1].shader_parameter")]
    [InlineData("P_power", "MaterialTime", "parameters[1].shader_parameter")]
    [InlineData("P_power", "Alpha", "parameters[1].shader_parameter")]
    [InlineData("P_power", "P_color", "parameters[1].shader_parameter")]
    [InlineData("\"default\": 3", "\"default\": true", "parameters[1].default")]
    [InlineData("\"default\": 3", "\"default\": 9", "parameters[1].default")]
    [InlineData("\"min\": 0.5", "\"min\": 80", "parameters[1].min")]
    [InlineData("\"surface\": \"Transparent\"", "\"surface\": \"Glass\"", "surface")]
    public void AFileWithAMistake_IsRefusedAndTheMessageNamesTheFileAndTheField(string search, string replacement, string field)
    {
        Publish(Shield.Replace(search, replacement));

        var exception = Assert.Throws<InvalidDataException>(() => MaterialDefinitionRegistry.GetRequiredById(DefinitionId.ToString()));

        Assert.Contains("shield.matdef", exception.Message);
        Assert.Contains($"'{field}'", exception.Message);
        Assert.False(MaterialDefinitionRegistry.TryGetById(DefinitionId.ToString(), out _));
    }

    [Fact]
    public void ReadingWritingAndReadingAgain_GivesTheSameBytes()
    {
        var first = ProjectMaterialDefinitionJsonSerializer.Load(JsonHelper.ParseObject(Shield), "shield.matdef");
        var written = new JObject();
        ProjectMaterialDefinitionJsonWriter.Save(first, written);

        var second = ProjectMaterialDefinitionJsonSerializer.Load(JsonHelper.ParseObject(written.ToString()), "shield.matdef");
        var writtenAgain = new JObject();
        ProjectMaterialDefinitionJsonWriter.Save(second, writtenAgain);

        Assert.Equal(written.ToString(), writtenAgain.ToString());
        Assert.Equal(first.Name, second.Name);
        Assert.Equal(first.ShaderAssetId, second.ShaderAssetId);
        Assert.Equal(first.Surface, second.Surface);
        Assert.Equal(first.TwoSided, second.TwoSided);
        Assert.Equal(first.Parameters, second.Parameters);
    }

    private sealed class Warnings : ILogger, IDisposable
    {
        private readonly List<string> _messages = [];

        public Warnings() => Logs.AddLogger(this);

        public IEnumerable<string> Of(string setting) => _messages.Where(message => message.Contains($"'{setting}'"));

        public void Dispose() => Logs.RemoveLogger(this);

        public void WriteWarning(string msg) => _messages.Add(msg);

        public void WriteError(string msg)
        {
        }

        public void Close()
        {
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }
    }
}
