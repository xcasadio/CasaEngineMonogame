using System.Text;
using CasaEngine.Framework.Assets;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>What a save wrote.</summary>
/// <param name="Written">The files that were written, relative to the project, the graph first.</param>
/// <param name="EditedByHand">
/// Generated files that were changed outside the graph, or files of the same names that the graph did not write: they are
/// kept, and the author is asked before they are replaced.
/// </param>
public sealed record MaterialGraphSaveResult(IReadOnlyList<string> Written, IReadOnlyList<string> EditedByHand);

/// <summary>
/// The second half of a save (ADR-0659): the graph is always written (unless it was read only, and then nothing is), and the <c>.fx</c> and <c>.matdef</c> files only when
/// the build succeeded, when their content changes and when nobody changed them by hand. It changes the asset catalog, so it
/// runs on the game thread.
/// </summary>
public static class MaterialGraphFiles
{
    /// <param name="graphFile">The <c>.materialgraph</c> file, relative to the project.</param>
    /// <param name="replaceEditedFiles">The author agreed to lose what was changed by hand.</param>
    public static MaterialGraphSaveResult Save(MaterialGraphBuild build, string graphFile, bool replaceEditedFiles = false)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentException.ThrowIfNullOrWhiteSpace(graphFile);

        var graph = build.Graph;
        var written = new List<string>();
        var edited = new List<string>();
        if (graph.ReadOnlyReason != null)
        {
            return new MaterialGraphSaveResult(written, edited);
        }

        string effectFile = null;
        string definitionFile = null;

        if (build.Succeeded)
        {
            effectFile = FileOf(build.ShaderAssetId, Path.ChangeExtension(graphFile, ".fx"));
            definitionFile = FileOf(build.DefinitionAssetId, Path.ChangeExtension(graphFile, ".matdef"));
            if (!replaceEditedFiles)
            {
                FindEditedFiles(build, effectFile, definitionFile, edited);
            }
        }

        bool generates = build.Succeeded && edited.Count == 0;
        if (generates)
        {
            graph.ShaderAssetId = build.ShaderAssetId;
            graph.DefinitionAssetId = build.DefinitionAssetId;
        }

        WriteIfChanged(graphFile, MaterialGraphJsonSerializer.Save(graph), written);
        if (!generates)
        {
            return new MaterialGraphSaveResult(written, edited);
        }

        // The type first: an effect whose write fails then leaves a type that the next save recognises as its own.
        WriteIfChanged(definitionFile, build.Definition, written);
        WriteIfChanged(effectFile, build.Effect, written);

        bool added = AddToCatalog(build.ShaderAssetId, effectFile);
        added |= AddToCatalog(build.DefinitionAssetId, definitionFile);
        if (added)
        {
            EditorAssetCatalogService.Save();
        }

        return new MaterialGraphSaveResult(written, edited);
    }

    /// <summary>True when the effect of the graph was generated from an older template: it works, and can be generated again.</summary>
    public static bool IsFromOlderTemplate(MaterialGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var effect = graph.ShaderAssetId == Guid.Empty ? null : AssetCatalog.Get(graph.ShaderAssetId);
        string path = effect == null ? null : FullPath(effect.FileName);
        return path != null && File.Exists(path)
            && MaterialGraphFileHeader.TryRead(File.ReadAllText(path), out int template, out _, out _)
            && template < MaterialSurfaceTemplate.Version;
    }

    private static void FindEditedFiles(MaterialGraphBuild build, string effectFile, string definitionFile, List<string> edited)
    {
        string definitionHash = null;
        string effectPath = FullPath(effectFile);
        if (File.Exists(effectPath))
        {
            string text = File.ReadAllText(effectPath);
            bool generated = MaterialGraphFileHeader.TryRead(text, out _, out definitionHash, out bool unchanged);
            if ((!generated || !unchanged) && MaterialGraphFileHeader.Normalize(text) != build.Effect)
            {
                edited.Add(effectFile);
            }
        }

        string definitionPath = FullPath(definitionFile);
        if (File.Exists(definitionPath))
        {
            string text = File.ReadAllText(definitionPath);
            if (MaterialGraphFileHeader.Normalize(text) != build.Definition && MaterialGraphFileHeader.Hash(text) != definitionHash)
            {
                edited.Add(definitionFile);
            }
        }
    }

    // A generated file that was moved or renamed is followed by its id.
    private static string FileOf(Guid id, string besideTheGraph) => AssetCatalog.Get(id)?.FileName ?? besideTheGraph;

    private static bool AddToCatalog(Guid id, string file)
    {
        if (AssetCatalog.Get(id) != null)
        {
            return false;
        }

        EditorAssetCatalogService.Add(id, Path.GetFileNameWithoutExtension(file), file);
        return true;
    }

    private static string FullPath(string file) => Path.Combine(EngineEnvironment.ProjectPath, file);

    private static void WriteIfChanged(string file, string content, List<string> written)
    {
        string path = FullPath(file);
        if (File.Exists(path) && MaterialGraphFileHeader.Normalize(File.ReadAllText(path)) == content)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        SafeFileWrite.Write(path, Encoding.UTF8.GetBytes(content));
        written.Add(file);
    }
}
