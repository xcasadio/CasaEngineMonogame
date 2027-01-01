using System.Diagnostics;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Configuration.Project;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>The build of the modules of a project: order, stop at the first failure, installation (ADR-0406).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorPluginBuildServiceTests : IDisposable
{
    private readonly PluginTestProject _project = new();
    private readonly List<string> _builds = new();
    private string _failingCsproj;

    public void Dispose() => _project.Dispose();

    [Fact]
    public void Modules_AreBuiltRuntimeFirst_ThenGameplay_ThenEditor()
    {
        AddPluginWithSources("User", "Shared");
        AddPluginWithSources("Shared");
        _project.Settings.GameplayDllName = "Game.dll";
        _project.Settings.GameplayCsprojName = "Gameplay/Game.csproj";

        var build = Build();

        Assert.True(build.Success);
        Assert.Equal(new[] { "Shared.Runtime", "User.Runtime", "Game", "Shared.Editor", "User.Editor" }, _builds);
        Assert.Equal(5, build.Outputs.Select(output => Path.GetDirectoryName(output.BuiltAssemblyPath)).Distinct().Count());
        Assert.All(build.Outputs, output => Assert.StartsWith(Path.Combine(_project.Path, ".casaeditor", "plugin-build"), output.BuiltAssemblyPath));
    }

    [Fact]
    public void TheFirstFailure_StopsTheBuild_AndNothingIsReplaced()
    {
        AddPluginWithSources("First");
        AddPluginWithSources("Second");
        _failingCsproj = "First.Editor";

        var build = Build();

        Assert.False(build.Success);
        Assert.Equal("First", build.FailedModule!.OwnerId);
        Assert.Equal(PluginModuleKind.Editor, build.FailedModule.Kind);
        Assert.Equal(new[] { "First.Runtime", "Second.Runtime", "First.Editor" }, _builds);
        Assert.False(Directory.Exists(Path.Combine(_project.Path, "Plugins", "First", "Binaries")));
        Assert.Empty(new EditorPluginBuildService(FakeBuild).Install(build));
    }

    [Fact]
    public void AModuleWithoutCsproj_IsNotBuilt()
    {
        _project.AddPlugin("Delivered", "public class DeliveredType { }");

        Assert.Empty(FindModules());
        Assert.False(EditorPluginBuildService.IsOutOfDate(FindModules()));
    }

    [Fact]
    public void Install_LeavesOutTheEngineAndTheOtherModules_AndKeepsPrivateFiles()
    {
        AddPluginWithSources("Shared");
        AddPluginWithSources("User", "Shared");
        var service = new EditorPluginBuildService(FakeBuild);
        var build = service.Build(FindModules(), _project.Path);
        foreach (var (_, path) in build.Outputs)
        {
            string folder = Path.GetDirectoryName(path)!;
            foreach (string name in new[] { "CasaEngine.dll", "CasaEngine.pdb", "MonoGame.Framework.dll", "Newtonsoft.Json.dll", "Shared.Runtime.dll", "Private.dll", "Private.pdb", "settings.xml", "runtimes/win-x64/native/private-native.dll" })
            {
                string file = Path.Combine(folder, name);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                if (!File.Exists(file))
                {
                    File.WriteAllText(file, name);
                }
            }
        }

        Assert.Empty(service.Install(build));

        string binaries = Path.Combine(_project.Path, "Plugins", "User", "Binaries");
        Assert.Equal(new[] { "Private.dll", "Private.pdb", "User.Runtime.dll", "runtimes/win-x64/native/private-native.dll" }, ListFiles(Path.Combine(binaries, "Runtime")));
        Assert.Equal(new[] { "Private.dll", "Private.pdb", "User.Editor.dll", "runtimes/win-x64/native/private-native.dll" }, ListFiles(Path.Combine(binaries, "Editor")));
    }

    [Fact]
    public void AModuleThatCannotBeReplaced_IsLoadedFromItsBuild()
    {
        AddPluginWithSources("Held");
        var service = new EditorPluginBuildService(FakeBuild);
        service.Install(service.Build(FindModules(), _project.Path));
        string installed = Path.Combine(_project.Path, "Plugins", "Held", "Binaries", "Runtime", "Held.Runtime.dll");
        var build = service.Build(FindModules(), _project.Path);

        using (File.Open(installed, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var notReplaced = service.Install(build);

            Assert.Equal(new[] { installed }, notReplaced.Keys);
            Assert.Equal(build.Outputs[0].BuiltAssemblyPath, notReplaced[installed]);
        }
    }

    [Fact]
    public void AModule_IsOutOfDate_WhenItIsMissingOrOlderThanASource()
    {
        AddPluginWithSources("Stale");
        Assert.True(EditorPluginBuildService.IsOutOfDate(FindModules()));

        var service = new EditorPluginBuildService(FakeBuild);
        service.Install(service.Build(FindModules(), _project.Path));
        Assert.False(EditorPluginBuildService.IsOutOfDate(FindModules()));

        string source = Path.Combine(_project.Path, "Plugins", "Stale", "Source", "Stale.Editor", "Code.cs");
        File.SetLastWriteTimeUtc(source, DateTime.UtcNow.AddMinutes(1));
        Assert.True(EditorPluginBuildService.IsOutOfDate(FindModules()));
    }

    [Fact]
    public void AModule_IsOutOfDate_WhenASourceWasRemoved()
    {
        AddPluginWithSources("Removed");
        string extra = Path.Combine(_project.Path, "Plugins", "Removed", "Source", "Removed.Editor", "Extra.cs");
        File.WriteAllText(extra, string.Empty);
        var service = new EditorPluginBuildService(FakeBuild);
        service.Install(service.Build(FindModules(), _project.Path));
        Assert.False(EditorPluginBuildService.IsOutOfDate(FindModules()));
        Assert.True(File.Exists(Path.Combine(_project.Path, ".casaeditor", "script-build", "Removed.Editor.sources.txt")));
        Assert.Empty(Directory.GetFiles(Path.Combine(_project.Path, "Plugins"), "*.sources.txt", SearchOption.AllDirectories));

        File.Delete(extra);

        Assert.True(EditorPluginBuildService.IsOutOfDate(FindModules()));
    }

    [Fact]
    public void TheEnginePath_IsWrittenBesideACsprojThatImportsIt_Only()
    {
        AddPluginWithSources("Imports");
        string source = Path.Combine(_project.Path, "Plugins", "Imports", "Source");
        File.WriteAllText(Path.Combine(source, "Imports.Runtime", "Imports.Runtime.csproj"), "<Project><Import Project=\"CasaEngine.EnginePath.props\" /></Project>");

        EditorPluginBuildService.EnsureEnginePathProps(FindModules(), AppContext.BaseDirectory);

        Assert.True(File.Exists(Path.Combine(source, "Imports.Runtime", "CasaEngine.EnginePath.props")));
        Assert.False(File.Exists(Path.Combine(source, "Imports.Editor", "CasaEngine.EnginePath.props")));
    }

    [Fact]
    public void ARealBuild_OfTwoLinkedModules_CanBeLoaded()
    {
        string csproj(string reference) => $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup>
              <ItemGroup>{reference}</ItemGroup>
            </Project>
            """;
        AddPluginWithSources("Real");
        string source = Path.Combine(_project.Path, "Plugins", "Real", "Source");
        File.WriteAllText(Path.Combine(source, "Real.Runtime", "Real.Runtime.csproj"), csproj(string.Empty));
        File.WriteAllText(Path.Combine(source, "Real.Runtime", "Code.cs"), "public class RealType { }");
        File.WriteAllText(Path.Combine(source, "Real.Editor", "Real.Editor.csproj"), csproj("<ProjectReference Include=\"../Real.Runtime/Real.Runtime.csproj\" Private=\"false\" />"));
        File.WriteAllText(Path.Combine(source, "Real.Editor", "Code.cs"), "public class RealEditor { public RealType Edited; }");

        var service = new EditorPluginBuildService();
        var build = service.Build(FindModules(), _project.Path);

        Assert.True(build.Success, string.Join(Environment.NewLine, build.Errors));
        Assert.Empty(service.Install(build));
        string binaries = Path.Combine(_project.Path, "Plugins", "Real", "Binaries");
        Assert.DoesNotContain("Real.Runtime.dll", ListFiles(Path.Combine(binaries, "Editor")));

        var manager = new PluginManager();
        var loader = new EditorPluginModuleLoader(manager);
        manager.Load(_project.Settings, _project.Path);
        Assert.Null(Assert.Single(loader.LoadEditorModules()).Failure);
        manager.Unload();
    }

    private void AddPluginWithSources(string id, params string[] dependencies)
    {
        JObject Module(string kind) => new()
        {
            ["Assembly"] = $"Binaries/{kind}/{id}.{kind}.dll",
            ["Csproj"] = $"Source/{id}.{kind}/{id}.{kind}.csproj",
        };

        _project.AddManifest(id, new JObject
        {
            ["FormatVersion"] = 1,
            ["Id"] = id,
            ["Dependencies"] = new JArray(dependencies),
            ["Runtime"] = Module("Runtime"),
            ["Editor"] = Module("Editor"),
        });
        foreach (string kind in new[] { "Runtime", "Editor" })
        {
            string folder = Path.Combine(_project.Path, "Plugins", id, "Source", $"{id}.{kind}");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, $"{id}.{kind}.csproj"), "<Project />");
            File.WriteAllText(Path.Combine(folder, "Code.cs"), string.Empty);
        }
    }

    // The build of an editor module compiles the runtime module it references: the compiler an editor left on the former
    // is waited for before the latter is built.
    [Fact]
    public void ABuildWaitsForTheCompilerLeftOnAnyModule_BeforeItBuildsOne()
    {
        AddPluginWithSources("Bob");
        var modules = FindModules();
        string editorCsproj = modules.Single(module => module.Kind == PluginModuleKind.Editor).CsprojPath;
        using var left = Process.Start(new ProcessStartInfo("ping", "-n 5 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!;
        left.BeginOutputReadLine();
        string obj = Path.Combine(Path.GetDirectoryName(editorCsproj)!, "obj");
        Directory.CreateDirectory(obj);
        File.WriteAllLines(Path.Combine(obj, Path.GetFileName(editorCsproj) + ".casaeditor-build"),
            [left.Id.ToString(), left.StartTime.ToUniversalTime().Ticks.ToString()]);

        bool ranBeside = false;
        var service = new EditorPluginBuildService((csprojPath, outputFolder, assemblyFileName) =>
        {
            ranBeside |= !left.HasExited;
            return FakeBuild(csprojPath, outputFolder, assemblyFileName);
        });

        Assert.True(service.Build(modules, _project.Path).Success);
        Assert.False(ranBeside, "A module was built beside the compiler that was still running.");
    }

    private IReadOnlyList<PluginBuildModule> FindModules() => EditorPluginBuildService.FindModules(_project.Settings, _project.Path);

    private PluginBuildResult Build() => new EditorPluginBuildService(FakeBuild).Build(FindModules(), _project.Path);

    private ScriptBuildResult FakeBuild(string csprojPath, string outputFolder, string assemblyFileName)
    {
        string name = Path.GetFileNameWithoutExtension(csprojPath);
        _builds.Add(name);
        if (name == _failingCsproj)
        {
            return new ScriptBuildResult { Success = false, BuildDirectory = outputFolder, Errors = new[] { "error on purpose" } };
        }

        Directory.CreateDirectory(outputFolder);
        string assembly = Path.Combine(outputFolder, assemblyFileName);
        File.WriteAllText(assembly, name);
        return new ScriptBuildResult { Success = true, BuildDirectory = outputFolder, OutputAssemblyPath = assembly };
    }

    private static IEnumerable<string> ListFiles(string folder)
        => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))
            .OrderBy(file => file, StringComparer.Ordinal);
}
