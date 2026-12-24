using System;
using CasaEngine.Core.Logging;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using MonoGame.Extended;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// Holds an element whose code may be of a plugin (ADR-0407). An exception of its layout, its update, its input handlers or its
/// drawing stops here. One that comes back at the next update, or that prevents the element from being shown, ends the element: it
/// is logged at most twice and replaced.
/// </summary>
internal sealed class PluginContentGuard : MGContentPresenter
{
    private readonly string _subject;
    private readonly Action _replaceContent;
    private readonly Func<bool> _isPluginContent;
    private bool _failedThisUpdate;
    private bool _failedLastUpdate;
    private bool _mustReplace;

    /// <param name="subject">What the log names, such as "Plugin 'Sample': panel 'tools'".</param>
    /// <param name="replaceContent">Shows something else in place of the content that cannot go on.</param>
    /// <param name="isPluginContent">False while the content is of the editor itself, whose exceptions are not stopped.</param>
    public PluginContentGuard(MGWindow window, string subject, Action<PluginContentGuard> replaceContent, Func<bool> isPluginContent = null)
        : base(window)
    {
        _subject = subject;
        _replaceContent = () => replaceContent(this);
        _isPluginContent = isPluginContent ?? (() => true);
    }

    /// <summary>To call when the content changes: the failures of the previous one are forgotten.</summary>
    public void Reset() => _failedThisUpdate = _failedLastUpdate = _mustReplace = false;

    /// <summary>Never throws: disposes a content of a plugin.</summary>
    public static void Dispose(string subject, MGElement content)
    {
        try
        {
            (content as IDisposable)?.Dispose();
        }
        catch (Exception exception)
        {
            Logs.WriteError($"{subject}: the content could not be disposed: {exception}");
        }
    }

    protected override void UpdateContents(ElementUpdateArgs UA)
    {
        if (_mustReplace)
        {
            Reset();
            _replaceContent();
        }

        _failedLastUpdate = _failedThisUpdate;
        _failedThisUpdate = false;
        try
        {
            base.UpdateContents(UA);
        }
        catch (Exception exception) when (_isPluginContent())
        {
            // A click that fails once leaves the content in place.
            _failedThisUpdate = true;
            _mustReplace = _failedLastUpdate;
            Report("update", exception);
        }
    }

    protected override void DrawContents(ElementDrawArgs DA)
    {
        if (_mustReplace)
        {
            return;
        }

        try
        {
            base.DrawContents(DA);
        }
        catch (Exception exception) when (_isPluginContent())
        {
            Break("drawing", exception);
        }
    }

    protected override Thickness UpdateContentMeasurement(Size AvailableSize)
    {
        try
        {
            return base.UpdateContentMeasurement(AvailableSize);
        }
        catch (Exception exception) when (_isPluginContent())
        {
            Break("measure", exception);
            return default;
        }
    }

    protected override void UpdateContentLayout(Rectangle Bounds)
    {
        try
        {
            base.UpdateContentLayout(Bounds);
        }
        catch (Exception exception) when (_isPluginContent())
        {
            Break("layout", exception);
        }
    }

    private void Break(string step, Exception exception)
    {
        if (!_mustReplace)
        {
            _mustReplace = true;
            Report(step, exception);
        }
    }

    private void Report(string step, Exception exception)
        => Logs.WriteError($"{_subject}: the {step} of its content failed{(_mustReplace ? ", it is no longer shown" : string.Empty)}: {exception}");
}
