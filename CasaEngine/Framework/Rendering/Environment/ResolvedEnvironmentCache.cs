namespace CasaEngine.Framework.Rendering.Environment;

internal sealed class ResolvedEnvironmentCache
{
    private bool _hasValue;
    private bool _usesOverride;
    // The settings the value was resolved from. Versions alone do not tell two settings apart: a world just read from its
    // file has version 0 and is clean, as is the world the view showed before.
    private WorldEnvironmentSettings? _worldSettings;
    private WorldEnvironmentSettings? _overrideSettings;
    private int _worldVersion = -1;
    private int _overrideVersion = -1;
    private Color _clearColor;
    private ResolvedEnvironmentSettings _resolvedEnvironment;

    public int CacheVersion { get; private set; }

    public bool TryGet(RenderView view, out ResolvedEnvironmentSettings resolvedEnvironment)
    {
        ArgumentNullException.ThrowIfNull(view);

        var source = view.EnvironmentOverride ?? view.World.EnvironmentSettings;
        bool usesOverride = view.EnvironmentOverride is not null;
        int overrideVersion = view.EnvironmentOverride?.Version ?? -1;

        if (_hasValue
            && !source.IsDirty
            && _usesOverride == usesOverride
            && ReferenceEquals(_worldSettings, view.World.EnvironmentSettings)
            && ReferenceEquals(_overrideSettings, view.EnvironmentOverride)
            && _worldVersion == view.World.EnvironmentSettings.Version
            && _overrideVersion == overrideVersion
            && _clearColor == view.ClearColor
            // A generated sky the view has not shown for a while may have been freed (ADR-0630): resolve it again.
            && _resolvedEnvironment.BackgroundCubemap is not { IsDisposed: true }
            && _resolvedEnvironment.SpecularEnvironmentCubemap is not { IsDisposed: true })
        {
            resolvedEnvironment = _resolvedEnvironment;
            return true;
        }

        resolvedEnvironment = default;
        return false;
    }

    public void Store(RenderView view, in ResolvedEnvironmentSettings resolvedEnvironment)
    {
        ArgumentNullException.ThrowIfNull(view);

        _hasValue = true;
        _usesOverride = view.EnvironmentOverride is not null;
        _worldSettings = view.World.EnvironmentSettings;
        _overrideSettings = view.EnvironmentOverride;
        _worldVersion = view.World.EnvironmentSettings.Version;
        _overrideVersion = view.EnvironmentOverride?.Version ?? -1;
        _clearColor = view.ClearColor;
        _resolvedEnvironment = resolvedEnvironment;
        CacheVersion++;
    }
}