using System.Text.Json;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;
using CasaEngine.Remote;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>ADR-0093, task T2.2: material creation, value bounds (security review S2-2) and the material commands.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorRemoteMaterialCommandsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-remote-material-" + Guid.NewGuid().ToString("N"));
    private readonly RemoteTestHost _host;
    private readonly EditorRemoteControl _control;
    private readonly List<Guid> _catalogEntries = new();
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;

    public EditorRemoteMaterialCommandsTests()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "project", "Materials"));
        _host = new RemoteTestHost { ProjectDirectory = Path.Combine(_directory, "project") };
        EngineEnvironment.ProjectPath = _host.ProjectDirectory;
        _control = new EditorRemoteControl(_host, Path.Combine(_directory, "discovery"));
    }

    public void Dispose()
    {
        _control.Dispose();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        foreach (Guid id in _catalogEntries)
        {
            AssetCatalog.RemoveInternal(id, out _);
        }

        Directory.Delete(_directory, recursive: true);
    }

    private Guid Catalog(string fileName, string name = null)
    {
        Guid id = Guid.NewGuid();
        AssetCatalog.AddInternal(id, name ?? "remote-material-test-" + id.ToString("N"), fileName);
        _catalogEntries.Add(id);
        string path = Path.Combine(_host.ProjectDirectory!, fileName.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{}");
        return id;
    }

    private RemoteResponse Call(string method, object parameters = null)
    {
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = method,
            Params = parameters == null ? null : RemoteMessageCodec.ToElement(parameters),
        });
        _control.Dispatcher.Enqueue(call);
        _control.Pump();
        Assert.True(call.IsCompleted);
        return call.Completion.Result;
    }

    private static JsonElement Ok(RemoteResponse response)
    {
        Assert.True(response.Error == null, response.Error?.ToString());
        return response.Result!.Value;
    }

    [Fact]
    public void Create_WritesTheMaterial_AndCataloguesIt()
    {
        string name = "RemoteMaterial" + Guid.NewGuid().ToString("N")[..8];

        var announced = new List<(string RelativePath, Guid AssetId)>();
        EventHandler<EditorAssetSavedEventArgs> onSaved = (_, e) => announced.Add((e.RelativePath, e.AssetId));
        EditorAssetWriterService.AssetSaved += onSaved;
        JsonElement result = Ok(Call("material.create", new { name, folder = "Materials" }));
        EditorAssetWriterService.AssetSaved -= onSaved;

        Guid id = result.GetProperty("asset_id").GetGuid();
        _catalogEntries.Add(id);
        string file = Path.Combine(_host.ProjectDirectory!, "Materials", name + ".material");
        Assert.True(File.Exists(file));
        Assert.Contains("\"definition_id\": \"lit-diffuse\"", File.ReadAllText(file));
        Assert.Equal(name, AssetCatalog.Get(id)!.Name);
        Assert.Equal("Materials/" + name + ".material", result.GetProperty("file").GetString());
        Assert.Equal((Path.Combine("Materials", name + ".material"), id), Assert.Single(announced));
    }

    [Fact]
    public void Create_WhoseCatalogCannotBeSaved_LeavesNeitherFileNorEntry()
    {
        string name = "RemoteMaterial" + Guid.NewGuid().ToString("N")[..8];
        _host.CatalogSaveFailure = new IOException("held");

        Assert.NotNull(Call("material.create", new { name, folder = "Materials" }).Error);

        Assert.Empty(Directory.GetFiles(_host.ProjectDirectory!, "*", SearchOption.AllDirectories));
        Assert.DoesNotContain(AssetCatalog.AssetInfos, info => string.Equals(info.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Security review S2-4: no catalogued name, no folder outside the project, no existing file, no unknown definition.</summary>
    [Fact]
    public void Create_RefusesCollisionsAndOutsideFolders()
    {
        string taken = "RemoteTaken" + Guid.NewGuid().ToString("N")[..8];
        Catalog("Other/whatever.sprite", taken);
        File.WriteAllText(Path.Combine(_host.ProjectDirectory!, "Materials", "Existing.material"), "{}");

        Assert.Equal(RemoteErrorReasons.InvalidArgument, Call("material.create", new { name = taken.ToLowerInvariant(), folder = "Materials" }).Error!.Data!.Reason);
        Assert.Equal(RemoteErrorReasons.InvalidArgument, Call("material.create", new { name = "Existing", folder = "Materials" }).Error!.Data!.Reason);
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("material.create", new { name = "X", folder = "../outside" }).Error!.Code);
        Assert.Equal(RemoteErrorReasons.NotFound, Call("material.create", new { name = "X", folder = "Missing" }).Error!.Data!.Reason);
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("material.create", new { name = "a/b", folder = "Materials" }).Error!.Code);
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("material.create", new { name = "Fresh", folder = "Materials", definition = "no-such-definition" }).Error!.Code);
        Assert.False(File.Exists(Path.Combine(_host.ProjectDirectory!, "Materials", "Fresh.material")));
    }

    /// <summary>
    /// Plan P7, security review S4-1: a folder with an empty segment, or a segment ending with a dot or a space, is refused
    /// before any file-system access, even when Windows would resolve it to a real folder; nothing is written or catalogued.
    /// </summary>
    [Theory]
    [InlineData("Materials/../Materials")]
    [InlineData("Materials/./Sub")]
    [InlineData("Materials//Sub")]
    [InlineData("Materials.")]
    [InlineData("Materials ")]
    [InlineData("Materials/...")]
    [InlineData("Materials/ /Sub")]
    public void Create_RefusesAFolderWithAnEmptySegmentOrASegmentEndingWithADotOrASpace(string folder)
    {
        Directory.CreateDirectory(Path.Combine(_host.ProjectDirectory!, "Materials", "Sub"));
        string name = "RemoteMaterial" + Guid.NewGuid().ToString("N")[..8];

        RemoteResponse response = Call("material.create", new { name, folder });

        Assert.Equal(RemoteErrorCodes.InvalidParams, response.Error!.Code);
        Assert.Contains("is not a valid folder", response.Error.Message);
        Assert.Equal(0, _host.CatalogSaves);
        Assert.Empty(Directory.GetFiles(_host.ProjectDirectory!, "*", SearchOption.AllDirectories));
        Assert.DoesNotContain(AssetCatalog.AssetInfos, info => string.Equals(info.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Plan P7: the root ('', '.', '/', '//'), a plain folder and a folder with a dot inside its name are accepted as before.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData(".", "")]
    [InlineData("/", "")]
    [InlineData("//", "")]
    [InlineData("Materials", "Materials/")]
    [InlineData("Materials/v1.2", "Materials/v1.2/")]
    [InlineData("Materials/.hidden", "Materials/.hidden/")]
    public void Create_AcceptsTheRootAPlainFolderAndAFolderWithADotInside(string folder, string expectedPrefix)
    {
        Directory.CreateDirectory(Path.Combine(_host.ProjectDirectory!, "Materials", "v1.2"));
        Directory.CreateDirectory(Path.Combine(_host.ProjectDirectory!, "Materials", ".hidden"));
        string name = "RemoteMaterial" + Guid.NewGuid().ToString("N")[..8];

        JsonElement result = Ok(Call("material.create", new { name, folder }));

        _catalogEntries.Add(result.GetProperty("asset_id").GetGuid());
        string expectedFile = expectedPrefix + name + ".material";
        Assert.Equal(expectedFile, result.GetProperty("file").GetString());
        Assert.True(File.Exists(Path.Combine(_host.ProjectDirectory!, expectedFile.Replace('/', Path.DirectorySeparatorChar))));
        Assert.Equal(1, _host.CatalogSaves);
    }

    [Fact]
    public void AMaterialOfAProjectType_IsCreatedFromItsFile_AndTheStatesOfTheTypeAreRefused()
    {
        Guid definitionId = Catalog("Materials/Shield.matdef");
        File.WriteAllText(Path.Combine(_host.ProjectDirectory!, "Materials", "Shield.matdef"), """
            { "version": 1, "name": "Shield", "shader_asset_id": "6f3a1c52-0d7e-4e1a-9a10-2b6a5c1d9e02", "surface": "Transparent" }
            """);
        MaterialDefinitionRegistry.ForgetProjectDefinitions();
        string name = "RemoteShield" + Guid.NewGuid().ToString("N")[..8];

        JsonElement result = Ok(Call("material.create", new { name, folder = "Materials", definition = "Materials/Shield.matdef" }));

        Guid materialId = result.GetProperty("asset_id").GetGuid();
        _catalogEntries.Add(materialId);
        string text = File.ReadAllText(Path.Combine(_host.ProjectDirectory!, "Materials", name + ".material"));
        Assert.Contains($"\"definition_id\": \"{definitionId}\"", text);
        Assert.Contains("\"cast_shadows\": false", text);

        _host.MaterialRenderStates = new MaterialAssetInspectorPanel.RenderStateSnapshot("Opaque", "Default", "CullCounterClockwise", "AnisotropicClamp", 0f, 0f);
        foreach (object refused in new object[]
        {
            new { asset = materialId.ToString(), blend_state = "Additive" },
            new { asset = materialId.ToString(), depth_stencil_state = "Default" },
        })
        {
            RemoteResponse response = Call("material.set_render_states", refused);
            Assert.Equal(RemoteErrorCodes.InvalidParams, response.Error!.Code);
            Assert.Contains(".matdef", response.Error.Message);
        }

        Assert.Empty(_host.MaterialRenderStateSets);

        Ok(Call("material.set_render_states", new { asset = materialId.ToString(), sampler_state = "PointClamp" }));
        Assert.Single(_host.MaterialRenderStateSets);

        // Without "two_sided" in the type, the draw takes the faces of the material: they can be set.
        Ok(Call("material.set_render_states", new { asset = materialId.ToString(), rasterizer_state = "CullNone" }));
        Assert.Equal(2, _host.MaterialRenderStateSets.Count);
    }

    [Fact]
    public void AMaterialOfAProjectTypeThatFixesTheFaces_RefusesTheRasterizerOnly()
    {
        Catalog("Materials/Sided.matdef");
        File.WriteAllText(Path.Combine(_host.ProjectDirectory!, "Materials", "Sided.matdef"), """
            { "version": 1, "name": "Sided", "shader_asset_id": "6f3a1c52-0d7e-4e1a-9a10-2b6a5c1d9e02", "two_sided": true }
            """);
        MaterialDefinitionRegistry.ForgetProjectDefinitions();
        string name = "RemoteSided" + Guid.NewGuid().ToString("N")[..8];
        JsonElement result = Ok(Call("material.create", new { name, folder = "Materials", definition = "Materials/Sided.matdef" }));
        Guid materialId = result.GetProperty("asset_id").GetGuid();
        _catalogEntries.Add(materialId);
        _host.MaterialRenderStates = new MaterialAssetInspectorPanel.RenderStateSnapshot("Opaque", "Default", "CullCounterClockwise", "AnisotropicClamp", 0f, 0f);

        RemoteResponse response = Call("material.set_render_states", new { asset = materialId.ToString(), rasterizer_state = "CullNone" });

        Assert.Equal(RemoteErrorCodes.InvalidParams, response.Error!.Code);
        Assert.Contains(".matdef", response.Error.Message);
        Ok(Call("material.set_render_states", new { asset = materialId.ToString(), blend_state = "Additive" }));
        Assert.Single(_host.MaterialRenderStateSets);
    }

    [Fact]
    public void Validate_BoundsEveryValueType()
    {
        var number = new MaterialPropertyDefinition("cutoff", "Cutoff", MaterialPropertyType.Float, MaterialPropertyGroup.Surface, minValue: 0f, maxValue: 1f);
        var integer = new MaterialPropertyDefinition("count", "Count", MaterialPropertyType.Integer, MaterialPropertyGroup.Surface, minValue: 1f, maxValue: 8f);
        var texture = new MaterialPropertyDefinition("albedo", "Albedo", MaterialPropertyType.Texture, MaterialPropertyGroup.Textures);
        var option = new MaterialPropertyDefinition("mode", "Mode", MaterialPropertyType.Enum, MaterialPropertyGroup.Surface,
            options: new[] { new MaterialPropertyOption("opaque", "Opaque"), new MaterialPropertyOption("cutout", "Cutout") });
        var vector = new MaterialPropertyDefinition("tint", "Tint", MaterialPropertyType.Vector3, MaterialPropertyGroup.Surface);
        var text = new MaterialPropertyDefinition("label", "Label", MaterialPropertyType.String, MaterialPropertyGroup.Surface);
        Guid textureId = Catalog("Textures/rock.texture");
        Guid spriteId = Catalog("Sprites/hero.sprite");

        Assert.Null(EditorRemoteMaterialCommands.Validate(number, MaterialValue.FromFloat(0.5f)));
        Assert.NotNull(EditorRemoteMaterialCommands.Validate(number, MaterialValue.FromFloat(float.NaN)));
        Assert.NotNull(EditorRemoteMaterialCommands.Validate(number, MaterialValue.FromFloat(float.PositiveInfinity)));
        Assert.NotNull(EditorRemoteMaterialCommands.Validate(number, MaterialValue.FromFloat(1.5f)));
        Assert.NotNull(EditorRemoteMaterialCommands.Validate(integer, MaterialValue.FromInteger(9)));
        Assert.Null(EditorRemoteMaterialCommands.Validate(texture, MaterialValue.FromTextureId(textureId)));
        Assert.Null(EditorRemoteMaterialCommands.Validate(texture, MaterialValue.FromTextureId(Guid.Empty)));
        Assert.NotNull(EditorRemoteMaterialCommands.Validate(texture, MaterialValue.FromTextureId(spriteId)));
        Assert.NotNull(EditorRemoteMaterialCommands.Validate(texture, MaterialValue.FromTextureId(Guid.NewGuid())));
        Assert.Null(EditorRemoteMaterialCommands.Validate(option, MaterialValue.FromEnum("cutout")));
        Assert.NotNull(EditorRemoteMaterialCommands.Validate(option, MaterialValue.FromEnum("1")));
        Assert.NotNull(EditorRemoteMaterialCommands.Validate(vector, MaterialValue.FromVector3(new Vector3(1, float.NaN, 0))));
        Assert.NotNull(EditorRemoteMaterialCommands.Validate(text, MaterialValue.FromString(new string('x', EditorRemoteValidation.MaxPropertyTextLength + 1))));
    }

    [Fact]
    public void Validate_ACubeProperty_TakesADdsFile_AndNoOtherPropertyDoes()
    {
        var cube = new MaterialPropertyDefinition("reflection_texture", "Reflection Cubemap", MaterialPropertyType.Texture, MaterialPropertyGroup.Textures, assetKind: "dds");
        var albedo = new MaterialPropertyDefinition("albedo", "Albedo", MaterialPropertyType.Texture, MaterialPropertyGroup.Textures, assetKind: "texture");
        Guid sky = Catalog("Textures/sky.dds");

        Assert.Null(EditorRemoteMaterialCommands.Validate(cube, MaterialValue.FromTextureId(sky)));
        Assert.NotNull(EditorRemoteMaterialCommands.Validate(albedo, MaterialValue.FromTextureId(sky)));
    }

    [Fact]
    public void ToRawValue_TurnsJsonIntoTheParserText()
    {
        Assert.Equal("0.25", EditorRemoteMaterialCommands.ToRawValue(JsonDocument.Parse("0.25").RootElement));
        Assert.Equal("true", EditorRemoteMaterialCommands.ToRawValue(JsonDocument.Parse("true").RootElement));
        Assert.Equal("1,2,3", EditorRemoteMaterialCommands.ToRawValue(JsonDocument.Parse("[1,2,3]").RootElement));
        Assert.Equal("cutout", EditorRemoteMaterialCommands.ToRawValue(JsonDocument.Parse("\"cutout\"").RootElement));
        Assert.Throws<RemoteArgumentException>(() => EditorRemoteMaterialCommands.ToRawValue(JsonDocument.Parse("{}").RootElement));
        Assert.Throws<RemoteArgumentException>(() => EditorRemoteMaterialCommands.ToRawValue(JsonDocument.Parse("[1,\"a\"]").RootElement));
        Assert.Throws<RemoteArgumentException>(() => EditorRemoteMaterialCommands.ToRawValue(JsonDocument.Parse("[1,2,3,4,5]").RootElement));
    }

    [Fact]
    public void SetProperty_OpensTheMaterial_AndPassesTheBoundedValidator()
    {
        Guid id = Catalog("Materials/Stone.material");

        Ok(Call("material.set_property", new { asset = id.ToString(), property = "alpha_cutoff", value = 0.5 }));

        var set = Assert.Single(_host.MaterialSets);
        Assert.Equal(("alpha_cutoff", "0.5"), (set.Property, set.RawValue));
        Assert.Single(_host.OpenedAssets);
        Assert.Equal(nameof(EditorRemoteMaterialCommands.Validate), _host.LastMaterialValidator!.Method.Name);
        Assert.Equal(typeof(EditorRemoteMaterialCommands), _host.LastMaterialValidator.Method.DeclaringType);

        _host.MaterialSetError = "'alpha_cutoff' must be within [0, 1].";
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("material.set_property", new { asset = id.ToString(), property = "alpha_cutoff", value = 5 }).Error!.Code);
    }

    [Fact]
    public void SetRenderStates_MergesTheGivenStates_WithTheCurrentOnes_AndReturnsThem()
    {
        Guid id = Catalog("Materials/Road.material");
        _host.MaterialRenderStates = new MaterialAssetInspectorPanel.RenderStateSnapshot("Opaque", "Default", "CullCounterClockwise", "AnisotropicClamp", 0f, 0f);

        JsonElement result = Ok(Call("material.set_render_states", new { asset = id.ToString(), rasterizer_state = "cullnone", depth_bias = -2e-5, slope_scale_depth_bias = -1 }));

        var set = Assert.Single(_host.MaterialRenderStateSets);
        Assert.Equal(id, set.AssetId);
        Assert.Equal(new MaterialAssetInspectorPanel.RenderStateSnapshot("Opaque", "Default", "CullNone", "AnisotropicClamp", -2e-5f, -1f), set.States);
        Assert.Single(_host.OpenedAssets);
        JsonElement states = result.GetProperty("render_states");
        Assert.Equal("CullNone", states.GetProperty("rasterizer_state").GetString());
        Assert.Equal(-2e-5f, states.GetProperty("depth_bias").GetSingle());
        Assert.Equal("AnisotropicClamp", states.GetProperty("sampler_state").GetString());

        // An omitted bias term keeps its value.
        Ok(Call("material.set_render_states", new { asset = id.ToString(), sampler_state = "PointWrap" }));
        Assert.Equal(new MaterialAssetInspectorPanel.RenderStateSnapshot("Opaque", "Default", "CullNone", "PointWrap", -2e-5f, -1f), _host.MaterialRenderStateSets[1].States);
    }

    [Fact]
    public void SetRenderStates_RefusesEmptyCalls_UnknownNames_AndOutOfBoundNumbers_WithoutChangingAnything()
    {
        Guid id = Catalog("Materials/Road.material");
        _host.MaterialRenderStates = new MaterialAssetInspectorPanel.RenderStateSnapshot("Opaque", "Default", "CullCounterClockwise", "AnisotropicClamp", 0f, 0f);

        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("material.set_render_states", new { asset = id.ToString() }).Error!.Code);
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("material.set_render_states", new { asset = id.ToString(), rasterizer_state = "Wireframe" }).Error!.Code);
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("material.set_render_states", new { asset = id.ToString(), blend_state = "Opaque", depth_bias = 1.5 }).Error!.Code);
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("material.set_render_states", new { asset = id.ToString(), slope_scale_depth_bias = -101 }).Error!.Code);
        Assert.Equal(RemoteErrorCodes.InvalidParams, Call("material.set_render_states", new { asset = id.ToString(), depth_bias = "small" }).Error!.Code);
        Assert.Empty(_host.MaterialRenderStateSets);

        _host.IsPlaySessionActive = true;
        Assert.Equal(RemoteErrorReasons.PlayModeActive, Call("material.set_render_states", new { asset = id.ToString(), depth_bias = -1e-4 }).Error!.Data!.Reason);
        Assert.Empty(_host.MaterialRenderStateSets);
    }

    [Fact]
    public void Get_ReturnsTheRenderStates()
    {
        Guid id = Catalog("Materials/Road.material");
        _host.MaterialRenderStates = new MaterialAssetInspectorPanel.RenderStateSnapshot("AlphaBlend", "Read", "CullNone", "PointClamp", -1e-4f, -2f);

        JsonElement states = Ok(Call("material.get", new { asset = id.ToString() })).GetProperty("render_states");

        Assert.Equal("AlphaBlend", states.GetProperty("blend_state").GetString());
        Assert.Equal("Read", states.GetProperty("depth_stencil_state").GetString());
        Assert.Equal(-2f, states.GetProperty("slope_scale_depth_bias").GetSingle());
    }

    [Fact]
    public void SaveAndPlayMode()
    {
        Guid id = Catalog("Materials/Stone.material");

        Assert.True(Ok(Call("material.save", new { asset = id.ToString() })).GetProperty("saved").GetBoolean());
        Assert.Equal(id, Assert.Single(_host.SavedAssets));

        _host.IsPlaySessionActive = true;
        Assert.Equal(RemoteErrorReasons.PlayModeActive, Call("material.set_property", new { asset = id.ToString(), property = "x", value = 1 }).Error!.Data!.Reason);
        Assert.Equal(RemoteErrorReasons.PlayModeActive, Call("material.create", new { name = "Y", folder = "Materials" }).Error!.Data!.Reason);
    }

    [Fact]
    public void MaterialOverride_RefusesWhatIsNotAStaticModelSlot()
    {
        var world = new World { Name = "Level" };
        var entity = new Entity { Name = "E" };
        CasaEngine.EditorServices.EditorWorldEditingService.AttachEntity(world, entity, null);
        var model = new StaticModelComponent();
        entity.AddComponent(model);
        _host.CurrentWorld = world;
        Guid material = Catalog("Materials/Stone.material");

        RemoteResponse noSlot = Call("component.material_override", new { entity_id = entity.Id.ToString(), component_id = model.Id.ToString(), slot = 0, material = material.ToString() });
        RemoteResponse wrongComponent = Call("component.material_override", new { entity_id = entity.Id.ToString(), component_id = Guid.NewGuid().ToString(), slot = 0 });

        Assert.Equal(RemoteErrorCodes.InvalidParams, noSlot.Error!.Code);
        Assert.Contains("0 material slot", noSlot.Error.Message);
        Assert.Equal(RemoteErrorCodes.InvalidParams, wrongComponent.Error!.Code);
    }
}
