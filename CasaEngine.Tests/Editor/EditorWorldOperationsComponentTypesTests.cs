using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Scripting;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The component types the remote commands offer follow the registered script assemblies, across a reload.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorWorldOperationsComponentTypesTests : IDisposable
{
    private const string ComponentName = "RemoteReloadedComponent";
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-remote-types-");

    [Fact]
    public void WithoutScripts_TheSetIsEveryAddableComponentOfTheLoadedAssemblies()
    {
        // The rule the table followed before it read the element factory, unloadable assemblies left out.
        var expected = AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => !assembly.IsCollectible)
            .SelectMany(LoadableTypes)
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericType: false }
                && type.IsSubclassOf(typeof(EntityComponent))
                && type.GetConstructor(Type.EmptyTypes) != null
                && type != typeof(UnresolvedComponent)
                && type != typeof(StaticModelSubMeshComponent)
                && type.GetCustomAttribute<BrowsableAttribute>()?.Browsable != false)
            .GroupBy(type => type.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? type.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => (group.Key, group.First()));

        Assert.Equal(expected, EditorWorldOperations.ComponentTypes.Select(pair => (pair.Key, pair.Value)));
        Assert.True(EditorWorldOperations.ComponentTypes.ContainsKey("Light"));
    }

    [Fact]
    public void AfterAReload_TheNameGivesTheNewType_AndTheOldAssemblyIsReleased()
    {
        var first = new ScriptAssemblyHost();
        var second = new ScriptAssemblyHost();

        LoadAndAssertResolved(first, version: 1);
        Unregister(first);
        LoadAndAssertResolved(second, version: 2);

        Assert.True(first.Unload(), "the component types keep the old script assembly");
        Unregister(second);
        Assert.False(EditorWorldOperations.ComponentTypes.ContainsKey(ComponentName));
        Assert.True(second.Unload());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void LoadAndAssertResolved(ScriptAssemblyHost host, int version)
    {
        string source = $"namespace TestScripts; public class {ComponentName} : CasaEngine.Framework.Scene.Entities.Components.EntityComponent "
            + $"{{ public static int Version => {version}; public override CasaEngine.Framework.Scene.Entities.Components.EntityComponent Clone() => new {ComponentName}(); }}";
        string path = ScriptAssemblyCompiler.CompileScriptAssembly(Path.Combine(_root.FullName, version.ToString()), "RemoteReload", version, source);
        ElementFactory.RegisterScriptAssembly(host.Load(path));

        Assert.Equal(version, EditorWorldOperations.ComponentTypes[ComponentName].GetProperty("Version")!.GetValue(null));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Unregister(ScriptAssemblyHost host) => ElementFactory.UnregisterScriptAssembly(host.LoadedAssembly);

    private static IEnumerable<Type> LoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.Where(type => type != null)!;
        }
    }

    public void Dispose()
    {
        try
        {
            _root.Delete(recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
