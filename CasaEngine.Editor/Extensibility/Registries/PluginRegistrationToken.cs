using System;

namespace CasaEngine.Editor.Extensibility.Registries;

/// <summary>Removes one registration, once. It forgets what it removed, so a plugin that keeps it does not keep the editor's objects.</summary>
internal sealed class PluginRegistrationToken : IDisposable
{
    private Action _remove;

    public PluginRegistrationToken(Action remove)
    {
        _remove = remove ?? throw new ArgumentNullException(nameof(remove));
    }

    public void Dispose()
    {
        var remove = _remove;
        _remove = null;
        remove?.Invoke();
    }
}
