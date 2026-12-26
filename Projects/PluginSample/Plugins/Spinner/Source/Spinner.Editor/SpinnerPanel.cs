using CasaEngine.Editor.Extensibility;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;

namespace Spinner.Editor;

/// <summary>Counts the spinners of the open world, and reverses them all.</summary>
public sealed class SpinnerPanel : MGStackPanel, IDisposable
{
    private static readonly TimeSpan RefreshPeriod = TimeSpan.FromSeconds(0.5);

    private readonly IEditorSession _session;
    private readonly SpinnerTools _tools;
    private readonly MGTextBlock _summary;
    private TimeSpan _nextRefresh;

    public SpinnerPanel(MGWindow window, IEditorSession session, SpinnerTools tools)
        : base(window, Orientation.Vertical)
    {
        _session = session;
        _tools = tools;
        _summary = new MGTextBlock(window, string.Empty);
        TryAddChild(_summary);

        var reverse = new MGButton(window, _ =>
        {
            _tools.ReverseAll();
            Refresh();
        });
        reverse.SetContent(new MGTextBlock(window, "Reverse all"));
        TryAddChild(reverse);

        _session.SelectionChanged += Refresh;
        Refresh();
    }

    /// <summary>
    /// Reads the world again twice per second: nothing tells the panel that a speed was edited, or that a reload has just opened
    /// the world again.
    /// </summary>
    public override void UpdateSelf(ElementUpdateArgs UA)
    {
        base.UpdateSelf(UA);
        if (UA.BA.TotalElapsed >= _nextRefresh)
        {
            _nextRefresh = UA.BA.TotalElapsed + RefreshPeriod;
            Refresh();
        }
    }

    /// <summary>Called by the editor when the panel is closed.</summary>
    public void Dispose() => _session.SelectionChanged -= Refresh;

    private void Refresh()
    {
        var spinners = _tools.FindAll();
        _summary.Text = $"{spinners.Count} spinner(s): {string.Join(", ", spinners.Select(spinner => $"{spinner.Owner.Name} {spinner.DegreesPerSecond:0.#}"))}";
    }
}
