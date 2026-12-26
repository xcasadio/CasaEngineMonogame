using System;
using CasaEngine.Framework.Application;
using MGUI.Core.UI;

namespace CasaEngine.GameInstanceSample;

/// <summary>
/// The options: the name of the player and the size of the window. The game asks for a size the same way everywhere; in the
/// editor the engine keeps it and leaves the window alone.
/// </summary>
internal sealed class OptionsScreen : MenuScreenBase
{
    private const string Document = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
                Width="320" Height="180"
                ScreenHorizontalAlignment="Center" ScreenVerticalAlignment="Center"
                IsTitleBarVisible="False" IsUserResizable="False"
                Padding="12" Background="rgba(20,20,40,230)">
          <StackPanel Orientation="Vertical" Spacing="12">
            <TextBlock Text="[b]Options[/b]" HorizontalAlignment="Center" />
            <TextBox Name="name" CharacterLimit="16" ShowCharacterCount="false" AcceptsReturn="false" AcceptsTab="false" />
            <Button Name="size"><TextBlock Name="sizeText" /></Button>
            <Button Name="back"><TextBlock Text="Back" /></Button>
          </StackPanel>
        </Window>
        """;

    private readonly string _name;
    private readonly Action<string> _onNameChanged;
    private readonly Action<DisplaySettings> _onDisplayChanged;
    private readonly Action _onBack;
    private DisplaySettings _display;

    public OptionsScreen(string name, DisplaySettings display, Action<string> onNameChanged, Action<DisplaySettings> onDisplayChanged, Action onBack)
        : base(Document, "options")
    {
        _name = name;
        _display = display;
        _onNameChanged = onNameChanged;
        _onDisplayChanged = onDisplayChanged;
        _onBack = onBack;
    }

    protected override void OnWindowLoaded(MGWindow window)
    {
        var name = FindControl<MGTextBox>("name");
        name.SetText(_name);
        name.TextChanged += (_, change) => _onNameChanged(change.NewValue);

        var sizeText = FindControl<MGTextBlock>("sizeText");
        sizeText.Text = Describe(_display);
        FindControl<MGButton>("size").AddCommandHandler((_, _) =>
        {
            bool isLarge = _display.Width >= 1280;
            _display = new DisplaySettings(isLarge ? 960 : 1280, isLarge ? 540 : 720, _display.IsFullScreen, _display.IsVSyncEnabled, _display.Rate);
            sizeText.Text = Describe(_display);
            _onDisplayChanged(_display);
        });
        FindControl<MGButton>("back").AddCommandHandler((_, _) => _onBack());
    }

    private static string Describe(DisplaySettings display) => $"Window: {display.Width} x {display.Height}";
}
