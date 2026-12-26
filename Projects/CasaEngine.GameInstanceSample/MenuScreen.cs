using System;
using MGUI.Core.UI;

namespace CasaEngine.GameInstanceSample;

/// <summary>The menu: play, options, quit.</summary>
internal sealed class MenuScreen : MenuScreenBase
{
    private const string Document = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
                Width="260" Height="170"
                ScreenHorizontalAlignment="Center" ScreenVerticalAlignment="Center"
                IsTitleBarVisible="False" IsUserResizable="False"
                Padding="12" Background="rgba(20,20,40,230)">
          <StackPanel Orientation="Vertical" Spacing="12">
            <TextBlock Text="[b]Game Instance Sample[/b]" HorizontalAlignment="Center" />
            <Button Name="play"><TextBlock Text="Play" /></Button>
            <Button Name="options"><TextBlock Text="Options" /></Button>
            <Button Name="quit"><TextBlock Text="Quit" /></Button>
          </StackPanel>
        </Window>
        """;

    private readonly Action _onPlay;
    private readonly Action _onOptions;
    private readonly Action _onQuit;

    public MenuScreen(Action onPlay, Action onOptions, Action onQuit)
        : base(Document, "menu")
    {
        _onPlay = onPlay;
        _onOptions = onOptions;
        _onQuit = onQuit;
    }

    protected override void OnWindowLoaded(MGWindow window)
    {
        FindControl<MGButton>("play").AddCommandHandler((_, _) => _onPlay());
        FindControl<MGButton>("options").AddCommandHandler((_, _) => _onOptions());
        FindControl<MGButton>("quit").AddCommandHandler((_, _) => _onQuit());
    }
}
