using CasaEngine.Editor;
using CasaEngine.Editor.History;
using Xunit;

namespace CasaEngine.Tests.Editor;

public class AssetDocumentHistoryContextTests
{
    [Theory]
    [InlineData(EditorDocumentKind.Texture, EditorHistoryContextKind.Texture)]
    [InlineData(EditorDocumentKind.StaticModel, EditorHistoryContextKind.StaticModel)]
    [InlineData(EditorDocumentKind.VisualEffect, EditorHistoryContextKind.VisualEffect)]
    [InlineData(EditorDocumentKind.ButtonsMapping, EditorHistoryContextKind.ButtonsMapping)]
    [InlineData(EditorDocumentKind.PluginAsset, EditorHistoryContextKind.PluginAsset)]
    public void FromDocument_WithAnAssetDocumentThatHasAHistoryKind_ReturnsItsContext(EditorDocumentKind documentKind, EditorHistoryContextKind historyKind)
    {
        var document = new EditorDocumentContext(documentKind, "panel_asset_deadbeef", "Asset", null);

        var context = EditorHistoryContext.FromDocument(document);

        Assert.Equal(historyKind, context.Kind);
        Assert.Equal("panel_asset_deadbeef", context.Id);
    }

    [Fact]
    public void FromDocument_WithTheSoundDocument_ReturnsTheSoundContext()
    {
        // ADR-0315: a sound document has its own history context, like the other assets.
        var document = new EditorDocumentContext(EditorDocumentKind.Sound, "panel_sound_deadbeef", "Sound", null);

        var context = EditorHistoryContext.FromDocument(document);

        Assert.Equal(EditorHistoryContextKind.Sound, context.Kind);
        Assert.Equal("panel_sound_deadbeef", context.Id);
    }
}
