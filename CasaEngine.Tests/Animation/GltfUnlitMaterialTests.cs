using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Tests.Graphics;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0607: the glTF reader keeps the <c>KHR_materials_unlit</c> mark of each material, and the import of a static model, which
/// stays lit, says so for each marked material in use.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GltfUnlitMaterialTests : IDisposable
{
    private const string Extension = "KHR_materials_unlit";
    private const string Used = "\"extensionsUsed\": [ \"" + Extension + "\" ],";
    private const string Required = Used + "\"extensionsRequired\": [ \"" + Extension + "\" ],";
    private const string Mark = "\"extensions\": { \"" + Extension + "\": {} }";

    private readonly string _directory = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"))).FullName;
    private readonly RecordingLogger _log = new();

    public GltfUnlitMaterialTests() => Logs.AddLogger(_log);

    public void Dispose()
    {
        Logs.RemoveLogger(_log);
        Directory.Delete(_directory, true);
    }

    [Theory]
    [InlineData(Used)]
    [InlineData(Required)]
    public void TheReader_KeepsTheMark_WhetherTheExtensionIsOptionalOrRequired(string declaration)
    {
        var model = new GltfRiggedModelReader().LoadAsset(Write(declaration, $$"""{ "name": "Sign", {{Mark}} }"""));

        Assert.NotNull(model);
        Assert.True(model.Meshes[0].ImportedMaterial.Unlit);
        Assert.DoesNotContain(_log.Messages, message => message.Contains(Extension, StringComparison.Ordinal));
    }

    [Fact]
    public void TheReader_KeepsTheLightingFactorsOfAMarkedMaterial()
    {
        var model = new GltfRiggedModelReader().LoadAsset(Write(Used, $$"""
            { "name": "Sign", "pbrMetallicRoughness": { "baseColorFactor": [ 0.2, 0.4, 0.6, 1.0 ], "metallicFactor": 0.75 }, {{Mark}} },
            { "name": "Plain", {{Mark}} }
            """));

        var sign = model.Meshes[0].ImportedMaterial;
        Assert.True(sign.Unlit);
        Assert.Equal(0.75f, sign.MetallicFactor, 5);
        Assert.Equal(0.4f, sign.BaseColorFactor.Y, 5);
        var plain = model.Meshes[1].ImportedMaterial;
        Assert.True(plain.Unlit);
        Assert.Equal(0.0f, plain.MetallicFactor);
    }

    [Fact]
    public void TheReader_MarksOnlyTheMaterialThatHasTheExtension()
    {
        var model = new GltfRiggedModelReader().LoadAsset(Write(Used, $$"""{ "name": "Sign", {{Mark}} }, { "name": "Wall" }"""));

        Assert.True(model.Meshes[0].ImportedMaterial.Unlit);
        Assert.False(model.Meshes[1].ImportedMaterial.Unlit);
    }

    [Fact]
    public void TheReader_StillWarnsAboutAnotherOptionalExtension()
    {
        var model = new GltfRiggedModelReader().LoadAsset(Write("\"extensionsUsed\": [ \"KHR_texture_transform\" ],", """{ "name": "Wall" }"""));

        Assert.False(model.Meshes[0].ImportedMaterial.Unlit);
        Assert.Contains(_log.Messages, message => message.Contains("KHR_texture_transform", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Used)]
    [InlineData(Required)]
    public void TheStaticImport_WarnsOncePerMarkedMaterialInUse(string declaration)
    {
        string path = Write(declaration, $$"""
            { "name": "Sign", {{Mark}} }, { "name": "Wall" }, { "name": "Screen", {{Mark}} }, { "name": "Spare", {{Mark}} }
            """, primitives: [0, 1, 2, 0]);

        var result = EditorAssetImportService.ReadStaticModel(path, null);

        Assert.NotNull(result);
        Assert.Equal(4, result.Materials.Count);
        string[] warnings = _log.Messages.Where(message => message.Contains("unlit", StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.Equal(2, warnings.Length);
        Assert.All(warnings, warning => Assert.Contains(path, warning));
        Assert.Contains("'Sign'", warnings[0]);
        Assert.Contains("'Screen'", warnings[1]);
    }

    /// <summary>A model of one mesh: a primitive per material, or the given material of each primitive.</summary>
    private string Write(string declaration, string materials, int[] primitives = null)
    {
        int count = materials.Split("\"name\"").Length - 1;
        string list = string.Join(", ", (primitives ?? Enumerable.Range(0, count).ToArray()).Select(material =>
            $$"""{ "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 4, "material": {{material}} }"""));
        return StaticModelImportOutputTests.WriteGltf(_directory, "marked", $$"""
            {{declaration}}
            "nodes": [ { "mesh": 0, "name": "Panel" } ],
            "meshes": [ { "name": "Panel", "primitives": [ {{list}} ] } ],
            "materials": [ {{materials}} ]
            """);
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Messages { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Messages.Add(msg);
        public void WriteError(string msg) => Messages.Add(msg);
    }
}
