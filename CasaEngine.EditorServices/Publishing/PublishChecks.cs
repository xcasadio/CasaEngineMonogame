using Newtonsoft.Json;
using System.ComponentModel;
using System.Diagnostics;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Processes;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>What a publication must pass before it takes its place (ADR-0602).</summary>
internal static class PublishChecks
{
    /// <summary>The types of the debug tools, one by line, in the sources of the engine. Shared with publish-launcher.sh.</summary>
    private static readonly string ToolTypesFile = Path.Combine("Tools", "debug-tool-types.txt");

    private static readonly string[] RemoteAccessLibraries = ["CasaEngine.Remote.dll", "CasaEngine.Editor.Remote.Protocol.dll"];

    // What an editor open on the project keeps writing, and that no publication reads.
    private static readonly string[] EditorStateFolders = [".casaeditor", ".vs"];

    public static void ThrowIfDebugTools(string publication, string engineFolder)
    {
        var library = RemoteAccessLibraries.FirstOrDefault(name => File.Exists(Path.Combine(publication, name)));
        if (library != null)
        {
            throw new PublishException($"The publication holds the remote access: {library}");
        }

        var listFile = Path.Combine(engineFolder, ToolTypesFile);
        var engine = Path.Combine(publication, "CasaEngine.dll");
        if (!File.Exists(listFile) || !File.Exists(engine))
        {
            throw new PublishException($"The debug tools cannot be checked: '{(File.Exists(listFile) ? engine : listFile)}' is missing.");
        }

        var names = File.ReadAllLines(listFile).Select(line => line.Trim()).Where(line => line.Length > 0).ToHashSet(StringComparer.Ordinal);
        using var stream = File.OpenRead(engine);
        using var reader = new PEReader(stream);
        var metadata = reader.GetMetadataReader();
        var found = metadata.TypeDefinitions
            .Select(handle => metadata.GetString(metadata.GetTypeDefinition(handle).Name))
            .Where(names.Contains)
            .Order(StringComparer.Ordinal)
            .ToList();
        if (found.Count > 0)
        {
            throw new PublishException($"The published engine still holds the debug tools: {string.Join(", ", found)}");
        }
    }

    public static void ThrowIfCatalogueFileMissing(string gameFolder)
    {
        var catalogue = Path.Combine(gameFolder, PublishPlan.CatalogueFileName);
        if (!File.Exists(catalogue))
        {
            return;
        }

        var missing = (JsonHelper.ParseObject(File.ReadAllText(catalogue))["asset_infos"] as JArray ?? [])
            .Where(entry => (string?)entry["file_name"] is { Length: > 0 } file
                            && !File.Exists(Path.Combine(gameFolder, file.Replace('\\', '/'))))
            .Select(entry => $"  {(string?)entry["name"] ?? (string?)entry["id"]} ({(string?)entry["id"]}): {(string?)entry["file_name"]}")
            .ToList();
        if (missing.Count > 0)
        {
            throw new PublishException(
                $"The catalogue names {missing.Count} file(s) that do not exist:{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
        }
    }

    public static void ThrowIfScreenBoundToAbsolutePath(string gameFolder)
    {
        foreach (var screen in Directory.EnumerateFiles(gameFolder, "*.uiscreen", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string? source;
            try
            {
                source = (string?)JsonHelper.ParseObject(File.ReadAllText(screen))["source_xaml_file"];
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException)
            {
                throw new PublishException(
                    $"The screen '{Path.GetRelativePath(gameFolder, screen)}' cannot be read: {exception.Message}", exception);
            }
            if (!string.IsNullOrWhiteSpace(source) && Path.IsPathRooted(source))
            {
                throw new PublishException(
                    $"The screen '{Path.GetRelativePath(gameFolder, screen)}' names its XAML file by an absolute path, '{source}': it would load on this machine only.");
            }
        }
    }

    /// <summary>The size and the hash of every file of <paramref name="folders"/>, by path.</summary>
    public static IReadOnlyDictionary<string, string> Snapshot(IEnumerable<string> folders)
    {
        var files = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var folder in folders.Where(Directory.Exists))
        {
            Add(new DirectoryInfo(folder));
        }

        return files;

        void Add(DirectoryInfo directory)
        {
            foreach (var file in directory.EnumerateFiles())
            {
                using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                files[file.FullName] = $"{stream.Length} {Convert.ToHexString(SHA256.HashData(stream))}";
            }

            foreach (var child in directory.EnumerateDirectories())
            {
                if (!child.Attributes.HasFlag(FileAttributes.ReparsePoint)
                    && !EditorStateFolders.Contains(child.Name, StringComparer.OrdinalIgnoreCase))
                {
                    Add(child);
                }
            }
        }
    }

    public static void ThrowIfChanged(IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> after)
    {
        var changed = before.Keys.Union(after.Keys, StringComparer.OrdinalIgnoreCase)
            .Where(file => before.GetValueOrDefault(file) != after.GetValueOrDefault(file))
            .Take(10)
            .ToList();
        if (changed.Count > 0)
        {
            throw new PublishException(
                $"Files of the project changed during the publication:{Environment.NewLine}  {string.Join($"{Environment.NewLine}  ", changed)}");
        }
    }

    /// <summary>
    /// Starts the published game for <paramref name="seconds"/> and fails when it stops in error or logs an error. Only the
    /// process started here is stopped.
    /// </summary>
    /// <param name="startGame">Returns the exit code of the game, or null when it was still running and was stopped.</param>
    public static void ThrowIfTheGameFails(
        string executable, int seconds, string logFile, Func<string, int, string, int?> startGame)
    {
        var exitCode = startGame(executable, seconds, logFile);
        var errors = ReadLog(logFile).Where(line => line.Contains("[Error]", StringComparison.Ordinal)).Take(20).ToList();
        var details = errors.Count > 0 ? Environment.NewLine + string.Join(Environment.NewLine, errors) : string.Empty;
        if (exitCode is { } code && code != 0)
        {
            throw new PublishException($"The published game stopped with exit code {code}.{details}");
        }

        if (errors.Count > 0)
        {
            throw new PublishException($"The published game logged errors:{details}");
        }

        if (!File.Exists(logFile))
        {
            throw new PublishException("The published game wrote no log: it did not start.");
        }
    }

    public static int? StartGame(string executable, int seconds, string logFile, CancellationToken cancellation = default)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(logFile)!,
        };
        startInfo.Environment["CASAENGINE_LOG_FILE"] = logFile;
        startInfo.Environment["CASAENGINE_NO_ERROR_DIALOG"] = "1";

        Process started;
        try
        {
            // The game is a program Windows has never seen: the start most likely to stay stuck.
            started = ProcessStarter.Shared.Start(startInfo, cancellation);
        }
        catch (Exception exception) when (exception is Win32Exception or ProcessStartTimeoutException)
        {
            throw new PublishException(
                $"The published game '{Path.GetFileName(executable)}' does not start: {exception.Message}", exception);
        }

        using var process = started;
        if (ChildProcess.WaitForExit(process, seconds * 1000, cancellation))
        {
            return process.ExitCode;
        }

        ChildProcess.Kill(process);
        process.WaitForExit(ProcessStarter.StopTimeout);
        return null;
    }

    // The game may still be closing the file.
    private static string[] ReadLog(string logFile)
    {
        if (!File.Exists(logFile))
        {
            return [];
        }

        using var stream = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n');
    }
}
