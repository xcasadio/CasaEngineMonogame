using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Assets;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The dialogue assets the <c>ShowDialogue</c> actions of a cutscene document name (ADR-0569), read from their files: for the lists of
/// the Inspector, the validation and the length of the bars. A file is read once, then again only when it was written since.
/// </summary>
public sealed class CutsceneDialogueFiles
{
    private readonly Dictionary<Guid, Entry> _entries = new();

    /// <summary>The dialogue asset of that name or id, or null when the catalogue has none or its file cannot be read.</summary>
    public DialogueAsset? Find(string? nameOrId)
    {
        if (CutsceneDialogueLines.FindAsset(nameOrId) is not { } info)
        {
            return null;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, info.FileName);

        // A missing file has a date of its own, so it is not looked at again until it is written.
        DateTime writtenAt = File.GetLastWriteTimeUtc(fullPath);
        if (_entries.TryGetValue(info.Id, out var entry) && entry.FullPath == fullPath && entry.WrittenAt == writtenAt)
        {
            return entry.Asset;
        }

        var asset = File.Exists(fullPath) ? new DialogueAssetLoader().LoadAsset(fullPath, null) as DialogueAsset : null;
        _entries[info.Id] = new Entry(fullPath, writtenAt, asset);
        return asset;
    }

    private sealed record Entry(string FullPath, DateTime WrittenAt, DialogueAsset? Asset);
}
