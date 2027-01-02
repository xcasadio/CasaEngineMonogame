using CasaEngine.EditorServices.Plugins;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Plugins;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>The copies and the builds of the plugins that no editor uses any more are deleted, and nothing else (ADR-0406).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorScratchFolderTests : IDisposable
{
    private readonly PluginTestProject _project = new();

    public void Dispose() => _project.Dispose();

    [Fact]
    public void OnlyTheFoldersOfEditorsThatEnded_AreDeleted()
    {
        string parent = Path.Combine(_project.Path, "Copies");
        string foreign = Directory.CreateDirectory(Path.Combine(parent, "of-something-else")).FullName;
        using var running = new EditorScratchFolder(parent, "running");
        string ended = Path.Combine(parent, "ended");
        Directory.CreateDirectory(ended);
        File.Copy(Directory.GetFiles(running.Path).Select(CopyMarkerName).Single(), Path.Combine(ended, Path.GetFileName(Directory.GetFiles(running.Path).Single())));
        Directory.CreateDirectory(Path.Combine(ended, "module"));
        File.WriteAllText(Path.Combine(ended, "module", "Old.dll"), "old");

        using var next = new EditorScratchFolder(parent, "next");

        Assert.Equal(new[] { "next", "of-something-else", "running" }, Directory.GetDirectories(parent).Select(Path.GetFileName).Order());
        Assert.True(Directory.Exists(foreign));

        // The marker of a running editor cannot be read, so an empty file of the same name stands for the one of an ended editor.
        string CopyMarkerName(string marker)
        {
            string empty = Path.Combine(_project.Path, "empty");
            File.WriteAllText(empty, string.Empty);
            return empty;
        }
    }

    [Fact]
    public void ALinkInAFolder_IsDeleted_AndNotWhatItPointsTo()
    {
        string parent = Path.Combine(_project.Path, "Copies");
        string target = Directory.CreateDirectory(Path.Combine(_project.Path, "Target")).FullName;
        File.WriteAllText(Path.Combine(target, "Kept.txt"), "kept");
        var folder = new EditorScratchFolder(parent, "linked");
        Directory.CreateDirectory(Path.Combine(folder.Path, "module"));
        foreach (string link in new[] { Path.Combine(folder.Path, "direct"), Path.Combine(folder.Path, "module", "nested") })
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
            {
                CreateNoWindow = true,
                RedirectStandardOutput = true,
            });
            process.WaitForExit();
            Assert.True(File.Exists(Path.Combine(link, "Kept.txt")));
        }

        folder.Dispose();

        Assert.False(Directory.Exists(folder.Path));
        Assert.True(File.Exists(Path.Combine(target, "Kept.txt")));
    }

    [Fact]
    public void ARelativeProjectPath_KeepsItsFolder_WhenTheCurrentFolderChanges()
    {
        string current = Environment.CurrentDirectory;
        try
        {
            Environment.CurrentDirectory = _project.Path;
            var folder = new EditorScratchFolder(Path.Combine(".", "Copies"), "relative");
            string made = Path.Combine(_project.Path, "Copies", "relative");
            Assert.True(Directory.Exists(made));

            Environment.CurrentDirectory = Path.GetTempPath();
            folder.Dispose();

            Assert.False(Directory.Exists(made));
        }
        finally
        {
            Environment.CurrentDirectory = current;
        }
    }

    [Fact]
    public void AFileStillHeld_LeavesTheFolderForLater()
    {
        string parent = Path.Combine(_project.Path, "Copies");
        var folder = new EditorScratchFolder(parent, "held");
        string held = Path.Combine(folder.Path, "Held.dll");
        using (File.Open(held, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            folder.Dispose();
            Assert.True(File.Exists(held));
        }

        using var next = new EditorScratchFolder(parent, "next");
        Assert.False(Directory.Exists(folder.Path));
    }

    [Fact]
    public void ThePreviousBuild_AndAFailedOne_LeaveNoFolder()
    {
        _project.AddManifest("Built", new JObject
        {
            ["FormatVersion"] = 1,
            ["Id"] = "Built",
            ["Runtime"] = new JObject { ["Assembly"] = "Binaries/Runtime/Built.dll", ["Csproj"] = "Source/Built.csproj" },
        });
        Directory.CreateDirectory(Path.Combine(_project.Path, "Plugins", "Built", "Source"));
        File.WriteAllText(Path.Combine(_project.Path, "Plugins", "Built", "Source", "Built.csproj"), "<Project />");
        bool fails = false;
        var service = new EditorPluginBuildService((_, folder, file) =>
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, file);
            File.WriteAllText(path, "built");
            return new ScriptBuildResult { Success = !fails, BuildDirectory = folder, OutputAssemblyPath = path, Errors = Array.Empty<string>() };
        });
        string builds = Path.Combine(_project.Path, ".casaeditor", "plugin-build");
        var modules = EditorPluginBuildService.FindModules(_project.Settings, _project.Path);

        service.Install(service.Build(modules, _project.Path));
        string first = Assert.Single(Directory.GetDirectories(builds));
        service.Install(service.Build(modules, _project.Path));
        string second = Assert.Single(Directory.GetDirectories(builds));
        Assert.NotEqual(first, second);

        // The current build may be what the editor loaded: a failure does not touch it.
        fails = true;
        Assert.False(service.Build(modules, _project.Path).Success);
        Assert.Equal(second, Assert.Single(Directory.GetDirectories(builds)));
    }

    [Fact]
    public void AnIdentifierAlreadyTaken_IsDrawnAgain()
    {
        string parent = Path.Combine(_project.Path, "Builds");
        Directory.CreateDirectory(Path.Combine(parent, "date-11111111"));
        var ids = new Queue<string>(new[] { "11111111", "22222222" });

        string path = EditorScratchFolder.NewFolderPath(parent, "date-", ids.Dequeue);

        Assert.Equal(Path.Combine(parent, "date-22222222"), path);
    }

    [Fact]
    public void ABuildThatThrows_LeavesNoFolder()
    {
        var service = new EditorPluginBuildService((_, folder, _) => throw new IOException($"Cannot build in {folder}."));
        var modules = OneModule();

        Assert.Throws<IOException>(() => service.Build(modules, _project.Path));

        Assert.Empty(Directory.GetDirectories(Path.Combine(_project.Path, ".casaeditor", "plugin-build")));
    }

    [Fact]
    public void ACancelledBuild_LeavesNoFolder()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var service = new EditorPluginBuildService((_, _, _) => throw new InvalidOperationException("A cancelled build must not compile."));
        var modules = OneModule();

        Assert.ThrowsAny<OperationCanceledException>(() => service.Build(modules, _project.Path, cancellation.Token));

        Assert.Empty(Directory.GetDirectories(Path.Combine(_project.Path, ".casaeditor", "plugin-build")));
    }

    // A name made of the time is shared by two builds of the same millisecond, which a test cannot provoke for sure.
    [Fact]
    public void TheFolderOfABuild_HasANameOfItsOwn()
    {
        var service = new EditorPluginBuildService((_, folder, file) => new ScriptBuildResult
        {
            Success = true, BuildDirectory = folder, OutputAssemblyPath = Path.Combine(folder, file), Errors = Array.Empty<string>(),
        });

        var build = service.Build(OneModule(), _project.Path);

        string name = Path.GetFileName(Assert.Single(Directory.GetDirectories(Path.Combine(_project.Path, ".casaeditor", "plugin-build"))));
        Assert.Matches("^[0-9a-f]{8}$", name);
        build.Discard();
    }

    private IReadOnlyList<PluginBuildModule> OneModule()
    {
        _project.AddManifest("Built", new JObject
        {
            ["FormatVersion"] = 1,
            ["Id"] = "Built",
            ["Runtime"] = new JObject { ["Assembly"] = "Binaries/Runtime/Built.dll", ["Csproj"] = "Source/Built.csproj" },
        });
        Directory.CreateDirectory(Path.Combine(_project.Path, "Plugins", "Built", "Source"));
        File.WriteAllText(Path.Combine(_project.Path, "Plugins", "Built", "Source", "Built.csproj"), "<Project />");
        return EditorPluginBuildService.FindModules(_project.Settings, _project.Path);
    }

    [Fact]
    public void TheCopiesOfALoader_AreInOneFolder()
    {
        string copies = Path.Combine(_project.Path, "Copies");
        var manager = new PluginManager { FailurePolicy = PluginFailurePolicy.Continue };
        _ = new EditorPluginModuleLoader(manager, copies);
        _project.AddPlugin("First", "public class CopiedFirst { }");
        _project.AddPlugin("Second", "public class CopiedSecond { }");

        manager.Load(_project.Settings, _project.Path);
        manager.Load(_project.Settings, _project.Path);

        Assert.Equal(4, Directory.GetDirectories(Assert.Single(Directory.GetDirectories(copies))).Length);
        manager.Unload();
    }
}
