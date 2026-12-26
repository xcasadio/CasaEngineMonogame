using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using Microsoft.Xna.Framework;

namespace CasaEngine.Remote;

/// <summary>What <c>debug.report</c> reads beyond the debug tools, from the editor or a running game.</summary>
internal interface IRemoteReportSource : IDebugRemoteHost
{
    /// <summary>The game reported on; null while there is none.</summary>
    CasaEngineGame? Game { get; }

    /// <summary>
    /// Writes the picture of the game to <paramref name="file"/> after its next draw. The returned poll gives null while the
    /// picture is pending, then an empty text, or why there is none.
    /// </summary>
    Func<string?> RequestPicture(string file);

    RemoteLogPage ReadLogs(int maxEntries);
}

/// <summary>
/// <c>debug.report</c>: the picture, the state, the tool values, the errors and the end of the log of one frame of a game,
/// in the answer and in a folder of its own.
/// </summary>
internal static class RemoteReportCommands
{
    public const string PictureKind = "report";
    public const int LogLines = 100;

    /// <summary>Under the size of one message (<see cref="RemoteMessages.MaxMessageBytes"/>), envelope included.</summary>
    public const int MaxReportBytes = 900 * 1024;

    private const int MaxValueLength = 4000;
    private const double ReportTimeoutSeconds = 30;

    /// <param name="folder">Where each report gets its own folder; a client never names it.</param>
    public static void Register(RemoteCommandRegistry registry, IRemoteReportSource source, Func<string> folder)
        => registry.Register(new RemoteCommand(
            "debug.report",
            "Reports one frame of the game: its picture, number, world, view cameras, pause, the value of every debug tool, the errors and the last log lines. Writes report.json and image.png to a new folder and returns the report. The picture and the log leave the machine with the model's requests.",
            null,
            readOnly: true,
            destructive: false,
            call => Report(call, source, folder()),
            refusesUnknownArguments: true));

    private static void Report(RemoteCall call, IRemoteReportSource source, string parent)
    {
        if (source.Game == null || source.DebugTools == null)
        {
            throw new RemoteRefusedException(RemoteErrorReasons.Failed, "The game is not initialized.");
        }

        string folder = NewFolder(parent, DateTime.Now);
        string image = Path.Combine(folder, "image.png");
        Func<string?> picture = source.RequestPicture(image);
        // Polled at the start of the next update, before anything is simulated: what it reads is what was drawn.
        call.Defer(
            deferred =>
            {
                string? error = picture();
                if (error == null)
                {
                    return false;
                }

                deferred.Succeed(Write(source, folder, error.Length == 0 ? image : null, error));
                return true;
            },
            ReportTimeoutSeconds,
            () =>
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, recursive: true);
                }
            });
    }

    private static string NewFolder(string parent, DateTime time)
    {
        string stem = Path.Combine(parent, $"report-{time:yyyyMMdd-HHmmss}");
        string folder = stem;
        for (int copy = 2; Directory.Exists(folder); copy++)
        {
            folder = $"{stem}-{copy}";
        }

        Directory.CreateDirectory(folder);
        return folder;
    }

    private static Dictionary<string, object?> Write(IRemoteReportSource source, string folder, string? image, string pictureError)
    {
        CasaEngineGame game = source.Game!;
        DebugToolRegistry tools = source.DebugTools;
        var values = new Dictionary<string, object?>();
        var unavailable = new Dictionary<string, string>();
        foreach (DebugTool tool in tools.Tools)
        {
            if (tool.Kind == DebugToolKind.Action)
            {
                continue;
            }

            if (tools.UnavailableReason(tool) is { } reason)
            {
                unavailable[tool.Id] = reason;
                continue;
            }

            object? value = RemoteDebugCommands.Value(tools, tool);
            values[tool.Id] = value is string text && text.Length > MaxValueLength ? text[..MaxValueLength] + "…" : value;
        }

        var world = game.GameManager?.CurrentWorld;
        List<RemoteLogLine> log = source.ReadLogs(LogLines).Entries.ToList();
        var report = new Dictionary<string, object?>
        {
            ["frame"] = game.GameManager?.LastFrameTime.FrameIndex ?? 0,
            ["paused"] = game.SimulationClock.IsPaused,
            ["speed"] = game.SimulationClock.Speed,
            ["world"] = world == null ? null : new { name = world.Name, entities = world.Entities.Count },
            ["views"] = Views(game),
            ["tools"] = values,
            ["unavailable"] = unavailable,
            ["errors"] = new
            {
                count = values.GetValueOrDefault("errors.count"),
                last = values.GetValueOrDefault("errors.last"),
            },
            ["log"] = log,
            ["log_truncated"] = false,
            ["report_file"] = Path.Combine(folder, "report.json"),
            ["kind"] = PictureKind,
        };
        if (image != null)
        {
            report["file"] = image;
        }
        else
        {
            report["picture_error"] = pictureError;
        }

        byte[] json = JsonSerializer.SerializeToUtf8Bytes(report, RemoteProtocol.JsonOptions);
        while (json.Length > MaxReportBytes && log.Count > 0)
        {
            // The oldest lines first: the latest ones say what just happened.
            log.RemoveRange(0, (log.Count + 1) / 2);
            report["log_truncated"] = true;
            json = JsonSerializer.SerializeToUtf8Bytes(report, RemoteProtocol.JsonOptions);
        }

        File.WriteAllBytes(Path.Combine(folder, "report.json"), json);
        return report;
    }

    private static List<object> Views(CasaEngineGame game)
    {
        var described = new List<object>();
        if (game.GameManager == null)
        {
            return described;
        }

        foreach (var view in game.GameManager.GameViews)
        {
            if (view.Camera is not { } camera)
            {
                described.Add(new { name = view.Name, camera = (string?)null });
                continue;
            }

            Matrix placement = Matrix.Invert(camera.ViewMatrix);
            described.Add(new
            {
                name = view.Name,
                camera = camera.Owner?.Name,
                position = new[] { placement.Translation.X, placement.Translation.Y, placement.Translation.Z },
                forward = new[] { placement.Forward.X, placement.Forward.Y, placement.Forward.Z },
            });
        }

        return described;
    }
}
