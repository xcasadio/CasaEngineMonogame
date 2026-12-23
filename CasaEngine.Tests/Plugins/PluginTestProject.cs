using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Configuration.Project;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Tests.Plugins;

/// <summary>A project folder with compiled test plugins, and the events they report.</summary>
internal sealed class PluginTestProject : IDisposable
{
    public const string EventsKey = "casa-plugin-test-events";

    /// <summary>What a test plugin calls to report: <c>Events.Add("...")</c>.</summary>
    public const string EventsSource = """
        internal static class Events
        {
            public static void Add(string text)
                => ((System.Collections.Generic.List<string>)System.AppDomain.CurrentDomain.GetData("casa-plugin-test-events"))?.Add(text);
        }
        """;

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-plugin-project-");

    public PluginTestProject()
    {
        AppDomain.CurrentDomain.SetData(EventsKey, Events);
    }

    public string Path => _root.FullName;

    public ProjectSettings Settings { get; } = new();

    public List<string> Events { get; } = new();

    /// <summary>The source of a plugin that reports its start, its stop and the undoing of one registration.</summary>
    public static string ReportingPlugin(string name, string initialize = "") => $$"""
        public class {{name}}Plugin : CasaEngine.Engine.Plugins.IPluginWithContext, CasaEngine.Engine.Plugins.IPluginWithShutdown
        {
            public void Initialize() { }
            public void Initialize(CasaEngine.Engine.Plugins.PluginContext context)
            {
                Events.Add("{{name}} start");
                context.Registrations.Add(() => Events.Add("{{name}} undo"));
                {{initialize}}
            }
            public void Shutdown() => Events.Add("{{name}} stop");
        }
        {{EventsSource}}
        """;

    /// <summary>Compiles the runtime module of a plugin, writes its manifest and adds it to the project.</summary>
    /// <returns>The path of the assembly.</returns>
    public string AddPlugin(string id, string source, string[] dependencies = null, params string[] references)
    {
        string folder = System.IO.Path.Combine(Path, "Plugins", id);
        string assemblyName = id + ".Runtime";
        string assembly = PluginTestCompiler.Compile(System.IO.Path.Combine(folder, "Binaries", "Runtime"), assemblyName, source, references);
        AddManifest(id, new JObject
        {
            ["FormatVersion"] = 1,
            ["Id"] = id,
            ["Dependencies"] = new JArray(dependencies ?? Array.Empty<string>()),
            ["Runtime"] = new JObject { ["Assembly"] = $"Binaries/Runtime/{assemblyName}.dll" },
        });
        return assembly;
    }

    /// <summary>Compiles the editor module of a plugin already added, and declares it in its manifest.</summary>
    /// <returns>The path of the assembly.</returns>
    public string AddEditorModule(string id, string source, params string[] references)
    {
        string folder = System.IO.Path.Combine(Path, "Plugins", id);
        string assembly = PluginTestCompiler.Compile(System.IO.Path.Combine(folder, "Binaries", "Editor"), id + ".Editor", source, references);
        string manifestPath = System.IO.Path.Combine(folder, id + ".casaplugin");
        JObject manifest = JObject.Parse(File.ReadAllText(manifestPath));
        manifest["Editor"] = new JObject { ["Assembly"] = $"Binaries/Editor/{id}.Editor.dll" };
        File.WriteAllText(manifestPath, manifest.ToString());
        return assembly;
    }

    public string AddManifest(string id, JObject manifest, bool enabled = true)
    {
        string relative = $"Plugins/{id}/{id}.casaplugin";
        string file = System.IO.Path.Combine(Path, relative);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
        File.WriteAllText(file, manifest.ToString());
        Settings.Plugins.Add(new ProjectPluginReference { Path = relative, Enabled = enabled });
        return file;
    }

    public string AddGameplayAssembly(string name, string source, params string[] references)
    {
        Settings.GameplayDllName = name + ".dll";
        return PluginTestCompiler.Compile(Path, name, source, references);
    }

    public void Dispose()
    {
        AppDomain.CurrentDomain.SetData(EventsKey, null);
        try
        {
            _root.Delete(recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
