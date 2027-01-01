using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Processes;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>
/// Publishes <c>CasaEngine.Launcher</c> with the name and the icon of a game: Release, self-contained for Windows 64 bits,
/// without the debug tools (ADR-0485, ADR-0602).
/// </summary>
public static class LauncherPublisher
{
    private const int TimeoutMilliseconds = 900000;

    private static readonly string LauncherProject = Path.Combine("CasaEngine.Launcher", "CasaEngine.Launcher.csproj");

    /// <summary>The first folder from <paramref name="start"/> upwards that holds the sources of the engine, or null.</summary>
    public static string? FindEngineFolder(string start)
    {
        for (var folder = new DirectoryInfo(Path.GetFullPath(start)); folder != null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, LauncherProject)))
            {
                return folder.FullName;
            }
        }

        return null;
    }

    public static void Publish(LauncherPublication publication)
    {
        ArgumentNullException.ThrowIfNull(publication);
        var project = Path.Combine(publication.EngineFolder, LauncherProject);
        if (!File.Exists(project))
        {
            throw new PublishException($"'{publication.EngineFolder}' does not hold the sources of the engine ({LauncherProject}).");
        }

        // The compiler records paths; fixed names keep two publications identical.
        var maps = EditorScriptBuildService.MapPath(publication.EngineFolder, "engine") + "%2C"
            + EditorScriptBuildService.MapPath(publication.WorkFolder, "work");
        var arguments = new List<string>
        {
            "publish", project, "-c", "Release", "-r", "win-x64", "--self-contained", "true",
            "--artifacts-path", Escape(publication.WorkFolder), "-o", Escape(publication.OutputFolder),
            "--disable-build-servers", "--nologo", "-v", "q",
            "-p:CasaEngineDebugTools=false",
            "-p:DebugType=none",
            "-p:DebugSymbols=false",
            "-p:ContinuousIntegrationBuild=true",
            "-p:PathMap=" + maps,
            "-p:CasaEngineGameName=" + Escape(publication.GameName),
        };
        if (publication.IconPath != null)
        {
            arguments.Add("-p:CasaEngineGameIcon=" + Escape(publication.IconPath));
        }

        Run(arguments, publication.EngineFolder, publication.Cancellation);

        var executable = Path.Combine(publication.OutputFolder, publication.GameName + ".exe");
        if (!File.Exists(executable))
        {
            throw new PublishException($"The publication of the launcher did not produce {publication.GameName}.exe.");
        }
    }

    // On the command line ';' and ',' start another property, and "%xx" stands for a character.
    private static string Escape(string value) => value.Replace("%", "%25").Replace(";", "%3B").Replace(",", "%2C");

    internal static void Run(List<string> arguments, string workingDirectory, CancellationToken cancellation)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory,
        };
        arguments.ForEach(startInfo.ArgumentList.Add);
        ChildProcess.KeepFromBuildServers(startInfo);

        var output = new StringBuilder();
        Process started;
        try
        {
            started = ProcessStarter.Shared.Start(startInfo, cancellation, prepared =>
            {
                prepared.OutputDataReceived += (_, e) => { if (e.Data != null) { lock (output) { output.AppendLine(e.Data); } } };
                prepared.ErrorDataReceived += (_, e) => { if (e.Data != null) { lock (output) { output.AppendLine(e.Data); } } };
            });
        }
        catch (Win32Exception exception)
        {
            throw new PublishException($"dotnet could not be started: the .NET SDK is needed to publish. {exception.Message}", exception);
        }
        catch (ProcessStartTimeoutException exception)
        {
            throw new PublishException(exception.Message, exception);
        }

        using var process = started;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!ChildProcess.WaitForExit(process, TimeoutMilliseconds, cancellation))
        {
            ChildProcess.Kill(process);
            throw new PublishException($"The publication of the launcher took more than {TimeoutMilliseconds / 1000}s.");
        }

        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            var lines = output.ToString().Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
            var errors = lines.Where(line => line.Contains("error ", StringComparison.OrdinalIgnoreCase)).Distinct().ToList();
            throw new PublishException(
                $"The launcher does not publish:{Environment.NewLine}{string.Join(Environment.NewLine, (errors.Count > 0 ? errors : lines).Take(20))}");
        }
    }
}
