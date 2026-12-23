using CasaEngine.Core.Logging;

namespace CasaEngine.Engine.Plugins;

/// <summary>
/// What a plugin registered, to be undone by the engine when the plugin stops (ADR-0393). Entries are undone in reverse
/// order, each exactly once; an entry that throws is logged and does not stop the following ones.
/// </summary>
public sealed class PluginRegistrationScope : IDisposable
{
    private readonly string _ownerName;
    private readonly List<Action> _undoActions = new();

    /// <param name="ownerName">Name written in the log when an entry fails to undo itself.</param>
    public PluginRegistrationScope(string ownerName = null)
    {
        _ownerName = ownerName ?? string.Empty;
    }

    /// <summary>True once the scope has been undone: it accepts no more entries.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Entrusts an object to dispose when the plugin stops.</summary>
    /// <exception cref="ObjectDisposedException">The scope was already undone; <paramref name="registration"/> is disposed first.</exception>
    public void Add(IDisposable registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        Add(registration.Dispose);
    }

    /// <summary>Entrusts an action to run when the plugin stops, such as an event unsubscription.</summary>
    /// <exception cref="ObjectDisposedException">The scope was already undone; <paramref name="undo"/> is run first.</exception>
    public void Add(Action undo)
    {
        ArgumentNullException.ThrowIfNull(undo);

        if (IsDisposed)
        {
            // The registration already took place: refusing it without undoing it would leave it active forever.
            Undo(undo);
            throw new ObjectDisposedException(nameof(PluginRegistrationScope), $"Plugin '{_ownerName}' has stopped and cannot register anything.");
        }

        _undoActions.Add(undo);
    }

    /// <summary>Undoes every entry, last added first. Only the first call does something.</summary>
    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        for (var i = _undoActions.Count - 1; i >= 0; i--)
        {
            Undo(_undoActions[i]);
        }

        // The actions hold types of the plugin: dropping them lets its load context be collected.
        _undoActions.Clear();
    }

    private void Undo(Action undo)
    {
        try
        {
            undo();
        }
        catch (Exception exception)
        {
            Logs.WriteError($"Stopping plugin '{_ownerName}': an entry could not be undone: {exception}");
        }
    }
}
