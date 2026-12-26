namespace CasaEngine.EditorServices.PlayMode;

/// <summary>
/// Host-side actions of a play session. The editor implements the actual work
/// (world snapshot, policy switch, camera/input binding); the state machine in
/// <see cref="EditorPlayModeService"/> only decides when each action is allowed.
/// </summary>
public interface IEditorPlaySessionController
{
    /// <summary>
    /// Starts the play session. Returns false when the session could not start
    /// (for example a script build failure); the service then returns to Editing.
    /// </summary>
    bool StartSession();

    /// <summary>
    /// Starts the play session with the options chosen for it. A controller that knows only the open world keeps this
    /// implementation, which starts it whatever the options.
    /// </summary>
    bool StartSession(EditorPlayOptions options) => StartSession();

    void StopSession();

    void SetPaused(bool paused);

    /// <summary>Pauses the session, then runs one frame of it. A controller that cannot keeps this implementation.</summary>
    void Step() { }

    /// <summary>
    /// The session was paused or resumed, by <see cref="SetPaused"/> or by anything else, a tool for example. True when it is
    /// paused now. A controller whose sessions only pause through <see cref="SetPaused"/> keeps this implementation.
    /// </summary>
    event Action<bool> PausedChanged
    {
        add { }
        remove { }
    }
}
