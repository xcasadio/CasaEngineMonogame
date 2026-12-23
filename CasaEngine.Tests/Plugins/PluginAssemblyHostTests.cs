using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Plugins;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>One load context for several modules (ADR-0393): shared types, host assemblies first, private dependencies, unload.</summary>
// Unload verification needs a quiet process, and everything that touches a module runs in its own frame: see ScriptAssemblyHostTests.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginAssemblyHostTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-plugin-host-");
    private readonly PluginAssemblyHost _host = new(isCollectible: true);

    [Fact]
    public void TwoModules_ShareTheTypeOfTheFirst_AndTheContextUnloads()
    {
        string a = PluginTestCompiler.Compile(Folder("A"), "HostSharedA", "public class Shared { public static object Make() => new Shared(); }");
        string b = PluginTestCompiler.Compile(Folder("B"), "HostSharedB", "public class User { public static bool Try(object o) => (Shared)o != null; }", a);
        // A forgotten Private=false: the copy beside the second module must not become a second Shared.
        File.Copy(a, Path.Combine(Folder("B"), "HostSharedA.dll"));

        AssertShared(a, b);

        Assert.True(_host.Unload());
        Assert.False(_host.IsLoaded);
        File.Delete(a);
        File.Delete(b);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void AssertShared(string a, string b)
    {
        var instance = Invoke(_host.Load(a), "Shared", "Make");
        Assert.Equal(true, Invoke(_host.Load(b), "User", "Try", instance));
    }

    [Fact]
    public void ACopyOfTheEngineBesideAModule_IsNotLoaded()
    {
        string module = PluginTestCompiler.Compile(Folder("A"), "HostEngineCopy",
            "public class Plugin : CasaEngine.Engine.Plugins.IPlugin { public void Initialize() { } }");
        File.Copy(typeof(IPlugin).Assembly.Location, Path.Combine(Folder("A"), "CasaEngine.dll"));

        AssertIsPlugin(module);

        Assert.True(_host.Unload());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void AssertIsPlugin(string module)
        => Assert.True(typeof(IPlugin).IsAssignableFrom(_host.Load(module).GetType("Plugin")));

    [Fact]
    public void ACopyOfAHostAssemblyNotLoadedYet_IsNotLoaded()
    {
        // An assembly of the application that nothing in these tests uses.
        string hostAssembly = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Single(path => Path.GetFileName(path) == "System.Formats.Tar.dll");
        string module = PluginTestCompiler.Compile(Folder("A"), "HostNotLoadedYet",
            "public class Probe { public static object Make() => new System.Formats.Tar.TarEntryType[1]; }", hostAssembly);
        string copy = Path.Combine(Folder("A"), "System.Formats.Tar.dll");
        File.Copy(hostAssembly, copy);

        Assert.Equal(hostAssembly, LocationOfMadeType(module), ignoreCase: true);
        Assert.True(_host.Unload());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private string LocationOfMadeType(string module)
        => Invoke(_host.Load(module), "Probe", "Make")!.GetType().GetElementType()!.Assembly.Location;

    [Fact]
    public void APrivateDependency_IsFoundBesideItsModule()
    {
        string dependency = PluginTestCompiler.Compile(Folder("A"), "HostPrivate", "public class Tool { public static int Value => 7; }");
        string module = PluginTestCompiler.Compile(Folder("A"), "HostPrivateUser", "public class User { public static object Read() => Tool.Value; }", dependency);

        Assert.Equal(7, LoadAndInvoke(module, "User", "Read"));
        Assert.True(_host.Unload());
    }

    [Fact]
    public void ALoadedPrivateDependency_ServesTheNextModule_WhenItIsRecentEnough()
    {
        string first = CompileUser("A", "HostVersionUserA", "2.0.0.0", value: 2);
        string second = CompileUser("B", "HostVersionUserB", "1.0.0.0", value: 1);

        Assert.Equal(2, LoadAndInvoke(first, "User", "Read"));
        Assert.Equal(2, LoadAndInvoke(second, "User", "Read"));
        Assert.True(_host.Unload());
    }

    [Fact]
    public void AnOlderLoadedPrivateDependency_RefusesTheNextModule_WithBothVersions()
    {
        string first = CompileUser("A", "HostConflictUserA", "1.0.0.0", value: 1);
        string second = CompileUser("B", "HostConflictUserB", "2.0.0.0", value: 2);

        Assert.Equal(1, LoadAndInvoke(first, "User", "Read"));
        var message = LoadFailure<FileLoadException>(second);

        Assert.Contains("1.0.0.0", message);
        Assert.Contains("2.0.0.0", message);
        Assert.Contains("HostVersioned", message);
        Assert.True(_host.Unload());
    }

    [Fact]
    public void ASecondModuleOfTheSameName_IsRefused()
    {
        string first = PluginTestCompiler.Compile(Folder("A"), "HostTwice", "public class One { }");
        string second = PluginTestCompiler.Compile(Folder("B"), "HostTwice", "public class Two { }");
        Discard(first);

        Assert.Contains("HostTwice", LoadFailure<InvalidOperationException>(second));
        Assert.True(_host.Unload());
    }

    [Fact]
    public void AModuleOfTheApplication_IsTheOneOfTheApplication()
    {
        string copy = Path.Combine(Folder("A"), "CasaEngine.dll");
        File.Copy(typeof(IPlugin).Assembly.Location, copy);

        AssertIsEngine(copy);
        Assert.True(_host.Unload());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void AssertIsEngine(string path) => Assert.Same(typeof(IPlugin).Assembly, _host.Load(path));

    // A module and its own copy of HostVersioned, in the given version.
    private string CompileUser(string folder, string name, string version, int value)
    {
        string dependency = PluginTestCompiler.Compile(Folder(folder), "HostVersioned",
            $"[assembly: System.Reflection.AssemblyVersion(\"{version}\")] public class Tool {{ public static int Value => {value}; }}");
        return PluginTestCompiler.Compile(Folder(folder), name, "public class User { public static object Read() => Tool.Value; }", dependency);
    }

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_root.FullName, name)).FullName;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Discard(string module) => _host.Load(module);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private object LoadAndInvoke(string module, string type, string method) => Invoke(_host.Load(module), type, method);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private string LoadFailure<T>(string module) where T : Exception => Assert.Throws<T>(() => { _host.Load(module); }).Message;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static object Invoke(Assembly assembly, string type, string method, params object[] arguments)
        => assembly.GetType(type)!.GetMethod(method)!.Invoke(null, arguments);

    public void Dispose()
    {
        _host.Unload();
        try
        {
            _root.Delete(recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
