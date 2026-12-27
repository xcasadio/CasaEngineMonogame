using CasaEngine.Framework.Assets;

namespace CasaEngine.EditorServices;

/// <summary>
/// What a reimport of a model writes, computed without writing anything: the input of
/// <see cref="FileReplacement.TryApply"/>, which writes it all or nothing.
/// </summary>
public sealed record ModelReimportPlan(
    IReadOnlyList<FileContent> Files,
    IReadOnlyList<AssetInfo> AddedEntries,
    ImportSourceRecord Record,
    ModelReimportReport Report,
    string? Warning);

/// <summary>What a reimport does to the files of a model, by file name, for the author to read.</summary>
public sealed class ModelReimportReport
{
    /// <summary>The files that take a new content.</summary>
    public List<string> Updated { get; } = new();

    /// <summary>The files the author changed, or that no record says were left alone: they are not written.</summary>
    public List<string> Kept { get; } = new();

    /// <summary>The new files.</summary>
    public List<string> Added { get; } = new();

    /// <summary>The files the source no longer has; they stay.</summary>
    public List<string> Unused { get; } = new();

    /// <summary>What needs a sentence: a new file made beside a shared one, names the source gives twice.</summary>
    public List<string> Notes { get; } = new();
}
