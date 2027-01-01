using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace CasaEngine.EditorServices.Scripting;

/// <summary>
/// One build of a project at a time, since they share its <c>obj</c> folder. Within this editor a lock does it. A compiler an
/// editor left running, closed since or still open, is named in a file of <c>obj</c> and waited for.
/// </summary>
internal sealed class ProjectBuildTurn : IDisposable
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Turns = new(StringComparer.OrdinalIgnoreCase);

    private readonly SemaphoreSlim _turn;
    private readonly string _runningFile;

    private ProjectBuildTurn(SemaphoreSlim turn, string runningFile)
    {
        _turn = turn;
        _runningFile = runningFile;
    }

    /// <returns>Null when the project is still being built after <paramref name="timeoutMilliseconds"/>.</returns>
    public static ProjectBuildTurn? Take(string csprojPath, int timeoutMilliseconds)
    {
        var waited = Stopwatch.StartNew();
        var turn = Turns.GetOrAdd(csprojPath, _ => new SemaphoreSlim(1, 1));
        if (!turn.Wait(timeoutMilliseconds))
        {
            return null;
        }

        var runningFile = Path.Combine(Path.GetDirectoryName(csprojPath)!, "obj", Path.GetFileName(csprojPath) + ".casaeditor-build");
        if (WaitForTheLeftCompiler(runningFile, (int)Math.Max(0, timeoutMilliseconds - waited.ElapsedMilliseconds)))
        {
            return new ProjectBuildTurn(turn, runningFile);
        }

        turn.Release();
        return null;
    }

    /// <summary>Names the compiler that has just been started, for the editors that cannot see this lock.</summary>
    public void Started(Process compiler)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_runningFile)!);
            File.WriteAllLines(_runningFile, [compiler.Id.ToString(CultureInfo.InvariantCulture), StartTicks(compiler)]);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            // It has already ended, or the folder cannot be written, and then the build fails by itself.
        }
    }

    public void Dispose()
    {
        try
        {
            File.Delete(_runningFile);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // It names a process that has ended: the next build does not wait for it.
        }

        _turn.Release();
    }

    private static string StartTicks(Process process)
        => process.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture);

    private static bool WaitForTheLeftCompiler(string runningFile, int timeoutMilliseconds)
    {
        try
        {
            if (!File.Exists(runningFile))
            {
                return true;
            }

            var lines = File.ReadAllLines(runningFile);
            if (lines.Length < 2 || !int.TryParse(lines[0], NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                return true;
            }

            using var process = Process.GetProcessById(id);
            // The system gives the number of an ended process to another one: its start says whether it is the same.
            return StartTicks(process) != lines[1] || process.WaitForExit(timeoutMilliseconds);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception
            or IOException or UnauthorizedAccessException)
        {
            // It has ended.
            return true;
        }
    }
}
