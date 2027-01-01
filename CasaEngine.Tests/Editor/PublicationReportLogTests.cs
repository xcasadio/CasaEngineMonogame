using CasaEngine.Core.Logging;
using CasaEngine.Editor;
using CasaEngine.EditorServices.Publishing;
using CasaEngine.Tests.EditorServices.Publishing;
using Xunit;

namespace CasaEngine.Tests.Editor;

public sealed class PublicationReportLogTests
{
    // The command prints these files; the editor must not keep them for the Debug level.
    [Fact]
    public void AFilePublishedOutsideTheCatalogueIsLoggedAtTheInfoLevel()
    {
        using var project = new PublishProject();
        project.Write("Screens/menu.xaml");
        var report = new GamePublishReport("out", PublishPlan.Create(project.ProjectFile), []);
        var logger = new InfoLogger();
        var verbosity = Logs.Verbosity;
        Logs.Verbosity = LogVerbosity.Info;
        Logs.AddLogger(logger);
        try
        {
            GameEditor.LogPublicationReport(report);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            Logs.Verbosity = verbosity;
        }

        Assert.Contains(logger.Lines, line => line.Contains("Screens/menu.xaml", StringComparison.Ordinal));
    }

    private sealed class InfoLogger : ILogger
    {
        public List<string> Lines { get; } = [];

        public void Close()
        {
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg) => Lines.Add(msg);

        public void WriteWarning(string msg)
        {
        }

        public void WriteError(string msg)
        {
        }
    }
}
