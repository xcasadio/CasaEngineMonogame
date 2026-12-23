using CasaEngine.Framework.UI;
using MGUI.Core.UI;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The interface landmark of <see cref="ScreenEffectCoverageDemo"/>: a small solid magenta window
/// (`Content/Screens/screen-effect-coverage-hud.xaml`). The demo reads its colour back to tell whether the screen veil is
/// drawn under the interface.
/// </summary>
internal sealed class ScreenEffectCoverageHudScreen : XamlUIScreenBase
{
    public override UILayer Layer => UILayer.HUD;
    public override bool IsModal => false;

    public ScreenEffectCoverageHudScreen()
        : base(DemoScreenXaml.Source("screen-effect-coverage-hud.xaml"))
    {
    }

    protected override void OnWindowLoaded(MGWindow window)
    {
    }
}
