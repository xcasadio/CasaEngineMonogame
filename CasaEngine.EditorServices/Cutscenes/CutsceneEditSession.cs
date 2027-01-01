using System.Globalization;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// A cutscene being edited: the asset, whose action tree stays the only source of truth, and the load losses found when
/// it was opened (ADR-0134).
/// </summary>
public sealed class CutsceneEditSession
{
    private readonly List<CutsceneLoadLoss> _loadLosses = [];

    public CutsceneEditSession(CutsceneAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        Asset = asset;
    }

    public CutsceneAsset Asset { get; }

    /// <summary>
    /// Loads the asset from the JSON of a file and records what the loader dropped or rewrote without a format error
    /// (<see cref="CutsceneLoadFidelity.FindLosses"/>). A file of an older version is upgraded in memory (ADR-0392) and the
    /// session holds an <see cref="UpgradeNotice"/>; the file is not changed.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file is of a newer version than the loader supports.</exception>
    public static CutsceneEditSession Load(JObject source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var asset = new CutsceneAsset();
        asset.Load(source);

        var session = new CutsceneEditSession(asset)
        {
            UpgradeNotice = DescribeUpgrade(asset),
        };
        foreach (var loss in CutsceneLoadFidelity.FindLosses(source, asset))
        {
            session.AddLoadLoss(loss);
        }

        return session;
    }

    /// <summary>
    /// The notice of a document opened from an older version of the format, which only a save writes in the current version
    /// (ADR-0392, D11); null when the file was at the current version, or once <see cref="MarkUpgradeSaved"/> was called.
    /// </summary>
    public string? UpgradeNotice { get; private set; }

    /// <summary>Clears <see cref="UpgradeNotice"/> once the document was saved in the current version.</summary>
    public void MarkUpgradeSaved() => UpgradeNotice = null;

    private static string? DescribeUpgrade(CutsceneAsset asset)
    {
        if (asset.UpgradedFrom is not { } fromVersion)
        {
            return null;
        }

        var report = asset.UpgradeReport;
        string rate = (report?.FramesPerSecond ?? CutsceneAsset.Version1FramesPerSecond).ToString("R", CultureInfo.InvariantCulture);
        string source = report switch
        {
            { RateError: not null } => $"{CutsceneAssetUpgrader.FramesPerSecondKey} is not usable, so no frame action was converted",
            { RateDeclared: true } => $"declared by {CutsceneAssetUpgrader.FramesPerSecondKey}",
            _ => $"the version {fromVersion.ToString(CultureInfo.InvariantCulture)} default",
        };

        return $"Upgraded from version {fromVersion.ToString(CultureInfo.InvariantCulture)} at {rate} frames per second ({source}); save to write version {CutsceneAsset.CurrentVersion.ToString(CultureInfo.InvariantCulture)}.";
    }

    /// <summary>What the loader dropped or rewrote silently and that no edit has replaced yet.</summary>
    public IReadOnlyList<CutsceneLoadLoss> LoadLosses => _loadLosses;

    internal void AddLoadLoss(CutsceneLoadLoss loss)
    {
        ArgumentNullException.ThrowIfNull(loss);
        _loadLosses.Add(loss);
    }

    /// <summary>
    /// The loss of a field of an action, or of a field of the cutscene itself when the action is null; null when there is none.
    /// The losses of single points are not fields: <see cref="CutsceneLoadLoss.IsInForce"/> follows them.
    /// </summary>
    internal CutsceneLoadLoss? FindLoadLoss(CutsceneActionData? action, string key)
    {
        for (int index = 0; index < _loadLosses.Count; index++)
        {
            if (ReferenceEquals(_loadLosses[index].Action, action) && _loadLosses[index].Key == key && _loadLosses[index].Point == null)
            {
                return _loadLosses[index];
            }
        }

        return null;
    }

    internal void RemoveLoadLoss(CutsceneLoadLoss loss) => _loadLosses.Remove(loss);

    internal int IndexOfLoadLoss(CutsceneLoadLoss loss) => _loadLosses.IndexOf(loss);

    /// <summary>Puts a loss back at an index of the list, or at its end when the list is shorter.</summary>
    internal void InsertLoadLoss(int index, CutsceneLoadLoss loss)
        => _loadLosses.Insert(Math.Min(index, _loadLosses.Count), loss);
}
