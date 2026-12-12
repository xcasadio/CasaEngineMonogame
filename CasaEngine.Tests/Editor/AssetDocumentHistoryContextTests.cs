using CasaEngine.Editor;
using CasaEngine.Editor.History;
using Xunit;

namespace CasaEngine.Tests.Editor;

public class AssetDocumentHistoryContextTests
{
    [Theory]
    [InlineData(EditorDocumentKind.Texture, EditorHistoryContextKind.Texture)]
    [InlineData(EditorDocumentKind.StaticModel, EditorHistoryContextKind.StaticModel)]
    public void FromDocument_WithAnAssetDocumentThatHasAHistoryKind_ReturnsItsContext(EditorDocumentKind documentKind, EditorHistoryContextKind historyKind)
    {
        var document = new EditorDocumentContext(documentKind, "panel_asset_deadbeef", "Asset", null);

        var context = EditorHistoryContext.FromDocument(document);

        Assert.Equal(historyKind, context.Kind);
        Assert.Equal("panel_asset_deadbeef", context.Id);
    }

    [Fact]
    public void FromDocument_WithTheSoundDocument_ReturnsTheEmptyContext()
    {
        // There is no EditorHistoryContextKind for a sound: its dirty state is the one of its panel.
        var document = new EditorDocumentContext(EditorDocumentKind.Sound, "panel_sound_deadbeef", "Sound", null);

        Assert.Equal(EditorHistoryContext.Empty, EditorHistoryContext.FromDocument(document));
    }
}
