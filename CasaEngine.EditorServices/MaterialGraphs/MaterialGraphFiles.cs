using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>What a save wrote.</summary>
/// <param name="Written">The files that were written, relative to the project, the graph first.</param>
/// <param name="EditedByHand">
/// Generated files that were changed outside the graph, or files of the same names that the graph did not write: they are
/// kept, and the author is asked before they are replaced.
/// </param>
/// <param name="Refusal">Why nothing at all was written, or null.</param>
public sealed record MaterialGraphSaveResult(IReadOnlyList<string> Written, IReadOnlyList<string> EditedByHand, string Refusal = null);

/// <summary>
/// The second half of a save (ADR-0659): the graph is always written (unless it was read only, and then nothing is), and the <c>.fx</c> and <c>.matdef</c> files only when
/// the build succeeded, when their content changes and when nobody changed them by hand. It changes the asset catalog, so it
/// runs on the game thread. Two graphs that name the same generated files are both refused.
/// </summary>
public static class MaterialGraphFiles
{
    /// <param name="replaceEditedFiles">The author agreed to lose what was changed by hand.</param>
    public static MaterialGraphSaveResult Save(MaterialGraphBuild build, bool replaceEditedFiles = false)
    {
        ArgumentNullException.ThrowIfNull(build);

        var graph = build.Snapshot;
        string graphFile = build.GraphFile;
        var written = new List<string>();
        var edited = new List<string>();
        if (graph.ReadOnlyReason != null)
        {
            return new MaterialGraphSaveResult(written, edited);
        }

        string other = FindOtherGraph(graphFile, build.ShaderAssetId, build.DefinitionAssetId);
        if (other != null)
        {
            return new MaterialGraphSaveResult(written, edited,
                $"'{graphFile}' and '{other}' name the same generated files: nothing was saved. Delete the copy, or remove "
                + "'shader_asset_id' and 'definition_asset_id' from it so that it generates its own files.");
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
            graph.ShaderAssetId = build.Graph.ShaderAssetId = build.ShaderAssetId;
            graph.DefinitionAssetId = build.Graph.DefinitionAssetId = build.DefinitionAssetId;
        }

        WriteIfChanged(graphFile, MaterialGraphJsonSerializer.Save(graph), written);
        if (!generates)
        {
            return new MaterialGraphSaveResult(written, edited);
        }

        WriteGeneratedFiles(build, definitionFile, effectFile, written);

        bool added = AddToCatalog(build.ShaderAssetId, effectFile);
        added |= AddToCatalog(build.DefinitionAssetId, definitionFile);
        if (added)
        {
            EditorAssetCatalogService.Save();
        }

        return new MaterialGraphSaveResult(written, edited);
    }

    // Both or neither: a type left beside an older effect would later pass for changed by hand.
    private static void WriteGeneratedFiles(MaterialGraphBuild build, string definitionFile, string effectFile, List<string> written)
    {
        string definitionPath = FullPath(definitionFile);
        byte[] previous = File.Exists(definitionPath) ? File.ReadAllBytes(definitionPath) : null;
        WriteIfChanged(definitionFile, build.Definition, written);
        try
        {
            WriteIfChanged(effectFile, build.Effect, written);
        }
        catch
        {
            if (previous == null)
            {
                File.Delete(definitionPath);
            }
            else if (written.Contains(definitionFile))
            {
                SafeFileWrite.Write(definitionPath, previous);
            }

            throw;
        }
    }

    // The ids of a graph are in its file only, and a copy made outside the editor keeps them: the files of the project are
    // read, as the catalog does not know such a copy.
    private static string FindOtherGraph(string graphFile, Guid effectId, Guid definitionId)
    {
        string root = Path.GetFullPath(EngineEnvironment.ProjectPath);
        string own = Path.GetFullPath(FullPath(graphFile));
        var options = new EnumerationOptions { RecurseSubdirectories = true };
        foreach (string path in Directory.EnumerateFiles(root, "*" + Constants.FileNameExtensions.MaterialGraph, options))
        {
            string relative = Path.GetRelativePath(root, path);
            // Folders whose name starts with a dot are the editor's own (the cache, the trash).
            if (string.Equals(path, own, StringComparison.OrdinalIgnoreCase)
                || relative.Split(Path.DirectorySeparatorChar).Any(part => part.StartsWith('.')))
            {
                continue;
            }

            try
            {
                var json = JsonHelper.ParseObject(File.ReadAllText(path));
                if (Names(json["shader_asset_id"], effectId) || Names(json["definition_asset_id"], definitionId))
                {
                    return relative;
                }
            }
            catch (Exception exception) when (exception is JsonException or IOException)
            {
                Logs.WriteWarning($"Material graph '{relative}' cannot be read: {exception.Message}");
            }
        }

        return null;
    }

    private static bool Names(JToken token, Guid id)
        => token?.Type == JTokenType.String && Guid.TryParse(token.Value<string>(), out var named) && named == id;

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
