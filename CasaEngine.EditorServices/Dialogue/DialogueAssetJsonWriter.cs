using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Dialogue;

/// <summary>Writes the dialogue asset that <see cref="DialogueAssetJsonSerializer.Load"/> reads (ADR-0527).</summary>
public static class DialogueAssetJsonWriter
{
    public static void Save(DialogueAsset asset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = asset.Id.ToString();
        node["name"] = asset.Name;
        node["type"] = nameof(DialogueAsset);
        node["version"] = asset.Version;
        node["schema_version"] = DialogueAsset.CurrentVersion;
        node["start_node"] = asset.StartNode;
        node["program_base64"] = asset.ProgramBytes.Length == 0 ? string.Empty : Convert.ToBase64String(asset.ProgramBytes);

        var lineTextsNode = new JObject();
        foreach (var pair in asset.LineTexts)
        {
            lineTextsNode[pair.Key] = pair.Value;
        }

        node["line_texts"] = lineTextsNode;
    }
}
