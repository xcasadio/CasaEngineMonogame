using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.Processes;

namespace CasaEngine.EditorServices.Scripting;

/// <summary>
/// Builds the gameplay scripts csproj out of process with `dotnet build`. Every build
/// goes to its own timestamped directory so a loaded dll never blocks the next build,
/// and MSBuild diagnostics are surfaced in the editor logs.
/// </summary>
public static class EditorScriptBuildService
{
    /// <summary>The start of the name of the folder of one build: the date it started. A short identifier follows it.</summary>
    internal const string BuildDirectoryNameFormat = "yyyyMMdd-HHmmss-fff";

    /// <summary>A file of a build folder that exists while its build runs: such a folder is not to be removed.</summary>
    internal const string RunningMarkerName = ".casaeditor-building";

    private const int ReportedOutputLines = 10;
    private const int LastOutputTimeoutMilliseconds = 5000;
    internal const int BuildTimeoutMilliseconds = 180000;

    private static readonly Regex PercentEncodedCharacter = new("%[0-9A-Fa-f]{2}", RegexOptions.Compiled);

    public static ScriptBuildResult Build(
        string csprojPath,
        string outputRootDirectory,
        string? expectedAssemblyFileName = null,
        int timeoutMilliseconds = BuildTimeoutMilliseconds,
        CancellationToken cancellation = default)
        => BuildWithCompiler("dotnet", csprojPath, outputRootDirectory, expectedAssemblyFileName, timeoutMilliseconds, cancellation: cancellation);

    /// <summary>
    /// Builds a module for a published game (ADR-0602): Release, no debug tools, no symbols, every intermediate file under
    /// <paramref name="artifactsDirectory"/>, and only the targets that compile and copy, so that no step placed after the
    /// build writes into the project. The engine path goes as a property: no file is written beside the project.
    /// </summary>
    internal static ScriptBuildResult BuildForPublication(
        string csprojPath,
        string outputRootDirectory,
        string expectedAssemblyFileName,
        string artifactsDirectory,
        string engineDirectory,
        string? engineSourceDirectory = null,
        int timeoutMilliseconds = 600000,
        CancellationToken cancellation = default)
    {
        // The compiler records paths; fixed names keep two publications identical.
        var maps = new List<string>
        {
            MapPath(Path.GetDirectoryName(Path.GetFullPath(csprojPath))!, "game"),
            MapPath(artifactsDirectory, "work"),
        };
        if (engineSourceDirectory != null)
        {
            maps.Add(MapPath(engineSourceDirectory, "engine"));
        }

        var properties = new[]
        {
            "CasaEngineDebugTools=false",
            "DebugType=none",
            "DebugSymbols=false",
            "ContinuousIntegrationBuild=true",
            "CasaEnginePath=" + EscapeProperty(Path.GetFullPath(engineDirectory)),
            "PathMap=" + string.Join("%2C", maps),
        };

        var arguments = $"--artifacts-path \"{EscapeProperty(Path.GetFullPath(artifactsDirectory))}\" --disable-build-servers"
            + " \"-t:Compile;CopyFilesToOutputDirectory\""
            + string.Concat(properties.Select(property => $" \"-p:{property}\""));

        return BuildWithCompiler(
            "dotnet", csprojPath, outputRootDirectory, expectedAssemblyFileName, timeoutMilliseconds, "Release", arguments, cancellation, ownedByPublication: true);
    }

    // Ends with '/': a '\' before the closing quote of an argument would escape it.
    /// <summary>One entry of the <c>PathMap</c> property, escaped for the command line.</summary>
    internal static string MapPath(string directory, string name)
    {
        // The compiler doubles the separators of its map: ',' between two entries, '=' between a folder and its name.
        var folder = (Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)) + Path.DirectorySeparatorChar)
            .Replace(",", ",,").Replace("=", "==");
        return EscapeProperty(folder) + $"=/_/{name}/";
    }

    // On the command line ';' and ',' start another property, and "%xx" stands for a character.
    private static string EscapeProperty(string value)
        => value.Replace("%", "%25").Replace(";", "%3B").Replace(",", "%2C");

    /// <summary><see cref="Build"/> with the executable to start, so that the tests can name one that does not exist.</summary>
    internal static ScriptBuildResult BuildWithCompiler(
        string compiler,
        string csprojPath,
        string outputRootDirectory,
        string? expectedAssemblyFileName = null,
        int timeoutMilliseconds = BuildTimeoutMilliseconds,
        string configuration = "Debug",
        string additionalArguments = "",
        CancellationToken cancellation = default,
        bool ownedByPublication = false,
        Action<Process>? started = null,
        ProcessStarter? starter = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(csprojPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputRootDirectory);

        string fullCsprojPath = Path.GetFullPath(csprojPath);
        string buildDirectory = NewBuildDirectory(outputRootDirectory);

        if (!File.Exists(fullCsprojPath))
        {
            string error = $"Gameplay csproj not found: {fullCsprojPath}";
            Logs.WriteError(error);
            return new ScriptBuildResult { Success = false, BuildDirectory = buildDirectory, Errors = new[] { error } };
        }

        // The folders only: a csproj with such a name, in a plain folder, builds.
        if (PercentEncodedCharacter.IsMatch(Path.GetDirectoryName(fullCsprojPath)!) || PercentEncodedCharacter.IsMatch(buildDirectory))
        {
            string error = $"MSBuild cannot build a project under a folder whose name holds '%' followed by two hexadecimal digits: {fullCsprojPath}";
            Logs.WriteError(error);
            return new ScriptBuildResult { Success = false, BuildDirectory = buildDirectory, Errors = new[] { error } };
        }

        // A publication builds into its own artifacts folder, not into the obj of the project.
        using var turn = ownedByPublication ? null : ProjectBuildTurn.Take(fullCsprojPath, timeoutMilliseconds);
        if (turn == null && !ownedByPublication)
        {
            string error = $"A previous build of this project is still running after {timeoutMilliseconds / 1000}s: {fullCsprojPath}";
            Logs.WriteError(error);
            return new ScriptBuildResult { Success = false, BuildDirectory = buildDirectory, Errors = new[] { error } };
        }

        // Named at the start of the build, which may have waited for its turn.
        buildDirectory = NewBuildDirectory(outputRootDirectory);
        var startedUtc = DateTime.UtcNow;
        Directory.CreateDirectory(buildDirectory);
        // Declared before the marker and the compiler, so disposed after them: it can then delete the folder.
        using var folder = new BuildFolder(buildDirectory);
        // The system deletes it when the build ends, also when the editor is killed.
        using var runningMarker = new FileStream(
            Path.Combine(buildDirectory, RunningMarkerName), FileMode.Create, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        Logs.WriteInfo($"Building gameplay scripts: {fullCsprojPath}");

        // -o becomes an MSBuild property, where "%xx" stands for a character and ';' and ',' start another property.
        string outputProperty = EscapeProperty(buildDirectory);

        var startInfo = new ProcessStartInfo
        {
            FileName = compiler,
            Arguments = $"build \"{fullCsprojPath}\" -c {configuration} -o \"{outputProperty}\" --nologo -v q {additionalArguments}".TrimEnd(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            // dotnet writes UTF-8 when redirected; the default of a program without console is the ANSI code page.
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(fullCsprojPath)!,
        };
        if (ownedByPublication)
        {
            ChildProcess.KeepFromBuildServers(startInfo);
        }

        var output = new ProcessOutput();

        Process compilation;
        try
        {
            // Bounded, and cancellable: Windows may never finish creating a process (ADR-0636).
            compilation = (starter ?? ProcessStarter.Shared).Start(startInfo, cancellation, output.Collect);
        }
        catch (Exception ex) when (ex is Win32Exception or ProcessStartTimeoutException)
        {
            string error = $"dotnet could not be started: {ex.Message}";
            Logs.WriteError(error);
            return new ScriptBuildResult { Success = false, BuildDirectory = buildDirectory, Errors = new[] { error }, CompilerNotStarted = true };
        }

        using var process = compilation;
        turn?.Started(process);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (ownedByPublication)
        {
            // Never an ordinary build: it may start the build servers the other builds of the machine use.
            ChildProcess.Adopt(process);
        }

        // The editor closes: nothing would watch the compiler. That process alone is stopped, never its tree, which may hold a
        // build server that the builds of others use. A publication stops its own, which starts none.
        using var stop = ownedByPublication ? default : cancellation.Register(() => StopCompiler(process));
        started?.Invoke(process);

        var ended = ownedByPublication
            ? ChildProcess.WaitForExit(process, timeoutMilliseconds, cancellation)
            : process.WaitForExit(timeoutMilliseconds);
        cancellation.ThrowIfCancellationRequested();
        if (!ended)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception ex)
            {
                Logs.WriteWarning($"Could not kill the timed-out build process: {ex.Message}");
            }

            string error = $"Gameplay scripts build timed out after {timeoutMilliseconds / 1000}s.";
            Logs.WriteError(error);
            return new ScriptBuildResult { Success = false, BuildDirectory = buildDirectory, Errors = new[] { error } };
        }

        ReadLastOutput(process);
        string received = output.Received;

        var errors = ExtractErrors(received);

        if (process.ExitCode != 0 || errors.Count > 0)
        {
            if (errors.Count == 0)
            {
                errors.Add(DescribeExit(process.ExitCode, output.ErrorsFirst));
            }

            foreach (var error in errors)
            {
                Logs.WriteError($"[Scripts] {error}");
            }

            return new ScriptBuildResult { Success = false, BuildDirectory = buildDirectory, Errors = errors };
        }

        string assemblyFileName = expectedAssemblyFileName
            ?? Path.GetFileNameWithoutExtension(fullCsprojPath) + ".dll";
        string assemblyPath = Path.Combine(buildDirectory, assemblyFileName);

        if (!File.Exists(assemblyPath))
        {
            string error = $"Build succeeded but the expected assembly is missing: {assemblyPath}";
            Logs.WriteError(error);
            return new ScriptBuildResult { Success = false, BuildDirectory = buildDirectory, Errors = new[] { error } };
        }

        if (!ownedByPublication)
        {
            DateAsBuiltFrom(fullCsprojPath, assemblyPath, startedUtc);
        }

        Logs.WriteInfo($"Gameplay scripts built: {assemblyPath}");
        folder.Keep = true;
        return new ScriptBuildResult
        {
            Success = true,
            BuildDirectory = buildDirectory,
            OutputAssemblyPath = assemblyPath,
        };
    }

    private static void StopCompiler(Process process)
    {
        try
        {
            process.Kill();
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            // It has ended by itself.
        }
    }

    private static string NewBuildDirectory(string outputRootDirectory)
        => EditorScratchFolder.NewFolderPath(
            Path.GetFullPath(outputRootDirectory), DateTime.UtcNow.ToString(BuildDirectoryNameFormat, CultureInfo.InvariantCulture) + "-");

    /// <summary>The date at the start of the name of a build folder; false for a folder that was not named here.</summary>
    internal static bool TryReadBuildDate(string folderName, out string date)
    {
        var length = BuildDirectoryNameFormat.Length;
        date = folderName.Length > length ? folderName[..length] : folderName;
        var isNamedHere = folderName.Length == date.Length
            || (folderName.Length == length + 1 + EditorScratchFolder.BuildIdLength && folderName[length] == '-'
                && folderName.AsSpan(length + 1).IndexOfAnyExcept("0123456789abcdef") < 0);
        return isNamedHere && DateTime.TryParseExact(date, BuildDirectoryNameFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    }

    /// <summary>Deletes a build folder; what is in use is left for the cleaning of a later build.</summary>
    internal static void TryDeleteBuild(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // In use: a later build will remove it.
        }
    }

    // Deletes the folder of a build that ends without an assembly to load: failed, cancelled or interrupted by an exception.
    private sealed class BuildFolder(string path) : IDisposable
    {
        public bool Keep { get; set; }

        public void Dispose()
        {
            if (!Keep)
            {
                TryDeleteBuild(path);
            }
        }
    }

    // The editor and MSBuild compare the dates of the sources with those of the assemblies. Dated at the start of the build,
    // an assembly is older than a source saved while the compiler ran, which is then built again.
    private static void DateAsBuiltFrom(string csprojPath, string assemblyPath, DateTime startedUtc)
    {
        try
        {
            File.SetLastWriteTimeUtc(assemblyPath, startedUtc);
            var intermediate = Path.Combine(Path.GetDirectoryName(csprojPath)!, "obj");
            if (!Directory.Exists(intermediate))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(intermediate, Path.GetFileName(assemblyPath), SearchOption.AllDirectories))
            {
                // Only what this build wrote.
                if (File.GetLastWriteTimeUtc(file) > startedUtc)
                {
                    File.SetLastWriteTimeUtc(file, startedUtc);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logs.WriteWarning($"Could not date the built assembly, a change made during the build may be missed: {exception.Message}");
        }
    }

    // A process the build started, as a build server, may keep the output open long after the compiler ended.
    private static void ReadLastOutput(Process process)
    {
        using var timeout = new CancellationTokenSource(LastOutputTimeoutMilliseconds);
        try
        {
            // Unlike WaitForExit(int), this also waits for the end of both outputs.
            process.WaitForExitAsync(timeout.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            process.CancelOutputRead();
            process.CancelErrorRead();
            Logs.WriteWarning($"The build ended but its output was still open after {LastOutputTimeoutMilliseconds / 1000}s: what was received is used.");
        }
    }

    // A failure without error line, as when no installed SDK fits, is only explained by what dotnet wrote.
    private static string DescribeExit(int exitCode, string buildOutput)
    {
        var said = buildOutput.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .Take(ReportedOutputLines);

        return $"dotnet build exited with code {exitCode}. {string.Join(" ", said)}".TrimEnd();
    }

    private static List<string> ExtractErrors(string buildOutput)
    {
        var errors = new List<string>();
        foreach (var rawLine in buildOutput.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.Contains(": error ", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("error ", StringComparison.OrdinalIgnoreCase))
            {
                if (!errors.Contains(line))
                {
                    errors.Add(line);
                }
            }
        }

        return errors;
    }
}
