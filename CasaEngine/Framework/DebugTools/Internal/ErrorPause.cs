using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// Pauses a game on a logged error, or when a script asks (ADR-0505). Any thread may log: the logger only notes the message, and
/// the game thread pauses at the start of its next frame. A message that already paused the game does not pause it again.
/// </summary>
internal sealed class ErrorPause : ILogger, IDisposable
{
    private const int RememberedMessages = 32;

    private readonly CasaEngineGame _game;
    private readonly object _gate = new();
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    private readonly Queue<string> _seenInOrder = new();

    // Written by any thread, under the gate.
    private string _last;
    private int _count;
    private bool _isPauseDue;

    // Written by the game thread only.
    private long _lastFrame;
    private bool _isOn;

    public ErrorPause(CasaEngineGame game)
    {
        _game = game;
    }

    /// <summary>Whether a logged error pauses the game.</summary>
    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (value == _isOn)
            {
                return;
            }

            _isOn = value;
            if (value)
            {
                Logs.AddLogger(this);
            }
            else
            {
                Logs.RemoveLogger(this);
            }
        }
    }

    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _count;
            }
        }
    }

    public string Last
    {
        get
        {
            lock (_gate)
            {
                if (_last == null)
                {
                    return "No error.";
                }

                // The frame of a message is known once it paused the game: not the one of the pause before.
                return _isPauseDue ? $"Pausing before the next frame: {_last}" : $"Frame {_lastFrame}: {_last}";
            }
        }
    }

    /// <summary>A pause asked by the game itself: nothing remembers it, so it pauses again each time it is asked.</summary>
    public void RequestPause(string reason)
    {
        if (_game.IsEditorOutsideSession)
        {
            return;
        }

        lock (_gate)
        {
            _last = reason;
            _isPauseDue = true;
        }
    }

    /// <summary>On the game thread, before a frame is simulated.</summary>
    public void ApplyDuePause()
    {
        bool isDue;
        lock (_gate)
        {
            isDue = _isPauseDue;
            _isPauseDue = false;
            if (isDue)
            {
                _lastFrame = _game.GameManager?.LastFrameTime.FrameIndex ?? 0;
            }
        }

        if (isDue)
        {
            _game.SimulationClock.PauseAndDropSteps();
        }
    }

    /// <summary>Forgets the errors seen, so that each can pause the game again.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _seen.Clear();
            _seenInOrder.Clear();
            _last = null;
            _count = 0;
            _isPauseDue = false;
        }
    }

    public void WriteError(string msg)
    {
        // The edited world of the editor is not paused.
        if (_game.IsEditorOutsideSession)
        {
            return;
        }

        lock (_gate)
        {
            _count++;
            if (!_seen.Add(msg))
            {
                return;
            }

            _seenInOrder.Enqueue(msg);
            if (_seenInOrder.Count > RememberedMessages)
            {
                _seen.Remove(_seenInOrder.Dequeue());
            }

            _last = msg;
            _isPauseDue = true;
        }
    }

    public void Close()
    {
    }

    public void WriteTrace(string msg)
    {
    }

    public void WriteDebug(string msg)
    {
    }

    public void WriteInfo(string msg)
    {
    }

    public void WriteWarning(string msg)
    {
    }

    public void Dispose() => IsOn = false;
}
