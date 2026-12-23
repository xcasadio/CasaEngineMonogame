using System.Reflection;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests.Scripting;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>
/// What a plugin entrusts to the engine is undone when it stops (ADR-0393): in reverse order, once, whatever fails, with
/// <see cref="IPluginWithShutdown.Shutdown"/> first; the assembly manager undoes the scope of the previous gameplay assembly
/// before it loads another one.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class PluginRegistrationScopeTests
{
    private const string EventsKey = "casa-plugin-scope-test-events";

    [Fact]
    public void Dispose_UndoesEveryEntryInReverseOrder_Once()
    {
        var events = new List<string>();
        var scope = new PluginRegistrationScope("Test");
        scope.Add(() => events.Add("first"));
        scope.Add(new DisposableEntry(() => events.Add("second")));
        scope.Add(() => events.Add("third"));

        scope.Dispose();
        scope.Dispose();

        Assert.Equal(new[] { "third", "second", "first" }, events);
    }

    [Fact]
    public void Dispose_ContinuesAfterAnEntryThatThrows()
    {
        var events = new List<string>();
        var scope = new PluginRegistrationScope("Test");
        scope.Add(() => events.Add("first"));
        scope.Add(() => throw new InvalidOperationException("broken entry"));
        scope.Add(() => events.Add("third"));

        scope.Dispose();

        Assert.Equal(new[] { "third", "first" }, events);
    }

    [Fact]
    public void Add_AfterDispose_UndoesTheEntryAndThrows()
    {
        var undone = 0;
        var scope = new PluginRegistrationScope("Test");
        scope.Dispose();

        Assert.Throws<ObjectDisposedException>(() => scope.Add(() => undone++));
        Assert.Equal(1, undone);
    }

    [Fact]
    public void Shutdown_RunsBeforeTheRegistrationsAreUndone()
    {
        var plugin = new StoppablePlugin();
        var context = new PluginContext(Array.Empty<string>(), "project", "Test.Plugin", "plugin-folder");

        AssemblyManager.InitializePlugin(plugin, context);
        Assert.Equal(new[] { "initialize" }, plugin.Events);
        context.Registrations.Dispose();

        Assert.Equal(new[] { "initialize", "shutdown", "undo" }, plugin.Events);
        Assert.Equal(("Test.Plugin", "plugin-folder"), (context.PluginId, context.PluginDirectory));
    }

    [Fact]
    public void TheAssemblyManager_UndoesThePreviousPluginBeforeItLoadsTheNextOne()
    {
        string directory = Directory.CreateTempSubdirectory("casa-plugin-scope-").FullName;
        var events = new List<string>();
        AppDomain.CurrentDomain.SetData(EventsKey, events);
        var loaded = new List<Assembly>();
        try
        {
            string first = ScriptAssemblyCompiler.CompileScriptAssembly(Path.Combine(directory, "1"), "ScopeReload", 1, PluginSource("first"));
            string second = ScriptAssemblyCompiler.CompileScriptAssembly(Path.Combine(directory, "2"), "ScopeReload", 2, PluginSource("second"));
            var manager = new AssemblyManager();
            manager.AssemblyLoader = path =>
            {
                events.Add("load");
                var assembly = Assembly.LoadFile(path);
                loaded.Add(assembly);
                return assembly;
            };

            manager.Load(first);
            manager.Load(second);
            manager.ReleaseRegistrations();
            manager.ReleaseRegistrations();

            Assert.Equal(
                new[]
                {
                    "load", "first initialize", "first shutdown", "first undo",
                    "load", "second initialize", "second shutdown", "second undo",
                },
                events);
        }
        finally
        {
            AppDomain.CurrentDomain.SetData(EventsKey, null);
            loaded.ForEach(ElementFactory.UnregisterScriptAssembly);
        }
    }

    [Fact]
    public void TheAssemblyManager_UndoesTheRegistrationsOfAFailedInitialization()
    {
        string directory = Directory.CreateTempSubdirectory("casa-plugin-scope-").FullName;
        var events = new List<string>();
        AppDomain.CurrentDomain.SetData(EventsKey, events);
        try
        {
            string path = ScriptAssemblyCompiler.CompileScriptAssembly(directory, "ScopeFailure", 1, PluginSource("broken", fails: true));
            var manager = new AssemblyManager { AssemblyLoader = Assembly.LoadFile };

            Assert.Throws<InvalidOperationException>(() => manager.Load(path));

            Assert.Equal(new[] { "broken initialize", "broken undo" }, events);
        }
        finally
        {
            AppDomain.CurrentDomain.SetData(EventsKey, null);
            ElementFactory.UnregisterScriptAssembly(Assembly.LoadFile(Path.Combine(directory, "ScopeFailure.dll")));
        }
    }

    private static string PluginSource(string name, bool fails = false) => $$"""
        using System;
        using System.Collections.Generic;
        using CasaEngine.Engine.Plugins;

        namespace TestPlugins;

        public class ScopedPlugin : IPluginWithContext, IPluginWithShutdown
        {
            private static void Report(string text)
                => ((List<string>)AppDomain.CurrentDomain.GetData("{{EventsKey}}")).Add("{{name}} " + text);

            public void Initialize() { }

            public void Initialize(PluginContext context)
            {
                Report("initialize");
                context.Registrations.Add(() => Report("undo"));
                if ({{(fails ? "true" : "false")}})
                {
                    throw new InvalidOperationException("broken plugin");
                }
            }

            public void Shutdown() => Report("shutdown");
        }
        """;

    private sealed class DisposableEntry(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }

    private sealed class StoppablePlugin : IPluginWithContext, IPluginWithShutdown
    {
        public List<string> Events { get; } = new();

        public void Initialize() => throw new InvalidOperationException("The context must be used.");

        public void Initialize(PluginContext context)
        {
            Events.Add("initialize");
            context.Registrations.Add(() => Events.Add("undo"));
        }

        public void Shutdown() => Events.Add("shutdown");
    }
}
