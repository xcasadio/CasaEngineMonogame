using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.PlayMode;

namespace CasaEngine.EditorServices.Scripting;

/// <summary>
/// The rebuild the editor runs in the background, and the Play that waits for it. Every member is for the thread of the
/// editor, which calls <see cref="Update"/> at each frame.
/// </summary>
public sealed class ScriptBuildSession
{
    private readonly BackgroundScriptBuild<ScriptBuildWork> _build = new();
    // One for every build of the session: an abandoned one is still stopped when the editor closes. Not disposed: the
    // thread of such a build may still register on it.
    private readonly CancellationTokenSource _closing = new();
    private readonly Func<bool> _mayLoad;
    private readonly Action<EditorPlayOptions> _startPlay;

    private Func<ScriptBuildWork?>? _prepare;
    private ScriptBuildWork? _built;
    private EditorPlayOptions? _play;
    private bool _builtAgain;

    /// <param name="mayLoad">False while the author holds something that a load would take away, such as a drag.</param>
    /// <param name="startPlay">Starts the session of a Play that waited, once the code it needs is loaded.</param>
    public ScriptBuildSession(Func<bool> mayLoad, Action<EditorPlayOptions> startPlay)
    {
        _mayLoad = mayLoad;
        _startPlay = startPlay;
    }

    /// <summary>True from a request until its result is loaded.</summary>
    public bool IsBuilding => _build.IsRunning || _built != null;

    /// <summary>True while the build is over and waits for <c>mayLoad</c>.</summary>
    public bool IsWaitingToLoad => _built != null;

    public bool IsPlayPending => _play != null;

    /// <summary>Why the last Play that was asked for did not follow its build; null otherwise.</summary>
    public string? PlayRefusal { get; private set; }

    /// <summary>
    /// Starts a build, unless one runs already. With <paramref name="play"/>, Play starts once the build is loaded.
    /// </summary>
    /// <param name="prepare">
    /// Reads what the build needs from the editor; null when there is nothing to build or it is refused. Called again when a
    /// source changed during a build that a Play waits for, once only: sources that always look changed, such as a file
    /// dated in the future, must not hold Play back for ever.
    /// </param>
    public void Request(Func<ScriptBuildWork?> prepare, EditorPlayOptions? play = null)
    {
        if (play != null)
        {
            _play = play;
            PlayRefusal = null;
        }

        if (!IsBuilding)
        {
            _prepare = prepare;
            _builtAgain = false;
            Start();
        }
    }

    /// <summary>The build goes on and is loaded; Play does not follow it.</summary>
    public void WithdrawPlay() => Refuse("Play mode canceled: the request was withdrawn.", Logs.WriteInfo);

    /// <summary>The project is left: what is being built is never loaded.</summary>
    public void Abandon()
    {
        Refuse("Play mode canceled: the project was closed while its scripts were being built.", Logs.WriteError);
        Drop();
    }

    private void Drop()
    {
        _prepare = null;
        _built?.Discard();
        _built = null;
        _build.Abandon(work => work.Discard());
    }

    /// <summary>The editor closes: every compiler it still waits for is stopped, abandoned builds included.</summary>
    public void Close()
    {
        _closing.Cancel();
        Refuse("Play mode canceled: the editor is closing.", Logs.WriteInfo);
        Drop();
    }

    public void Update()
    {
        if (_built == null)
        {
            if (!_build.TryTakeResult(out var result, out var error))
            {
                return;
            }

            if (result == null)
            {
                Logs.WriteError($"The build could not run: {error}");
                Cancel();
                return;
            }

            _built = result;
        }

        if (!_mayLoad())
        {
            return;
        }

        var work = _built;
        _built = null;
        bool ready;
        try
        {
            if (_play != null && work.HasSourcesChanged())
            {
                if (!_builtAgain)
                {
                    _builtAgain = true;
                    Logs.WriteInfo("A source changed during the build: building again before play.");
                    work.Discard();
                    Start();
                    return;
                }

                Logs.WriteWarning("The sources changed again while building: play starts with what was just built.");
            }

            ready = work.Load();
        }
        catch (Exception exception)
        {
            Logs.WriteError($"The build could not be loaded: {exception}");
            work.Discard();
            Cancel();
            return;
        }

        if (_play is not { } play)
        {
            return;
        }

        _play = null;
        if (ready)
        {
            _startPlay(play);
        }
        else
        {
            Cancel();
        }
    }

    private void Start()
    {
        ScriptBuildWork? work = null;
        try
        {
            work = _prepare?.Invoke();
        }
        catch (Exception exception)
        {
            Logs.WriteError($"The build could not start: {exception}");
        }

        if (work == null)
        {
            Cancel();
            return;
        }

        var closing = _closing.Token;
        _build.Start(() =>
        {
            work.Compile(closing);
            return work;
        });
    }

    private void Cancel() => Refuse("Play mode canceled: the gameplay code or the world is not ready.", Logs.WriteError);

    /// <summary>Drops the Play that waits, if there is one, and says why both in the log and to whoever asked.</summary>
    private void Refuse(string reason, Action<string> log)
    {
        if (_play != null)
        {
            _play = null;
            PlayRefusal = reason;
            log(reason);
        }
    }
}
