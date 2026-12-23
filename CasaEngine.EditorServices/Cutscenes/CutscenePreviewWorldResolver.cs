using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>A world of the project the cutscene preview can show.</summary>
/// <param name="WorldId">Id of the world asset.</param>
/// <param name="FileName">File name of the world asset, relative to the project.</param>
/// <param name="StartupCutsceneAssetId">Id of the cutscene the world plays when it begins, or <see cref="Guid.Empty"/>.</param>
/// <param name="BoundCutsceneAssetIds">The cutscenes a demo world binds (ADR-0313), or null for none.</param>
public readonly record struct CutscenePreviewWorldCandidate(
    Guid WorldId,
    string FileName,
    Guid StartupCutsceneAssetId,
    IReadOnlyList<Guid> BoundCutsceneAssetIds = null)
{
    /// <summary>True when the world is a demo world that binds <paramref name="cutsceneAssetId"/>.</summary>
    public bool Binds(Guid cutsceneAssetId)
    {
        if (cutsceneAssetId == Guid.Empty || BoundCutsceneAssetIds == null)
        {
            return false;
        }

        for (int i = 0; i < BoundCutsceneAssetIds.Count; i++)
        {
            if (BoundCutsceneAssetIds[i] == cutsceneAssetId)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Manual choices and the automatic or remembered selection for this cutscene.</summary>
/// <param name="Worlds">The manually selectable worlds, ordered by file name.</param>
/// <param name="AutomaticWorldId">The linked world, or <see cref="Guid.Empty"/> for a neutral preview.</param>
/// <param name="RememberedWorldId">The remembered world if still catalogued, otherwise <see cref="Guid.Empty"/>.</param>
public sealed record CutscenePreviewWorldChoice(
    IReadOnlyList<CutscenePreviewWorldCandidate> Worlds,
    Guid AutomaticWorldId,
    Guid RememberedWorldId)
{
    public Guid SelectedWorldId => RememberedWorldId == Guid.Empty ? AutomaticWorldId : RememberedWorldId;
}

/// <summary>
/// Chooses a remembered world, a linked demo, a linked startup world or a neutral preview (ADR-0364).
/// It reads no file: the caller supplies the data.
/// </summary>
public static class CutscenePreviewWorldResolver
{
    private const string StartupCutsceneKey = "startup_cutscene_asset_id";

    /// <param name="worlds">Every world of the project.</param>
    /// <param name="cutsceneAssetId">Id of the edited cutscene.</param>
    /// <param name="rememberedWorldId">The world remembered for this cutscene, or <see cref="Guid.Empty"/>. An id that matches no world is ignored.</param>
    public static CutscenePreviewWorldChoice Resolve(
        IReadOnlyList<CutscenePreviewWorldCandidate> worlds,
        Guid cutsceneAssetId,
        Guid rememberedWorldId)
    {
        ArgumentNullException.ThrowIfNull(worlds);

        var ordered = worlds.OrderBy(world => world.FileName, StringComparer.OrdinalIgnoreCase).ToArray();
        Guid remembered = ordered.FirstOrDefault(world => world.WorldId == rememberedWorldId).WorldId;
        Guid automatic = ordered.FirstOrDefault(world => world.Binds(cutsceneAssetId)).WorldId;
        if (automatic == Guid.Empty && cutsceneAssetId != Guid.Empty)
        {
            automatic = ordered.FirstOrDefault(world => world.StartupCutsceneAssetId == cutsceneAssetId).WorldId;
        }

        return new CutscenePreviewWorldChoice(ordered, automatic, remembered);
    }

    /// <summary>
    /// Reads only the <c>startup_cutscene_asset_id</c> key of a .world, without loading the world. Absent, nested, not a
    /// string or not a guid gives <see cref="Guid.Empty"/>.
    /// </summary>
    public static Guid ReadStartupCutsceneAssetId(TextReader worldJson)
    {
        ArgumentNullException.ThrowIfNull(worldJson);

        using var reader = new JsonTextReader(worldJson) { DateParseHandling = DateParseHandling.None, CloseInput = false };
        while (reader.Read())
        {
            if (reader.TokenType == JsonToken.PropertyName
                && reader.Depth == 1
                && string.Equals((string)reader.Value, StartupCutsceneKey, StringComparison.Ordinal))
            {
                return reader.Read()
                       && reader.TokenType == JsonToken.String
                       && Guid.TryParse((string)reader.Value, out Guid id)
                    ? id
                    : Guid.Empty;
            }
        }

        return Guid.Empty;
    }

    /// <summary>
    /// The cutscenes a demo world binds (ADR-0313), read from a .world without loading it: the <c>cutscene_asset_id</c> of every
    /// <c>CutsceneBindingComponent</c> the document holds, once each, in document order. Empty for a world that is not a demo
    /// world. Only the entities written in the .world are read, not the entity assets it references.
    /// </summary>
    public static IReadOnlyList<Guid> ReadBoundCutsceneAssetIds(TextReader worldJson)
    {
        ArgumentNullException.ThrowIfNull(worldJson);

        using var reader = new JsonTextReader(worldJson) { DateParseHandling = DateParseHandling.None, CloseInput = false };
        var document = JObject.Load(reader);
        if (document[DemoWorldFlag.Key] is not { Type: JTokenType.Boolean } flag || !flag.Value<bool>())
        {
            return Array.Empty<Guid>();
        }

        var ids = new List<Guid>();
        foreach (var node in document.Descendants().OfType<JObject>())
        {
            if (node["type"] is { Type: JTokenType.String } type
                && type.Value<string>() == nameof(CutsceneBindingComponent)
                && node[CutsceneBindingComponent.CutsceneAssetIdKey] is { Type: JTokenType.String } idToken
                && Guid.TryParse(idToken.Value<string>(), out Guid id)
                && id != Guid.Empty
                && !ids.Contains(id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

}
