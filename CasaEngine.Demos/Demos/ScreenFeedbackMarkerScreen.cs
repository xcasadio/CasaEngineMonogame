using CasaEngine.Framework.UI;
using MGUI.Core.UI;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// The user interface element of <see cref="ScreenFeedbackDemo"/>: a small window of four solid bands of different
/// colours, drawn by the user interface composition. Its tree lives in `Content/Screens/screen-feedback-marker.xaml`.
/// </summary>
internal sealed class ScreenFeedbackMarkerScreen : XamlUIScreenBase
{
    public override UILayer Layer => UILayer.HUD;
    public override bool IsModal => false;

    public ScreenFeedbackMarkerScreen()
        : base(DemoScreenXaml.Source("screen-feedback-marker.xaml"))
    {
    }

    protected override void OnWindowLoaded(MGWindow window)
    {
    }
}
