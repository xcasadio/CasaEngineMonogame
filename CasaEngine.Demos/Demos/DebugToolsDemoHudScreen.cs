using CasaEngine.Framework.UI;
using MGUI.Core.UI;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The interface of <see cref="DebugToolsDemo"/> (`Content/Screens/debug-tools-hud.xaml`): the counters of its script and of
/// its coroutine, and a button that counts its clicks. A paused game freezes both.
/// </summary>
internal sealed class DebugToolsDemoHudScreen : XamlUIScreenBase
{
    private MGTextBlock _script = null!;
    private MGTextBlock _coroutine = null!;
    private MGTextBlock _clicks = null!;
    private int _clickCount;
    private int _shownFrames = -1;
    private int _shownTicks = -1;

    public override UILayer Layer => UILayer.HUD;
    public override bool IsModal => false;

    public DebugToolsDemoHudScreen()
        : base(DemoScreenXaml.Source("debug-tools-hud.xaml"))
    {
    }

    protected override void OnWindowLoaded(MGWindow window)
    {
        _script = FindControl<MGTextBlock>("lblScript");
        _coroutine = FindControl<MGTextBlock>("lblCoroutine");
        _clicks = FindControl<MGTextBlock>("lblClicks");
        FindControl<MGButton>("btnClick").AddCommandHandler((_, _) => _clicks.Text = $"clicks: {++_clickCount}");
    }

    // A text is built only when its value changes.
    public void Show(int scriptFrames, float scriptSeconds, int coroutineTicks)
    {
        if (_script == null)
        {
            return;
        }

        if (scriptFrames != _shownFrames)
        {
            _shownFrames = scriptFrames;
            _script.Text = $"script: {scriptFrames} frames, {scriptSeconds:F1} s";
        }

        if (coroutineTicks != _shownTicks)
        {
            _shownTicks = coroutineTicks;
            _coroutine.Text = $"coroutine: {coroutineTicks} ticks of 0.1 s";
        }
    }
}
