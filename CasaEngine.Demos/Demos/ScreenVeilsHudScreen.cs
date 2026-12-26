using CasaEngine.Framework.UI;
using MGUI.Core.UI;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The interface of <see cref="ScreenVeilsDemo"/>: a light panel (`Content/Screens/screen-veils-hud.xaml`) that tells a veil
/// under the interface from a veil above it.
/// </summary>
internal sealed class ScreenVeilsHudScreen : XamlUIScreenBase
{
    public override UILayer Layer => UILayer.HUD;
    public override bool IsModal => false;

    public ScreenVeilsHudScreen()
        : base(DemoScreenXaml.Source("screen-veils-hud.xaml"))
    {
    }

    protected override void OnWindowLoaded(MGWindow window)
    {
    }
}
