using CasaEngine.EditorServices.Plugins;
using CasaEngine.EditorServices.Scripting;
using Xunit;

namespace CasaEngine.Tests.Scripting;

// Touches the process-global ElementFactory registration: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
public class EditorScriptAssemblyServiceTests
{
    private static string CreateTempDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "casa-script-service-" + Guid.NewGuid().ToString("N"));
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

    [Fact]
    public void LoadShadowCopy_KeepsTheOriginalFileWritable()
    {
        string directory = CreateTempDirectory();
        try
        {
            string dllPath = ScriptAssemblyCompiler.CompileScriptAssembly(directory, "ShadowScripts", version: 1);

            EditorScriptAssemblyService.LoadShadowCopy(dllPath);
            Assert.True(EditorScriptAssemblyService.IsLoaded);
            Assert.Equal(Path.GetFullPath(dllPath), EditorScriptAssemblyService.LoadedSourcePath);

            // The original dll is not locked: a rebuild can overwrite it while loaded.
            File.Delete(dllPath);
            Assert.False(File.Exists(dllPath));
        }
        finally
        {
            EditorScriptAssemblyService.Unload();
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void LoadShadowCopy_ReplacesThePreviousAssembly()
    {
        string directory1 = CreateTempDirectory();
        string directory2 = CreateTempDirectory();
        try
        {
            string v1Path = ScriptAssemblyCompiler.CompileScriptAssembly(directory1, "ShadowScriptsSwap", version: 1);
            string v2Path = ScriptAssemblyCompiler.CompileScriptAssembly(directory2, "ShadowScriptsSwap", version: 2);

            EditorScriptAssemblyService.LoadShadowCopy(v1Path);
            EditorScriptAssemblyService.LoadShadowCopy(v2Path);

            Assert.True(EditorScriptAssemblyService.IsLoaded);
            Assert.Equal(Path.GetFullPath(v2Path), EditorScriptAssemblyService.LoadedSourcePath);
        }
        finally
        {
            EditorScriptAssemblyService.Unload();
            DeleteDirectory(directory1);
            DeleteDirectory(directory2);
        }
    }

    [Fact]
    public void LoadShadowCopy_DeletesTheCopiesOfAClosedEditor_AndKeepsTheOthers()
    {
        string directory = CreateTempDirectory();
        string root = CreateTempDirectory();
        var openEditor = new EditorScratchFolder(root, Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllText(Path.Combine(openEditor.Path, "Game.dll"), "in use");
            // A closed editor: its marker is there but nobody holds it open.
            string closedEditor = CreateFolder(root, Guid.NewGuid().ToString("N"), ".casaeditor-in-use", "Game.dll");
            string foreign = CreateFolder(root, "notes", "todo.txt");

            EditorScriptAssemblyService.SetCopiesRoot(root);
            EditorScriptAssemblyService.LoadShadowCopy(ScriptAssemblyCompiler.CompileScriptAssembly(directory, "ShadowScriptsClean", version: 1));

            Assert.False(Directory.Exists(closedEditor));
            Assert.True(File.Exists(Path.Combine(openEditor.Path, "Game.dll")));
            Assert.True(Directory.Exists(foreign));
        }
        finally
        {
            EditorScriptAssemblyService.Unload();
            EditorScriptAssemblyService.SetCopiesRoot(null);
            openEditor.Dispose();
            DeleteDirectory(directory);
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void DeleteUnmarkedCopies_DeletesOldScriptCopiesOnly()
    {
        string root = CreateTempDirectory();
        try
        {
            string copy = CreateFolder(root, Guid.NewGuid().ToString("N"), "Game.dll", "Game.pdb", "Game.deps.json");
            string recent = CreateFolder(root, Guid.NewGuid().ToString("N"), "Game.dll");
            string named = CreateFolder(root, "backup", "Game.dll");
            string otherFiles = CreateFolder(root, Guid.NewGuid().ToString("N"), "Game.dll", "readme.txt");
            string withFolder = CreateFolder(root, Guid.NewGuid().ToString("N"), "Game.dll");
            CreateFolder(withFolder, "inner", "Game.dll");
            string marked = CreateFolder(root, Guid.NewGuid().ToString("N"), ".casaeditor-in-use", "Game.dll");
            string locked = CreateFolder(root, Guid.NewGuid().ToString("N"), "Game.dll", "Game.pdb");
            foreach (string folder in new[] { copy, named, otherFiles, withFolder, marked, locked })
            {
                Directory.SetLastWriteTimeUtc(folder, DateTime.UtcNow.AddDays(-8));
            }

            using (File.Open(Path.Combine(locked, "Game.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                EditorScriptAssemblyService.DeleteUnmarkedCopies(root, DateTime.UtcNow.AddDays(-7));
            }

            Assert.False(Directory.Exists(copy));
            Assert.All(new[] { recent, named, otherFiles, withFolder, marked, locked }, folder => Assert.True(Directory.Exists(folder), folder));
            // The assembly is tried first: a copy that is in use keeps all its files.
            Assert.True(File.Exists(Path.Combine(locked, "Game.pdb")));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    private static string CreateFolder(string parent, string name, params string[] files)
    {
        string folder = Path.Combine(parent, name);
        Directory.CreateDirectory(folder);
        foreach (string file in files)
        {
            File.WriteAllText(Path.Combine(folder, file), file);
        }

        return folder;
    }

    [Fact]
    public void Unload_WithoutLoad_IsIdempotent()
    {
        Assert.True(EditorScriptAssemblyService.Unload());
        Assert.False(EditorScriptAssemblyService.IsLoaded);
    }
}
