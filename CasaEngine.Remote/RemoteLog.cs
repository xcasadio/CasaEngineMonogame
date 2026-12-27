namespace CasaEngine.Remote;

/// <summary>One page of <c>logs.read</c>, the same for the editor and a game.</summary>
internal sealed class RemoteLogPage
{
    public IReadOnlyList<RemoteLogLine> Entries { get; init; }

    /// <summary>Cursor for the next read.</summary>
    public long NextSequence { get; init; }

    /// <summary>Entries dropped before they could be read.</summary>
    public long Lost { get; init; }
}

internal sealed class RemoteLogLine
{
    public long Sequence { get; init; }

    public string Time { get; init; }

    public string Level { get; init; }

    public string Message { get; init; }
}
