using CasaEngine.Editor.Workspaces;

namespace CasaEngine.Editor.History;

public readonly record struct EditorHistoryContext(EditorHistoryContextKind Kind, string Id)
{
    public static EditorHistoryContext Empty { get; } = new(EditorHistoryContextKind.None, string.Empty);

    public static EditorHistoryContext ContentBrowser { get; } = new(EditorHistoryContextKind.ContentBrowser, EditorPanelIds.ContentBrowser);

    public bool IsEmpty => Kind == EditorHistoryContextKind.None || string.IsNullOrWhiteSpace(Id);

    public static EditorHistoryContext FromDocument(EditorDocumentContext document)
    {
        if (document == null || string.IsNullOrWhiteSpace(document.Id))
        {
            return Empty;
        }

        return document.Kind switch
        {
            EditorDocumentKind.World => new EditorHistoryContext(EditorHistoryContextKind.World, document.Id),
            EditorDocumentKind.UIScreen => new EditorHistoryContext(EditorHistoryContextKind.UIScreen, document.Id),
            EditorDocumentKind.Material => new EditorHistoryContext(EditorHistoryContextKind.Material, document.Id),
            EditorDocumentKind.Entity => new EditorHistoryContext(EditorHistoryContextKind.Entity, document.Id),
            EditorDocumentKind.Animation2d => new EditorHistoryContext(EditorHistoryContextKind.Animation2d, document.Id),
            EditorDocumentKind.Sprite => new EditorHistoryContext(EditorHistoryContextKind.Sprite, document.Id),
            EditorDocumentKind.AnimationClip => new EditorHistoryContext(EditorHistoryContextKind.AnimationClip, document.Id),
            EditorDocumentKind.Particle => new EditorHistoryContext(EditorHistoryContextKind.Particle, document.Id),
            EditorDocumentKind.TileMap => new EditorHistoryContext(EditorHistoryContextKind.TileMap, document.Id),
            EditorDocumentKind.AudioMixer => new EditorHistoryContext(EditorHistoryContextKind.AudioMixer, document.Id),
            EditorDocumentKind.Cutscene => new EditorHistoryContext(EditorHistoryContextKind.Cutscene, document.Id),
            EditorDocumentKind.Texture => new EditorHistoryContext(EditorHistoryContextKind.Texture, document.Id),
            EditorDocumentKind.StaticModel => new EditorHistoryContext(EditorHistoryContextKind.StaticModel, document.Id),
            EditorDocumentKind.Sound => new EditorHistoryContext(EditorHistoryContextKind.Sound, document.Id),
            EditorDocumentKind.VisualEffect => new EditorHistoryContext(EditorHistoryContextKind.VisualEffect, document.Id),
            EditorDocumentKind.DirectionalAnimation2d => new EditorHistoryContext(EditorHistoryContextKind.DirectionalAnimation2d, document.Id),
            EditorDocumentKind.ButtonsMapping => new EditorHistoryContext(EditorHistoryContextKind.ButtonsMapping, document.Id),
            EditorDocumentKind.PluginAsset => new EditorHistoryContext(EditorHistoryContextKind.PluginAsset, document.Id),
            _ => Empty,
        };
    }
}