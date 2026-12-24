using CasaEngine.Framework.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.XAML;

namespace CasaEngine.GameInstanceSample;

/// <summary>One line at the bottom of the view, with what the game instance holds.</summary>
internal sealed class StatusScreen : XamlUIScreenBase
{
    private const string Document = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
                Width="760" Height="36" ScreenMargin="0,0,0,14"
                ScreenHorizontalAlignment="Center" ScreenVerticalAlignment="Bottom"
                IsTitleBarVisible="False" IsUserResizable="False"
                Padding="6" Background="rgba(0,0,0,140)">
          <TextBlock Name="status" AllowsInlineFormatting="False" />
        </Window>
        """;

    private MGTextBlock _text;
    private string _status = string.Empty;

    public StatusScreen()
        : base(XamlDocumentSource.FromString(Document, "status"))
    {
    }

    public override UILayer Layer => UILayer.HUD;

    public void Show(string status)
    {
        _status = status;
        if (_text != null)
        {
            _text.Text = status;
        }
    }

    protected override void OnWindowLoaded(MGWindow window)
    {
        _text = FindControl<MGTextBlock>("status");
        _text.Text = _status;
    }
}
