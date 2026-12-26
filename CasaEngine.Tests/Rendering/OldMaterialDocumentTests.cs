using CasaEngine.Editor.Controls;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>A material file of the old format is neither written nor read: it is refused and named (ADR-0527).</summary>
public sealed class OldMaterialDocumentTests
{
    private const string OldDocument = """
        { "id": "6a2d4c11-9e0b-4f2a-8f6d-0a1b2c3d4e5f", "name": "Detailed", "type": "LitDiffuseMaterial" }
        """;

    [Fact]
    public void AnOldDocument_IsRefused_NamingIt()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new MaterialAsset().Load(JObject.Parse(OldDocument)));

        Assert.Contains("'Detailed'", error.Message);
        Assert.Contains("old material document", error.Message);
        Assert.Contains("no longer read", error.Message);
    }

    [Fact]
    public void AnOldFile_DoesNotOpen_InTheGameNorInTheEditor()
    {
        string file = Path.Combine(Path.GetTempPath(), $"casa-old-{Guid.NewGuid():N}.material");
        File.WriteAllText(file, OldDocument);
        try
        {
            Assert.Null(new CasaEngine.Framework.Assets.Loaders.MaterialAssetLoader().LoadAsset(file, null!));
            Assert.False(MaterialAssetInspectorPanel.TryLoadMaterialAsset(file, out _));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
