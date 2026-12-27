using System.Globalization;
using CasaEngine.Core.Logging;

namespace CasaEngine.Remote;

/// <summary>
/// The last <see cref="Capacity"/> log lines of a game, kept while its remote access is open. Every thread may write; a line
/// is read by its sequence number, which never goes back.
/// </summary>
internal sealed class DebugLogBuffer : ILogger
{
    public const int Capacity = 2000;
    public const int MaxEntriesPerRead = 200;
    public const int MaxCharactersPerRead = 64 * 1024;
    public const int MaxMessageLength = 2000;

    private readonly object _gate = new();
    private readonly RemoteLogLine[] _lines = new RemoteLogLine[Capacity];
    private long _next;

    public void Close()
    {
    }

    public void WriteTrace(string msg) => Add("trace", msg);

    public void WriteDebug(string msg) => Add("debug", msg);

    public void WriteInfo(string msg) => Add("info", msg);

    public void WriteWarning(string msg) => Add("warning", msg);

    public void WriteError(string msg) => Add("error", msg);

    /// <summary>
    /// Lines from <paramref name="fromSequence"/> (null: the latest <paramref name="maxEntries"/>), capped by count and by
    /// total message length.
    /// </summary>
    public RemoteLogPage Read(long? fromSequence, int maxEntries)
    {
        maxEntries = Math.Clamp(maxEntries, 1, MaxEntriesPerRead);
        lock (_gate)
        {
            long first = Math.Max(0, _next - Capacity);
            long start = fromSequence ?? Math.Max(first, _next - maxEntries);
            long lost = 0;
            if (start < first)
            {
                lost = first - start;
                start = first;
            }

            var page = new List<RemoteLogLine>();
            int characters = 0;
            long sequence = Math.Min(start, _next);
            while (sequence < _next && page.Count < maxEntries)
            {
                RemoteLogLine line = _lines[sequence % Capacity];
                if (page.Count > 0 && characters + line.Message.Length > MaxCharactersPerRead)
                {
                    break;
                }

                characters += line.Message.Length;
                page.Add(line);
                sequence++;
            }

            return new RemoteLogPage { Entries = page, NextSequence = sequence, Lost = lost };
        }
    }

    private void Add(string level, string message)
    {
        message ??= string.Empty;
        if (message.Length > MaxMessageLength)
        {
            message = message[..MaxMessageLength] + "…";
        }

        string time = DateTime.Now.ToString("O", CultureInfo.InvariantCulture);
        lock (_gate)
        {
            _lines[_next % Capacity] = new RemoteLogLine { Sequence = _next, Time = time, Level = level, Message = message };
            _next++;
        }
    }
}
