using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UserSettings;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The screen of the buttons of PixelUiSample, played with the keyboard on its real files.</summary>
public sealed partial class DataDrivenScreenInputBindingRowsTests
{
    /// <summary>One file for the two players (ADR-0413): the buttons of the other one never change.</summary>
    [Theory]
    [InlineData("one", "input.player1", "input.player2")]
    [InlineData("two", "input.player2", "input.player1")]
    public void TheButtonsScreenOfTheSample_IsPlayedWithTheKeyboard(string player, string setting, string otherSetting)
    {
        string project = Path.Combine(FindRepositoryRoot(), "Projects", "PixelUiSample");
        var players = new PlayerInputMappings(new InputMappingManager());
        players.Load(() =>
        {
            var mapping = new ButtonsMapping();
            mapping.Load(JObject.Parse(File.ReadAllText(Path.Combine(project, "game-input.buttonsMapping"))));
            return mapping;
        });
        var settings = new UserSettingsService();
        settings.Start(
            (UserSettingsAsset)new UserSettingsAssetLoader().LoadAsset(Path.Combine(project, "player.userSettings"), new AssetContentManager()), null, null, players);
        var screen = OpenSampleButtons(Path.Combine(project, "Screens", "buttons.uiscreen"), settings, player);
        Assert.Equal("jump guard attack", Shown(screen));
        Assert.Equal("rowX", Focused());
        string[] titles = { "titlePlayer1", "titlePlayer2" };
        Assert.Equal(new[] { player == "one", player == "two" }, titles.Select(title => Element(screen, title).Visibility == Visibility.Visible));

        // X takes, down to A, confirm: X now jumps and A attacks.
        Tap(Keys.Z);
        Assert.Equal("rowB", Focused());
        Tap(Keys.Down);
        Tap(Keys.Z);
        Assert.Equal("jump guard attack", Shown(screen));
        Frames(40);
        Assert.Equal("attack guard jump", Shown(screen));
        Assert.Equal((Buttons.A, Buttons.X), (settings.GetButton(setting, "Attack"), settings.GetButton(setting, "Jump")));
        Assert.Equal((Buttons.X, Buttons.A), (settings.GetButton(otherSetting, "Attack"), settings.GetButton(otherSetting, "Jump")));

        // Cancel releases a taken row, RESET gives the buttons of the asset back, and cancel then leaves.
        Tap(Keys.Z);
        Assert.Equal("heldA", Held(screen));
        Tap(Keys.X);
        Assert.Equal("", Held(screen));
        Assert.Same(screen, _stack.Top);
        Tap(Keys.Down);
        Tap(Keys.Down);
        Assert.Equal("btnReset", Focused());
        Tap(Keys.Z);
        Assert.Equal("jump guard attack", Shown(screen));
        Tap(Keys.X);
        Assert.Null(_stack.Top);
    }

    private DataDrivenScreen OpenSampleButtons(string path, UserSettingsService settings, string player)
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(File.ReadAllText(path)));
        var assets = new AssetContentManager();
        var soundId = Guid.NewGuid();
        assets.Register(soundId, new SoundAsset());

        var screen = new DataDrivenScreen(asset, path, new UIScreenActionContext
        {
            ScreenExists = _ => true,
            WorldExists = _ => true,
            AcquireSound = _ => assets.Acquire<SoundAsset>(soundId),
            AcquireFont = _ => new MemoryStream(),
            IsTopScreen = top => ReferenceEquals(_stack.Top, top),
            OpenScreen = _ => { },
            CloseScreen = Close,
            ChangeWorld = _ => { },
            PlaySound = _ => { },
            Quit = () => { },
            StartFade = _ => { },
            IsFadeRunning = () => false,
            HasUIInputMapping = true,
            UserSettings = settings,
        }, new Dictionary<string, string> { ["player"] = player });
        _windows[screen] = screen.BuildWindow(_desktop);
        _desktop.Windows.Add(_windows[screen]);
        _stack.PushBuilt(screen);
        Frames(4);
        return screen;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }
}
