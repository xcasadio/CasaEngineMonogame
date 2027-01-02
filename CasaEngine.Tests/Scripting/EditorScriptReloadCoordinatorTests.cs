using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using Xunit;

namespace CasaEngine.Tests.Scripting;

// Reads the global project settings: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
public class EditorScriptReloadCoordinatorTests
{
    [Fact]
    public void WithoutConfiguredCsproj_NothingIsOutOfDate()
    {
        string previous = GameSettings.ProjectSettings.GameplayCsprojName;
        try
        {
            GameSettings.ProjectSettings.GameplayCsprojName = string.Empty;

            Assert.False(EditorScriptReloadCoordinator.IsRebuildConfigured);
            Assert.False(EditorScriptReloadCoordinator.AreScriptsOutOfDate());
            Assert.False(EditorScriptReloadCoordinator.TryRebuildAndReload(null));
        }
        finally
        {
            GameSettings.ProjectSettings.GameplayCsprojName = previous;
        }
    }

    [Fact]
    public void WithConfiguredCsprojAndNoLoadedAssembly_ScriptsAreOutOfDate()
    {
        string previous = GameSettings.ProjectSettings.GameplayCsprojName;
        try
        {
            EditorScriptAssemblyService.Unload();
            GameSettings.ProjectSettings.GameplayCsprojName = "Scripts/Game.csproj";

            Assert.True(EditorScriptReloadCoordinator.IsRebuildConfigured);
            Assert.True(EditorScriptReloadCoordinator.AreScriptsOutOfDate());
        }
        finally
        {
            GameSettings.ProjectSettings.GameplayCsprojName = previous;
        }
    }

    [Fact]
    public void DeleteOldBuilds_KeepsTheLastBuildAndTheLoadedOne()
    {
        var root = Directory.CreateTempSubdirectory("casa-old-builds-");
        try
        {
            var builds = Enumerable.Range(1, 10)
                .Select(index => CreateBuild(root.FullName, $"20261201-1200{index:00}-000"))
                .ToList();

            EditorScriptReloadCoordinator.DeleteOldBuilds(root.FullName, builds[9], Path.Combine(builds[3], "Game.dll"));

            Assert.Equal(new[] { builds[3], builds[9] }, Directory.GetDirectories(root.FullName).Order().ToArray());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void DeleteOldBuilds_LeavesForeignFoldersLockedFilesAndLaterBuilds()
    {
        var root = Directory.CreateTempSubdirectory("casa-old-builds-");
        try
        {
            string foreign = CreateBuild(root.FullName, "keep-me");
            string locked = CreateBuild(root.FullName, "20261201-120001-000");
            string last = CreateBuild(root.FullName, "20261201-120002-000");
            // Started after this build, by another editor on the same project.
            string later = CreateBuild(root.FullName, "20261201-120003-000");
            // Started before this build and still running.
            string running = CreateBuild(root.FullName, "20261201-120000-000");
            using var runningMarker = new FileStream(Path.Combine(running, ".casaeditor-building"), FileMode.Create, FileAccess.Write, FileShare.None);
            // A marker a power cut left behind: nobody holds it.
            string interrupted = CreateBuild(root.FullName, "20261201-115959-000");
            File.WriteAllText(Path.Combine(interrupted, ".casaeditor-building"), string.Empty);
            // A second file in the folder held by another program.
            File.WriteAllText(Path.Combine(locked, "Game.pdb"), "symbols");

            using (File.Open(Path.Combine(locked, "Game.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                EditorScriptReloadCoordinator.DeleteOldBuilds(root.FullName, last, loadedAssemblyPath: null);
            }

            Assert.All(new[] { foreign, locked, last, later, running }, folder => Assert.True(Directory.Exists(folder), folder));
            Assert.True(File.Exists(Path.Combine(running, "Game.dll")));
            Assert.False(Directory.Exists(interrupted));
            // Only the file in use is left of an old folder.
            Assert.True(File.Exists(Path.Combine(locked, "Game.dll")));
            Assert.False(File.Exists(Path.Combine(locked, "Game.pdb")));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    // A folder name ends with an identifier: the date before it says which build is older.
    [Fact]
    public void DeleteOldBuilds_ComparesTheDatesOfFoldersThatEndWithAnIdentifier()
    {
        var root = Directory.CreateTempSubdirectory("casa-build-names-");
        try
        {
            string older = CreateBuild(root.FullName, "20261201-120000-000-ffffffff");
            string sameTime = CreateBuild(root.FullName, "20261201-120001-000-00000000");
            string last = CreateBuild(root.FullName, "20261201-120001-000-ffffffff");
            string foreign = CreateBuild(root.FullName, "20261201-120000-000-kept");
            string notHexadecimal = CreateBuild(root.FullName, "20261201-120000-000-original");

            EditorScriptReloadCoordinator.DeleteOldBuilds(root.FullName, last, loadedAssemblyPath: null);

            Assert.False(Directory.Exists(older));
            Assert.True(Directory.Exists(sameTime));
            Assert.True(Directory.Exists(last));
            Assert.True(Directory.Exists(foreign));
            Assert.True(Directory.Exists(notHexadecimal));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void ABuild_RemovesTheOneBefore()
    {
        string previousCsproj = GameSettings.ProjectSettings.GameplayCsprojName;
        string previousDll = GameSettings.ProjectSettings.GameplayDllName;
        string previousProjectPath = EngineEnvironment.ProjectPath;
        var project = Directory.CreateTempSubdirectory("casa-build-clean-");
        try
        {
            EditorScriptAssemblyService.Unload();
            File.WriteAllText(Path.Combine(project.FullName, "Game.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup></Project>");
            File.WriteAllText(Path.Combine(project.FullName, "Script.cs"), "public class Script { }");
            EngineEnvironment.ProjectPath = project.FullName;
            GameSettings.ProjectSettings.GameplayCsprojName = "Game.csproj";
            GameSettings.ProjectSettings.GameplayDllName = "Game.dll";

            Assert.True(EditorScriptReloadCoordinator.TryBuildCanonicalDll());
            Assert.True(EditorScriptReloadCoordinator.TryBuildCanonicalDll());

            Assert.Single(Directory.GetDirectories(Path.Combine(project.FullName, ".casaeditor", "script-build")));
        }
        finally
        {
            GameSettings.ProjectSettings.GameplayCsprojName = previousCsproj;
            GameSettings.ProjectSettings.GameplayDllName = previousDll;
            EngineEnvironment.ProjectPath = previousProjectPath;
            try
            {
                project.Delete(recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    [Fact]
    public void AfterABuild_AnAddedRenamedOrRemovedScript_MakesTheScriptsOutOfDate()
    {
        string previousCsproj = GameSettings.ProjectSettings.GameplayCsprojName;
        string previousDll = GameSettings.ProjectSettings.GameplayDllName;
        string previousProjectPath = EngineEnvironment.ProjectPath;
        var project = Directory.CreateTempSubdirectory("casa-source-list-");
        try
        {
            File.WriteAllText(Path.Combine(project.FullName, "Game.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup></Project>");
            string script = Path.Combine(project.FullName, "Script.cs");
            File.WriteAllText(script, "public class Script { }");
            File.WriteAllText(Path.Combine(project.FullName, "Other.cs"), "public class Other { }");
            EngineEnvironment.ProjectPath = project.FullName;
            GameSettings.ProjectSettings.GameplayCsprojName = "Game.csproj";
            GameSettings.ProjectSettings.GameplayDllName = "Game.dll";
            string dll = Path.Combine(project.FullName, "Game.dll");

            BuildAndLoad();
            Assert.False(EditorScriptReloadCoordinator.AreScriptsOutOfDate());

            File.Delete(script);
            Assert.True(EditorScriptReloadCoordinator.AreScriptsOutOfDate());

            BuildAndLoad();
            Assert.False(EditorScriptReloadCoordinator.AreScriptsOutOfDate());

            // A file copied into the project keeps its old date.
            File.WriteAllText(script, "public class Script { }");
            File.SetLastWriteTimeUtc(script, DateTime.UtcNow.AddDays(-30));
            Assert.True(EditorScriptReloadCoordinator.AreScriptsOutOfDate());

            BuildAndLoad();
            File.Move(script, Path.Combine(project.FullName, "Renamed.cs"));
            Assert.True(EditorScriptReloadCoordinator.AreScriptsOutOfDate());

            // The list is in the folder of the editor, never beside the assembly, which a game ships with.
            BuildAndLoad();
            string list = Path.Combine(project.FullName, ".casaeditor", "script-build", "Game.sources.txt");
            Assert.True(File.Exists(list));
            Assert.Empty(Directory.GetFiles(project.FullName, "*.sources.txt"));

            // Another editor on the same project builds, or its list is lost: what this one loaded has not changed.
            Assert.True(EditorScriptReloadCoordinator.TryBuildCanonicalDll());
            Assert.False(EditorScriptReloadCoordinator.AreScriptsOutOfDate());
            File.WriteAllText(list, "another list");
            Assert.False(EditorScriptReloadCoordinator.AreScriptsOutOfDate());
            File.Delete(list);
            Assert.False(EditorScriptReloadCoordinator.AreScriptsOutOfDate());

            // A project opened without list, built by an editor that wrote none.
            EditorScriptAssemblyService.LoadShadowCopy(dll);
            Assert.True(EditorScriptReloadCoordinator.AreScriptsOutOfDate());

            // The list is the one of another build of the assembly, as after a build by an IDE.
            BuildAndLoad();
            File.SetLastWriteTimeUtc(dll, DateTime.UtcNow.AddMinutes(1));
            EditorScriptAssemblyService.LoadShadowCopy(dll);
            Assert.True(EditorScriptReloadCoordinator.AreScriptsOutOfDate());

            void BuildAndLoad()
            {
                Assert.True(EditorScriptReloadCoordinator.TryBuildCanonicalDll());
                EditorScriptAssemblyService.LoadShadowCopy(dll);
            }
        }
        finally
        {
            EditorScriptAssemblyService.Unload();
            GameSettings.ProjectSettings.GameplayCsprojName = previousCsproj;
            GameSettings.ProjectSettings.GameplayDllName = previousDll;
            EngineEnvironment.ProjectPath = previousProjectPath;
            try
            {
                project.Delete(recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    [Theory]
    [InlineData("bin")]
    [InlineData("obj")]
    public void ListSources_LeavesOutTheBuildFoldersOfTheProject_NotThoseAboveIt(string above)
    {
        var root = Directory.CreateTempSubdirectory("casa-sources-");
        try
        {
            string project = Path.Combine(root.FullName, above, "Game");
            foreach (string file in new[] { "Script.cs", "Sub/Other.cs", "bin/Built.cs", "obj/Generated.cs", "Sub/obj/Generated.cs" })
            {
                string path = Path.Combine(project, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, string.Empty);
            }

            var sources = EditorScriptReloadCoordinator.ListSources(Path.Combine(project, "Game.csproj"));

            Assert.Equal(new[] { "Script.cs", Path.Combine("Sub", "Other.cs") }, sources);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void AFailedBuild_LeavesTheScriptsOutOfDate_UntilOneSucceeds()
    {
        string previousCsproj = GameSettings.ProjectSettings.GameplayCsprojName;
        string previousDll = GameSettings.ProjectSettings.GameplayDllName;
        string previousProjectPath = EngineEnvironment.ProjectPath;
        var project = Directory.CreateTempSubdirectory("casa-failed-build-");
        try
        {
            File.WriteAllText(Path.Combine(project.FullName, "Game.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup></Project>");
            string script = Path.Combine(project.FullName, "Script.cs");
            File.WriteAllText(script, "public class Script { }");
            EngineEnvironment.ProjectPath = project.FullName;
            GameSettings.ProjectSettings.GameplayCsprojName = "Game.csproj";
            GameSettings.ProjectSettings.GameplayDllName = "Game.dll";
            Assert.True(EditorScriptReloadCoordinator.TryBuildCanonicalDll());
            EditorScriptAssemblyService.LoadShadowCopy(Path.Combine(project.FullName, "Game.dll"));

            File.WriteAllText(script, "not C#");
            Assert.False(EditorScriptReloadCoordinator.TryBuildCanonicalDll());
            Assert.True(EditorScriptReloadCoordinator.AreScriptsOutOfDate());

            File.WriteAllText(script, "public class Script { public int Value; }");
            Assert.True(EditorScriptReloadCoordinator.TryBuildCanonicalDll());
            EditorScriptAssemblyService.LoadShadowCopy(Path.Combine(project.FullName, "Game.dll"));
            Assert.False(EditorScriptReloadCoordinator.AreScriptsOutOfDate());
        }
        finally
        {
            EditorScriptAssemblyService.Unload();
            GameSettings.ProjectSettings.GameplayCsprojName = previousCsproj;
            GameSettings.ProjectSettings.GameplayDllName = previousDll;
            EngineEnvironment.ProjectPath = previousProjectPath;
            try
            {
                project.Delete(recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static string CreateBuild(string root, string name)
    {
        string folder = Path.Combine(root, name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "Game.dll"), name);
        return folder;
    }
}
