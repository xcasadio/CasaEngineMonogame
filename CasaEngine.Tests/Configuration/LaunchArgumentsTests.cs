using CasaEngine.EditorServices.Configuration;
using System.Reflection;
using CasaEngine.Engine;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Tests.Scripting;
using Xunit;

namespace CasaEngine.Tests.Configuration;

/// <summary>
/// The launch arguments reach the gameplay code (ADR-0330): the runtime context keeps them, the assembly manager gives them to a
/// plugin that implements <see cref="IPluginWithContext"/> and initializes any other plugin as before, the project load passes
/// the arguments of its runtime context, and a content folder set by the host is never replaced by a positional argument.
/// </summary>
// Mutates the global project settings, the engine environment and the script registry: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
public class LaunchArgumentsTests
{
    private const string ReportKey = "casa-launch-arguments-test-report";

    // ---- The runtime context ----

    [Fact]
    public void TheRuntimeContext_HasNoLaunchArgumentByDefault_AndRefusesNull()
    {
        var context = GameSettings.CreateRuntimeContext();

        Assert.NotNull(context.LaunchArguments);
        Assert.Empty(context.LaunchArguments);
        Assert.Throws<ArgumentNullException>(() => context.LaunchArguments = null);
        Assert.Throws<ArgumentException>(() => context.LaunchArguments = new[] { "--a", null });
        Assert.Empty(context.LaunchArguments);
    }

    [Fact]
    public void TheRuntimeContext_KeepsACopyOfTheArguments_InOrder_AndItsCloneKeepsThem()
    {
        var context = GameSettings.CreateRuntimeContext();
        var arguments = new List<string> { "--foo", "bar", "--", "" };

        context.LaunchArguments = arguments;
        arguments[0] = "changed";
        arguments.Add("added");

        Assert.Equal(new[] { "--foo", "bar", "--", "" }, context.LaunchArguments);
        Assert.Equal(new[] { "--foo", "bar", "--", "" }, context.Clone().LaunchArguments);
        Assert.Equal(new[] { "--foo", "bar", "--", "" }, context.CloneWithWindowInputSource(null).LaunchArguments);
        Assert.False(context.LaunchArguments is string[], "The list given to the game must not be castable back to a writable array.");
    }

    // ---- The plugin initialization ----

    [Fact]
    public void APluginWithContext_ReceivesTheArgumentsAndTheProjectPath_AndNotTheInitializationWithoutContext()
    {
        var plugin = new RecordingPluginWithContext();
        var context = new PluginContext(new[] { "--foo", "bar" }, "project-folder");

        AssemblyManager.InitializePlugin(plugin, context);

        Assert.Same(context, plugin.Context);
        Assert.Equal(new[] { "--foo", "bar" }, plugin.Context.LaunchArguments);
        Assert.Equal("project-folder", plugin.Context.ProjectPath);
        Assert.Equal(0, plugin.InitializeWithoutContextCalls);
    }

    [Fact]
    public void APluginWithoutContext_IsInitializedAsBefore()
    {
        var plugin = new RecordingPlugin();

        AssemblyManager.InitializePlugin(plugin, new PluginContext(new[] { "--foo" }, "project-folder"));

        Assert.Equal(1, plugin.InitializeCalls);
    }

    [Fact]
    public void APluginContext_RefusesNullArguments_AndReadsANullProjectPathAsEmpty()
    {
        Assert.Throws<ArgumentNullException>(() => new PluginContext(null, "project-folder"));
        Assert.Equal(string.Empty, new PluginContext(Array.Empty<string>(), null).ProjectPath);
    }

    [Fact]
    public void TheAssemblyManager_GivesTheContextToAGameplayAssembly_AndItsOverloadWithoutContextGivesNoArgument()
    {
        string directory = CreateTempDirectory();
        string previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            string path = ScriptAssemblyCompiler.CompileScriptAssembly(directory, "LaunchArgumentsWithContext", version: 1, ReportingPluginSource(withContext: true));

            new AssemblyManager().Load(path, new PluginContext(new[] { "--foo", "bar" }, directory));
            Assert.Equal("context:--foo|bar@" + directory, AppDomain.CurrentDomain.GetData(ReportKey));

            EngineEnvironment.ProjectPath = directory;
            new AssemblyManager().Load(path);
            Assert.Equal("context:@" + directory, AppDomain.CurrentDomain.GetData(ReportKey));
        }
        finally
        {
            AppDomain.CurrentDomain.SetData(ReportKey, null);
            EngineEnvironment.ProjectPath = previousProjectPath;
            ElementFactory.UnregisterScriptAssembly(Assembly.LoadFile(Path.Combine(directory, "LaunchArgumentsWithContext.dll")));
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void TheAssemblyManager_InitializesAPlainPluginOfAGameplayAssembly()
    {
        string directory = CreateTempDirectory();
        try
        {
            string path = ScriptAssemblyCompiler.CompileScriptAssembly(directory, "LaunchArgumentsPlain", version: 1, ReportingPluginSource(withContext: false));

            new AssemblyManager().Load(path, new PluginContext(new[] { "--foo" }, directory));

            Assert.Equal("plain", AppDomain.CurrentDomain.GetData(ReportKey));
        }
        finally
        {
            AppDomain.CurrentDomain.SetData(ReportKey, null);
            ElementFactory.UnregisterScriptAssembly(Assembly.LoadFile(Path.Combine(directory, "LaunchArgumentsPlain.dll")));
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void TheProjectLoad_PassesTheArgumentsOfItsRuntimeContextToTheGameplayCode()
    {
        string directory = CreateTempDirectory();
        string fileName = Path.Combine(directory, "Project.json");
        string previousProjectPath = EngineEnvironment.ProjectPath;
        string previousDll = GameSettings.ProjectSettings.GameplayDllName;
        string previousCsproj = GameSettings.ProjectSettings.GameplayCsprojName;
        try
        {
            ScriptAssemblyCompiler.CompileScriptAssembly(directory, "LaunchArgumentsProject", version: 1, ReportingPluginSource(withContext: true));
            GameSettings.ProjectSettings.GameplayCsprojName = string.Empty;
            GameSettings.ProjectSettings.GameplayDllName = string.Empty;
            ProjectSettingsJsonWriter.Save(fileName);
            string text = File.ReadAllText(fileName).Replace("\"GameplayDllName\": \"\"", "\"GameplayDllName\": \"LaunchArgumentsProject.dll\"");
            Assert.Contains("LaunchArgumentsProject.dll", text);
            File.WriteAllText(fileName, text);

            var runtimeContext = GameSettings.CreateRuntimeContext();
            runtimeContext.LaunchArguments = new[] { "--start", "scene 2" };
            ProjectSettingsHelper.Load(fileName, runtimeContext);

            Assert.Equal("context:--start|scene 2@" + directory, AppDomain.CurrentDomain.GetData(ReportKey));
        }
        finally
        {
            AppDomain.CurrentDomain.SetData(ReportKey, null);
            GameSettings.ProjectSettings.GameplayDllName = previousDll;
            GameSettings.ProjectSettings.GameplayCsprojName = previousCsproj;
            EngineEnvironment.ProjectPath = previousProjectPath;
            ElementFactory.UnregisterScriptAssembly(Assembly.LoadFile(Path.Combine(directory, "LaunchArgumentsProject.dll")));
            DeleteDirectory(directory);
        }
    }

    // ---- The content folder ----

    [Fact]
    public void AContentFolderSetByTheHost_IsNotReplacedByAGameArgument()
    {
        // The command line of the launcher: program, project file, then two game arguments.
        string[] commandLine = { "CasaEngine.Launcher.exe", "Project.json", "--foo", "bar" };

        Assert.Equal("Host/Content", CasaEngineGame.ResolveContentPath("Host/Content", commandLine));
    }

    [Fact]
    public void WithoutAContentFolderSetByTheHost_ThePositionalReadingIsKept()
    {
        Assert.Equal("Custom/Content", CasaEngineGame.ResolveContentPath(string.Empty, new[] { "Host.exe", "Project.json", "Custom/Content" }));
        Assert.Equal(
            Path.Combine(AppContext.BaseDirectory, "Content"),
            CasaEngineGame.ResolveContentPath(string.Empty, new[] { "Host.exe", "Project.json" }));
    }

    private static string ReportingPluginSource(bool withContext)
    {
        string initializeWithContext = withContext
            ? """
                public void Initialize(PluginContext context)
                {
                    System.AppDomain.CurrentDomain.SetData("casa-launch-arguments-test-report",
                        "context:" + string.Join("|", context.LaunchArguments) + "@" + context.ProjectPath);
                }
              """
            : string.Empty;

        return $$"""
            using CasaEngine.Engine.Plugins;

            namespace TestPlugins;

            public class ReportingPlugin : {{(withContext ? "IPluginWithContext" : "IPlugin")}}
            {
                public void Initialize()
                {
                    System.AppDomain.CurrentDomain.SetData("casa-launch-arguments-test-report", "plain");
                }

                {{initializeWithContext}}
            }
            """;
    }

    private static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "casa-launch-arguments-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteDirectory(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private sealed class RecordingPlugin : IPlugin
    {
        public int InitializeCalls { get; private set; }

        public void Initialize() => InitializeCalls++;
    }

    private sealed class RecordingPluginWithContext : IPluginWithContext
    {
        public int InitializeWithoutContextCalls { get; private set; }

        public PluginContext Context { get; private set; }

        public void Initialize() => InitializeWithoutContextCalls++;

        public void Initialize(PluginContext context) => Context = context;
    }
}
