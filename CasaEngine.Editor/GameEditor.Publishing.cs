using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Publishing;
using CasaEngine.Shaders;

namespace CasaEngine.Editor;

/// <summary><c>File &gt; Publish Game…</c>: the publication of <c>casa-publish</c>, run away from the UI thread (ADR-0602).</summary>
public partial class GameEditor
{
    private const string PublishTitle = "Publish Game";
    private const int PublishedGameRunSeconds = 10;

    private BackgroundPublication _publication;

    private BackgroundPublication Publication => _publication ??= new BackgroundPublication(
        (request, progress, cancellation) => new GamePublisher(source => CompilePublishedEffect(source, cancellation))
            .Publish(request, progress, cancellation));

    private void RequestPublishGame()
    {
        // While one runs, the same entry is how it is stopped.
        if (_publication?.IsRunning == true)
        {
            _messageBoxes.Show(PublishTitle, "A publication is running.", ["Cancel Publication", "Continue"], 1, 1, index =>
            {
                if (index == 0)
                {
                    _publication.Cancel();
                }
            });
            return;
        }

        if (!TryCheckPublication(out var engineFolder))
        {
            return;
        }

        using var dialog = new FolderBrowserDialog
        {
            Description = "Choose the folder of the published game: empty, or a previous publication",
            UseDescriptionForTitle = true,
        };
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            StartPublication(dialog.SelectedPath, engineFolder);
        }
    }

    private bool TryCheckPublication(out string engineFolder)
    {
        engineFolder = LauncherPublisher.FindEngineFolder(AppContext.BaseDirectory);
        var refusal = string.IsNullOrEmpty(EditorProjectSession.CurrentProjectFilePath)
            ? "Open a project first."
            : Publication.Refusal(GetModifiedDocumentTitles(), _playModeService?.IsPlaySessionActive == true)
              ?? (engineFolder == null ? "Publishing needs the sources of the engine above the editor." : null);
        if (refusal == null)
        {
            return true;
        }

        Logs.WriteWarning($"Game not published: {refusal}");
        _messageBoxes.ShowMessage(PublishTitle, refusal);
        return false;
    }

    private void StartPublication(string outputFolder, string engineFolder)
    {
        Logs.WriteInfo($"Publishing the game into '{outputFolder}'...");
        Publication.Start(new GamePublishRequest(
            EditorProjectSession.CurrentProjectFilePath, outputFolder, engineFolder, PublishedGameRunSeconds));
    }

    /// <summary>Shows what the running publication does; a test of one reference when none was asked.</summary>
    private void UpdatePublication()
    {
        if (_publication == null)
        {
            return;
        }

        while (_publication.TryTakeMessage(out var message))
        {
            Logs.WriteInfo($"[Publish] {message}");
        }

        if (!_publication.TryTakeResult(out var report, out var error))
        {
            return;
        }

        if (report == null)
        {
            Logs.WriteError($"[Publish] Publication failed: {error}");
            _messageBoxes.ShowMessage(PublishTitle, $"Publication failed.\n\n{error}");
        }
        else
        {
            LogPublicationReport(report);

            foreach (var line in report.Assets?.Lines() ?? [])
            {
                Logs.WriteInfo($"[Publish] {line}");
            }

            Logs.WriteInfo($"[Publish] Published in {report.OutputFolder}");
            var folder = report.OutputFolder;
            _messageBoxes.Show(PublishTitle, report.Summary(), ["Open Folder", "Close"], 0, 1, index =>
            {
                if (index == 0 && Directory.Exists(folder))
                {
                    using var explorer = Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
                }
            });
        }

        OnPublicationEnded(report != null);
    }

    internal static void LogPublicationReport(GamePublishReport report)
    {
        foreach (var warning in report.Warnings)
        {
            Logs.WriteWarning($"[Publish] {warning}");
        }

        foreach (var file in report.Plan.Unlisted)
        {
            Logs.WriteInfo($"[Publish] Published but not in the catalogue: {file}");
        }
    }

    private bool _automationPublicationStarted;
    private TimeSpan? _automationPublicationEndedAt;
    private bool _automationPublicationEnded;

    private void OnPublicationEnded(bool succeeded)
    {
        if (_automationOptions.PublishGameFolder == null)
        {
            return;
        }

        _automationPublicationEnded = true;
        if (!succeeded)
        {
            ReportAutomationFailure("[Automation] The publication failed.");
        }
    }

    // --publish-game <folder> (ADR-0602): publishes the opened project, then captures and leaves.
    private void ProcessAutomationPublication(TimeSpan totalGameTime)
    {
        if (!_automationPublicationStarted)
        {
            _automationPublicationStarted = true;
            if (TryCheckPublication(out var engineFolder))
            {
                StartPublication(Path.GetFullPath(_automationOptions.PublishGameFolder), engineFolder);
            }
            else
            {
                OnPublicationEnded(succeeded: false);
            }

            return;
        }

        // The publication has its own limits: the one of the run starts again when it ends.
        _automationStartedAt = totalGameTime;
        if (!_automationPublicationEnded)
        {
            return;
        }

        _automationPublicationEndedAt ??= totalGameTime;
        if (totalGameTime - _automationPublicationEndedAt.Value < TimeSpan.FromSeconds(Math.Max(1, _automationOptions.CaptureDelaySeconds)))
        {
            return;
        }

        CaptureAutomationScreenshot("published");
        CaptureAutomationDiagnostics();
        _automationDiagnosticsCaptured = true;
        if (_automationOptions.ExitAfterCapture)
        {
            ExitAutomation();
        }
    }

    private static CompiledEffect CompilePublishedEffect(string source, CancellationToken cancellation)
    {
        try
        {
            var compiled = ShaderCompiler.Compile(source, string.Empty, TargetPlatform.DesktopGL, cancellation: cancellation);
            return new CompiledEffect(compiled.ByteCode, compiled.Logs);
        }
        catch (InvalidOperationException exception)
        {
            return new CompiledEffect(null, exception.Message);
        }
    }
}
