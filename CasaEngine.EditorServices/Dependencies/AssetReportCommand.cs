using CasaEngine.EditorServices.Publishing;

namespace CasaEngine.EditorServices.Dependencies;

/// <summary><c>casa-publish report</c>.</summary>
public static class AssetReportCommand
{
    /// <returns>0, or 1 when a catalogued file is missing or the project cannot be read.</returns>
    public static int Run(
        string projectFile, TextWriter output, TextWriter error, Func<string, string, IReadOnlyList<string>>? effectSources = null)
    {
        try
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(projectFile))!;
            var report = AssetReport.Create(
                projectFile, effectSources: effectSources == null ? null : source => effectSources(folder, source));
            foreach (var line in report.Lines())
            {
                output.WriteLine(line);
            }

            if (!report.HasMissingFiles)
            {
                return 0;
            }

            error.WriteLine($"The catalogue names {report.Missing.Count} file(s) that do not exist.");
            return 1;
        }
        catch (Exception exception) when (exception is PublishException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"No report: {exception.Message}");
            return 1;
        }
    }
}
