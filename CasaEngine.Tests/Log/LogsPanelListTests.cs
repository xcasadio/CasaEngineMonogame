using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Log;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Log;

/// <summary>What the Logs panel shows: the chosen level and the worse ones, without moving a list the author scrolled up.</summary>
public class LogsPanelListTests
{
    private static (LogsPanel Panel, LoggerEditor Logger, MGDesktop Desktop, MGListBox<LogEntry> List) Open()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 200);
        desktop.Windows.Add(window);

        var logger = new LoggerEditor();
        var panel = new LogsPanel(window, logger);
        window.SetContent(panel.CreateContent());
        var field = typeof(LogsPanel).GetField("_listBox", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (panel, logger, desktop, (MGListBox<LogEntry>)field.GetValue(panel)!);
    }

    [Fact]
    public void TheWarningFilter_KeepsTheErrors()
    {
        var (panel, logger, _, _) = Open();
        logger.WriteInfo("info");
        logger.WriteWarning("warning");
        logger.WriteError("error");

        Assert.True(panel.TrySetFilter("Warning"));

        // The list is virtualized: what it shows is read from the collection it is bound to.
        var shown = typeof(LogsPanel).GetField("_visibleEntries", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var entries = (IEnumerable<LogEntry>)shown.GetValue(panel)!;
        Assert.Equal(["warning", "error"], entries.Select(entry => entry.Message));
    }

    [Fact]
    public void ANewEntry_ScrollsDownOnlyAListAlreadyAtTheBottom()
    {
        var (_, logger, desktop, list) = Open();
        for (int i = 0; i < 100; i++)
        {
            logger.WriteInfo($"line {i}");
        }

        desktop.Update();
        desktop.Update();
        var viewer = list.ScrollViewer;
        Assert.True(viewer.MaxVerticalOffset > 0);
        Assert.Equal(viewer.MaxVerticalOffset, viewer.VerticalOffset, 32f);

        float before = viewer.VerticalOffset;
        for (int i = 0; i < 5; i++)
        {
            logger.WriteInfo($"followed {i}");
        }

        desktop.Update();
        desktop.Update();
        Assert.True(viewer.VerticalOffset > before);
        Assert.Equal(viewer.MaxVerticalOffset, viewer.VerticalOffset, 32f);

        viewer.VerticalOffset = 0;
        logger.WriteInfo("not followed");
        desktop.Update();
        desktop.Update();
        Assert.Equal(0f, viewer.VerticalOffset);
    }
}
