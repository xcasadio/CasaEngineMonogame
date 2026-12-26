namespace CasaEngine.Engine.Plugins;

/// <summary>Undoes one registration, once.</summary>
internal sealed class PluginRegistration : IDisposable
{
    private Action _undo;

    public PluginRegistration(Action undo)
    {
        _undo = undo;
    }

    public void Dispose()
    {
        var undo = _undo;
        _undo = null;
        undo?.Invoke();
    }
}
