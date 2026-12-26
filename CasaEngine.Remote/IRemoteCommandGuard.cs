namespace CasaEngine.Remote;

/// <summary>What a host does around a command that may change what it shows; the editor suspends a gizmo drag.</summary>
internal interface IRemoteCommandGuard
{
    /// <summary>Game thread, before the command reads anything. Returns the state given back to <see cref="After"/>.</summary>
    object Before(RemoteCommand command);

    /// <param name="refused">The command answered with an error, so it changed nothing.</param>
    void After(object state, bool refused);
}
