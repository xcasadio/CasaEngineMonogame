using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets.Data;

namespace CasaEngine.Engine.Plugins;

/// <summary>
/// Hosts every module of a project, runtime and editor, in one load context (ADR-0406), so that a type is the same for all of them.
/// A dependency is, in this order: a module already loaded here; an assembly the host provides, whatever copy lies beside the
/// plugin; a private dependency, found beside the module that needs it, then beside the others.
/// </summary>
public sealed class PluginAssemblyHost
{
    private static readonly Lazy<HashSet<string>> TrustedAssemblyNames = new(() =>
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(Path.GetFileNameWithoutExtension)
            .ToHashSet(StringComparer.OrdinalIgnoreCase));

    private readonly bool _isCollectible;
    private PluginLoadContext _context;

    /// <param name="isCollectible">True in the editor, which unloads the modules; false in the game.</param>
    public PluginAssemblyHost(bool isCollectible)
    {
        _isCollectible = isCollectible;
    }

    public bool IsLoaded => _context != null;

    /// <summary>The context that the last <see cref="Unload"/> left alive; null when it was collected.</summary>
    internal WeakReference UncollectedContext { get; private set; }

    /// <summary>Loads one module, and at once the private dependencies it references.</summary>
    /// <exception cref="InvalidOperationException">Another module already has this assembly name.</exception>
    /// <exception cref="FileLoadException">A private dependency is already loaded in an older version than the module asks for.</exception>
    public Assembly Load(string assemblyPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(assemblyPath);

        var fullPath = Path.GetFullPath(assemblyPath);
        var name = AssemblyName.GetAssemblyName(fullPath).Name!;
        _context ??= new PluginLoadContext(_isCollectible);
        return _context.LoadModule(name, fullPath);
    }

    /// <summary>
    /// Forgets the modules. For an unloadable context, unloads it and waits for it to be collected; false when something still
    /// references a type of a module (live object, cached type, event subscription...).
    /// </summary>
    public bool Unload()
    {
        if (_context == null)
        {
            return true;
        }

        if (!_isCollectible)
        {
            _context = null;
            return true;
        }

        var weakContext = StartUnload();
        if (!TryCollect(weakContext, 20) && !TypedDataTypeRelease.TryCollect(weakContext))
        {
            UncollectedContext = weakContext;
            return false;
        }

        Logs.WriteInfo("Plugin context unloaded.");
        return true;
    }

    internal static bool TryCollect(WeakReference context, int attempts)
    {
        for (var i = 0; context.IsAlive && i < attempts; i++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
        }

        return !context.IsAlive;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference StartUnload()
    {
        var weakContext = new WeakReference(_context);
        _context.ForgetAssemblies();
        _context.Unload();
        _context = null;
        return weakContext;
    }

    /// <summary>True for an assembly of the default context, loaded or not yet: its copies beside a plugin are never used.</summary>
    internal static bool IsProvidedByHost(string assemblyName)
    {
        foreach (var loaded in AssemblyLoadContext.Default.Assemblies)
        {
            if (string.Equals(loaded.GetName().Name, assemblyName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return TrustedAssemblyNames.Value.Contains(assemblyName);
    }

    /// <summary>True for the context that holds the modules of a project and their private dependencies.</summary>
    internal static bool IsPluginContext(AssemblyLoadContext context) => context is PluginLoadContext;

    private sealed class PluginLoadContext : AssemblyLoadContext
    {
        private readonly Dictionary<string, Assembly> _modules = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Assembly> _privateDependencies = new(StringComparer.OrdinalIgnoreCase);

        // The module being loaded comes first: it is the one that asks.
        private readonly List<AssemblyDependencyResolver> _resolvers = new();

        public PluginLoadContext(bool isCollectible)
            : base("Plugins", isCollectible)
        {
        }

        /// <summary>
        /// Called before the unload: the runtime keeps this object until its assemblies are collected, so an assembly it still
        /// referenced would never be.
        /// </summary>
        public void ForgetAssemblies()
        {
            _modules.Clear();
            _privateDependencies.Clear();
        }

        public Assembly LoadModule(string name, string path)
        {
            if (_modules.ContainsKey(name))
            {
                throw new InvalidOperationException($"A plugin module named '{name}' is already loaded; '{path}' is refused.");
            }

            if (IsProvidedByHost(name))
            {
                Logs.WriteInfo($"Plugin module '{name}' is already part of the application: its copy '{path}' is not loaded.");
                var hostAssembly = Default.LoadFromAssemblyName(new AssemblyName(name));
                _modules.Add(name, hostAssembly);
                return hostAssembly;
            }

            var resolver = new AssemblyDependencyResolver(path);
            _resolvers.Insert(0, resolver);
            try
            {
                var module = LoadFromAssemblyPath(path);
                LoadPrivateDependencies(module);
                _modules.Add(name, module);
                _resolvers.Add(resolver);
                return module;
            }
            finally
            {
                _resolvers.RemoveAt(0);
            }
        }

        protected override Assembly Load(AssemblyName assemblyName)
        {
            var name = assemblyName.Name!;
            if (_modules.TryGetValue(name, out var module))
            {
                return module;
            }

            if (IsProvidedByHost(name))
            {
                return null;
            }

            return _privateDependencies.TryGetValue(name, out var dependency) ? dependency : LoadPrivate(assemblyName);
        }

        protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        {
            foreach (var resolver in _resolvers)
            {
                if (resolver.ResolveUnmanagedDllToPath(unmanagedDllName) is { } path)
                {
                    return LoadUnmanagedDllFromPath(path);
                }
            }

            return IntPtr.Zero;
        }

        // Loaded with the module rather than at first use, so that the module that asks is known and the versions are compared now.
        // A reference found nowhere is left to the validation of the types: it may never be used.
        private void LoadPrivateDependencies(Assembly assembly)
        {
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                var name = reference.Name!;
                if (_modules.ContainsKey(name) || IsProvidedByHost(name))
                {
                    continue;
                }

                if (_privateDependencies.TryGetValue(name, out var loaded))
                {
                    var loadedVersion = loaded.GetName().Version;
                    if (reference.Version != null && loadedVersion < reference.Version)
                    {
                        throw new FileLoadException(
                            $"'{assembly.GetName().Name}' needs '{name}' version {reference.Version}, but version {loadedVersion} is already loaded for another plugin.");
                    }

                    continue;
                }

                LoadPrivate(reference);
            }
        }

        private Assembly LoadPrivate(AssemblyName reference)
        {
            foreach (var resolver in _resolvers)
            {
                if (resolver.ResolveAssemblyToPath(reference) is { } path)
                {
                    var assembly = LoadFromAssemblyPath(path);
                    _privateDependencies[reference.Name!] = assembly;
                    LoadPrivateDependencies(assembly);
                    return assembly;
                }
            }

            return null;
        }
    }
}
