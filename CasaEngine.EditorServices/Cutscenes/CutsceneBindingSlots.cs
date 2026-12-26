using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// What the Inspector of a <c>CutsceneBindingComponent</c> offers to bind (ADR-0313): the roles the cutscene declares and the
/// play parameters its actions read, each once, in the order of the asset; and the names of the entities of the world.
/// </summary>
public static class CutsceneBindingSlots
{
    /// <summary>The roles the cutscene declares, in the order of the asset.</summary>
    public static IReadOnlyList<string> GetRoles(CutsceneAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        return asset.Roles.ToList();
    }

    /// <summary>The play parameters the actions of the cutscene read, each once, in the order of the actions (depth first).</summary>
    public static IReadOnlyList<string> GetParameters(CutsceneAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        var names = new List<string>();
        if (asset.RootAction != null)
        {
            Collect(asset.RootAction, names);
        }

        return names;
    }

    /// <summary>
    /// The names of the entities of a world, entities first then their children, each once, without the empty names: the
    /// names a role can be bound to (the preview takes the first entity of a name).
    /// </summary>
    public static IReadOnlyList<string> GetEntityNames(IEnumerable<Entity> entities)
    {
        ArgumentNullException.ThrowIfNull(entities);
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Visit(entities, names, seen);
        return names;
    }

    /// <summary>Reads a cutscene file, as the editor does for a preview; null when it cannot be read.</summary>
    public static CutsceneAsset TryRead(string path, out string error)
    {
        try
        {
            var asset = new CutsceneAsset();
            CutsceneAssetJsonSerializer.Load(asset, JsonHelper.ParseObject(File.ReadAllText(path)));
            error = string.Empty;
            return asset;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Newtonsoft.Json.JsonException or InvalidOperationException or NotSupportedException)
        {
            error = exception.Message;
            return null;
        }
    }

    private static void Collect(CutsceneActionData action, List<string> names)
    {
        string name = CutscenePlayParameters.GetParameterReference(action);
        if (name != null && !names.Contains(name, StringComparer.Ordinal))
        {
            names.Add(name);
        }

        foreach (string trackParameter in CutscenePlayParameters.GetTrackParameterReferences(action))
        {
            if (!names.Contains(trackParameter, StringComparer.Ordinal))
            {
                names.Add(trackParameter);
            }
        }

        foreach (var child in CutsceneActionCatalog.GetChildren(action))
        {
            Collect(child, names);
        }
    }

    private static void Visit(IEnumerable<Entity> entities, List<string> names, HashSet<string> seen)
    {
        foreach (var entity in entities)
        {
            if (!string.IsNullOrEmpty(entity.Name) && seen.Add(entity.Name))
            {
                names.Add(entity.Name);
            }

            Visit(entity.Children, names, seen);
        }
    }
}
