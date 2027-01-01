using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace CasaEngine.Tests.Diagnostics;

/// <summary>
/// One temporary folder per test process: <c>TMP</c> and <c>TEMP</c> are pointed at <c>%TEMP%\casa-test-run\&lt;pid&gt;-&lt;id&gt;</c>
/// when the test assembly is loaded, so <see cref="Path.GetTempPath"/> and every process a test starts write there, and
/// the folder is deleted when the run ends, whatever the tests did. A test that dies with its process leaves its folder:
/// a later run removes it once it is more than two days old and no process holds its identifier. The purge touches only the
/// folders named as a run names its own, and nothing at all when <c>casa-test-run</c> is a link.
/// </summary>
internal static class TestTempRoot
{
    private const string BaseName = "casa-test-run";
    private static readonly TimeSpan LeftoverAge = TimeSpan.FromDays(2);

    // "<pid>-<6 hex digits>", the names Create gives: any other folder is not ours to delete.
    private static readonly Regex RunFolderName = new(@"\A([0-9]{1,10})-[0-9a-f]{6}\z", RegexOptions.CultureInvariant);

    public static string Directory { get; private set; }

    /// <summary>Why the leftovers of earlier runs were not purged, or null. The test framework reports it.</summary>
    public static string PurgeWarning { get; private set; }

    [ModuleInitializer]
    internal static void Redirect()
    {
        string baseDirectory = Path.Combine(Path.GetTempPath(), BaseName);
        // Housekeeping only: the run goes on whatever the purge says.
        PurgeWarning = Purge(baseDirectory, DateTime.UtcNow - LeftoverAge);
        Directory = Create(baseDirectory);
        Environment.SetEnvironmentVariable("TMP", Directory);
        Environment.SetEnvironmentVariable("TEMP", Directory);

        // A build server started by a test would outlive the run and keep writing into a folder that is then deleted.
        Environment.SetEnvironmentVariable("MSBUILDDISABLENODEREUSE", "1");
        Environment.SetEnvironmentVariable("DOTNET_CLI_USE_MSBUILD_SERVER", "0");
        Environment.SetEnvironmentVariable("UseSharedCompilation", "false");

        // Also covers a run that never executes a test (discovery): the test framework deletes the folder of a real run.
        AppDomain.CurrentDomain.ProcessExit += static (_, _) => Delete();
    }

    /// <summary>Deletes the folder of this process. A file still open stays, and a later run removes it.</summary>
    public static void Delete()
    {
        if (Directory != null)
        {
            TryDeleteTree(new DirectoryInfo(Directory));
        }
    }

    /// <exception cref="InvalidOperationException">The folder could not be created.</exception>
    internal static string Create(string baseDirectory)
    {
        string id = Guid.NewGuid().ToString("N")[..6];
        string directory = Path.Combine(baseDirectory, Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + "-" + id);
        try
        {
            System.IO.Directory.CreateDirectory(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException($"The temporary folder of the test run could not be created: '{directory}'. {exception.Message}", exception);
        }

        return directory;
    }

    /// <returns>Null, or why the leftovers could not be purged.</returns>
    internal static string Purge(string baseDirectory, DateTime olderThanUtc)
    {
        try
        {
            var folder = new DirectoryInfo(baseDirectory);
            if (!folder.Exists)
            {
                return null;
            }

            // Behind a link are folders that no run of the tests put there.
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                return $"The leftovers of earlier test runs are not purged: '{baseDirectory}' is a link.";
            }

            foreach (DirectoryInfo leftover in folder.EnumerateDirectories())
            {
                Match name = RunFolderName.Match(leftover.Name);
                if (name.Success && leftover.CreationTimeUtc < olderThanUtc && !MayStillRun(name.Groups[1].Value))
                {
                    TryDeleteTree(leftover);
                }
            }

            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"The leftovers of earlier test runs could not be purged in '{baseDirectory}': {exception.Message}";
        }
    }

    // In doubt, true: the identifier may since have been given to another process, whose folder then waits for a later run.
    private static bool MayStillRun(string processId)
    {
        if (!int.TryParse(processId, NumberStyles.None, CultureInfo.InvariantCulture, out int id))
        {
            return true;
        }

        try
        {
            using Process process = Process.GetProcessById(id);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    // Not Directory.Delete(recursive): that one stops at the first file it cannot delete. A link is removed, never followed.
    private static void TryDeleteTree(DirectoryInfo directory)
    {
        try
        {
            if ((directory.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                foreach (FileSystemInfo entry in directory.EnumerateFileSystemInfos())
                {
                    if (entry is DirectoryInfo child)
                    {
                        TryDeleteTree(child);
                    }
                    else
                    {
                        TryDelete(entry);
                    }
                }
            }

            TryDelete(directory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void TryDelete(FileSystemInfo entry)
    {
        try
        {
            if ((entry.Attributes & FileAttributes.ReadOnly) != 0)
            {
                entry.Attributes &= ~FileAttributes.ReadOnly;
            }

            entry.Delete();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Held open or protected: left for the purge of a later run.
        }
    }
}
