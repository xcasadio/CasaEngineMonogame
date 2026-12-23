using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;

namespace CasaEngine.Engine.Plugins;

/// <summary>
/// The typed data schemas and asset loaders the plugins declare (ADR-0393). A declaration waits for the content manager of the game,
/// which is created after the plugins in the launcher and before them in the editor, so a plugin declares the same way in both.
/// </summary>
public sealed class PluginAssetRegistrations
{
    private readonly List<Declaration> _declarations = new();
    private readonly List<AssetContentManager> _managers = new();

    // Checks the arguments of a schema at its declaration, before any content manager is there to do it.
    private readonly TypedDataSchemaRegistry _declaredSchemas = new();

    /// <summary>Applies the declarations, in order, to a content manager that has its engine loaders, and the next ones at once.</summary>
    /// <exception cref="InvalidOperationException">The host already registered one of them on this manager; nothing is applied.</exception>
    public void Attach(AssetContentManager assetContentManager)
    {
        ArgumentNullException.ThrowIfNull(assetContentManager);
        if (_managers.Contains(assetContentManager))
        {
            throw new InvalidOperationException("The declarations of the plugins are already applied to this content manager.");
        }

        for (var i = 0; i < _declarations.Count; i++)
        {
            try
            {
                Apply(_declarations[i], assetContentManager);
            }
            catch
            {
                while (--i >= 0)
                {
                    _declarations[i].Withdraw(assetContentManager);
                }

                throw;
            }
        }

        _managers.Add(assetContentManager);
    }

    /// <summary>Forgets a content manager that is being disposed, with what was applied to it. Does nothing for an unknown one.</summary>
    public void Detach(AssetContentManager assetContentManager)
    {
        if (_managers.Remove(assetContentManager))
        {
            foreach (var declaration in _declarations)
            {
                declaration.Forget(assetContentManager);
            }
        }
    }

    /// <summary>The registry given to one plugin: its declarations are withdrawn with <paramref name="scope"/>.</summary>
    internal IPluginAssetRegistry CreateRegistry(string ownerName, PluginRegistrationScope scope) => new OwnerRegistry(this, ownerName, scope);

    private IDisposable Declare(string ownerName, string key, PluginRegistrationScope scope, Func<HostAssetRegistry, IDisposable> apply, Action undeclare)
    {
        var declaration = new Declaration(ownerName, key, apply);
        try
        {
            foreach (var manager in _managers)
            {
                Apply(declaration, manager);
            }
        }
        catch
        {
            declaration.WithdrawAll();
            undeclare?.Invoke();
            throw;
        }

        _declarations.Add(declaration);
        var registration = new PluginRegistration(() =>
        {
            _declarations.Remove(declaration);
            undeclare?.Invoke();
            declaration.WithdrawAll();
        });
        scope.Add(registration);
        return registration;
    }

    private void ThrowIfDeclared(string ownerName, string key)
    {
        if (_declarations.Find(declaration => string.Equals(declaration.Key, key, StringComparison.Ordinal)) is { } existing)
        {
            throw new InvalidOperationException($"{ownerName} cannot register the {key}: {existing.OwnerName} already did.");
        }
    }

    private static void Apply(Declaration declaration, AssetContentManager manager)
    {
        try
        {
            declaration.Apply(manager);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException($"{declaration.OwnerName} cannot register the {declaration.Key}: {exception.Message}", exception);
        }
    }

    private sealed class OwnerRegistry(PluginAssetRegistrations registrations, string ownerName, PluginRegistrationScope scope) : IPluginAssetRegistry
    {
        public IDisposable RegisterTypedDataSchema<T>(string schemaId, int version) where T : class
        {
            var key = $"typed data schema '{schemaId}' version {version}";
            registrations.ThrowIfDeclared(ownerName, key);
            var schema = registrations._declaredSchemas.Add<T>(schemaId, version);
            return registrations.Declare(ownerName, key, scope,
                registry => registry.RegisterTypedDataSchema<T>(schemaId, version),
                () => registrations._declaredSchemas.Remove(schema));
        }

        public IDisposable RegisterAssetLoader(Type assetType, IAssetLoader loader)
        {
            ArgumentNullException.ThrowIfNull(assetType);
            ArgumentNullException.ThrowIfNull(loader);

            var key = $"loader of asset type '{assetType.FullName}'";
            if (AssetLoaderRegistry.EngineAssetTypes.Contains(assetType))
            {
                throw new InvalidOperationException($"{ownerName} cannot register the {key}: it belongs to the engine.");
            }

            registrations.ThrowIfDeclared(ownerName, key);
            return registrations.Declare(ownerName, key, scope, registry => registry.RegisterAssetLoader(assetType, loader), null);
        }
    }

    private sealed class Declaration(string ownerName, string key, Func<HostAssetRegistry, IDisposable> apply)
    {
        private readonly Dictionary<AssetContentManager, IDisposable> _applied = new();

        public string OwnerName { get; } = ownerName;

        public string Key { get; } = key;

        public void Apply(AssetContentManager manager) => _applied.Add(manager, apply(new HostAssetRegistry(manager, OwnerName)));

        public void Withdraw(AssetContentManager manager)
        {
            if (_applied.Remove(manager, out var registration))
            {
                registration.Dispose();
            }
        }

        public void WithdrawAll()
        {
            foreach (var registration in _applied.Values)
            {
                registration.Dispose();
            }

            _applied.Clear();
        }

        public void Forget(AssetContentManager manager) => _applied.Remove(manager);
    }
}
