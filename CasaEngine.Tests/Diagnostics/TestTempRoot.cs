using System.Globalization;
using System.Runtime.CompilerServices;

namespace CasaEngine.Tests.Diagnostics;

/// <summary>
/// One temporary folder per test process: <c>TMP</c> and <c>TEMP</c> are pointed at <c>%TEMP%\casa-test-run\&lt;pid&gt;-&lt;id&gt;</c>
/// when the test assembly is loaded, so <see cref="Path.GetTempPath"/> and every process a test starts write there, and
/// the folder is deleted when the run ends, whatever the tests did. A test that dies with its process leaves its folder:
/// the next run removes the folders of <c>casa-test-run</c> that are more than two days old, and nothing else.
/// </summary>
internal static class TestTempRoot
{
    private const string BaseName = "casa-test-run";
    private static readonly TimeSpan LeftoverAge = TimeSpan.FromDays(2);

    public static string Directory { get; private set; }

    [ModuleInitializer]
    internal static void Redirect()
    {
        string baseDirectory = Path.Combine(Path.GetTempPath(), BaseName);
        Purge(baseDirectory, DateTime.UtcNow - LeftoverAge);

        string id = Guid.NewGuid().ToString("N")[..6];
        Directory = Path.Combine(baseDirectory, Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + "-" + id);
        System.IO.Directory.CreateDirectory(Directory);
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

    internal static void Purge(string baseDirectory, DateTime olderThanUtc)
    {
        var folder = new DirectoryInfo(baseDirectory);
        if (!folder.Exists)
        {
            return;
        }

        foreach (DirectoryInfo leftover in folder.EnumerateDirectories())
        {
            if (leftover.CreationTimeUtc < olderThanUtc)
            {
                TryDeleteTree(leftover);
            }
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
