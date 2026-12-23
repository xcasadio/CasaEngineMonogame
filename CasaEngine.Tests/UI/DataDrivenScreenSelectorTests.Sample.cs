using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The options screen of PixelUiSample, played with the keyboard.</summary>
public sealed partial class DataDrivenScreenSelectorTests
{
    [Fact]
    public void TheOptionsScreenOfTheSample_IsPlayedWithTheKeyboard()
    {
        UseAFile();
        _settings.SetValue("audio.output", "stereo");
        var screen = OpenSampleOptions();
        Assert.Same(Element(screen, "rowSound"), _desktop.FocusedKeyboardHandler);

        // SOUND: the setting changes and the marker follows.
        Tap(Keys.Right);
        Assert.Equal("mono", _settings.GetValue("audio.output"));
        Assert.Equal(Visibility.Visible, Element(screen, "monoOn").Visibility);

        // SHOW: SPLASH waits for a gamepad, and confirming opens what is chosen.
        Tap(Keys.Down);
        Assert.Same(Element(screen, "rowShow"), _desktop.FocusedKeyboardHandler);
        Tap(Keys.Right);
        Assert.Equal(Visibility.Hidden, Element(screen, "splashOn").Visibility);
        _gamePads.Add(1);
        Tap(Keys.Right);
        Tap(Keys.Z);
        Assert.Equal(new[] { "open:Splash" }, _calls);

        // SAVE writes, RESET gives the default (mono in this test), RELOAD brings the saved one back.
        Tap(Keys.Down);
        Assert.Same(Element(screen, "btnSave"), _desktop.FocusedKeyboardHandler);
        Tap(Keys.Z);
        Assert.Contains("\"mono\"", File.ReadAllText(SettingsFile));
        Tap(Keys.Right);
        Tap(Keys.Right);
        Assert.Same(Element(screen, "btnReset"), _desktop.FocusedKeyboardHandler);
        _settings.SetValue("audio.output", "stereo");
        Tap(Keys.Z);
        Assert.Equal("mono", _settings.GetValue("audio.output"));
        _settings.SetValue("audio.output", "stereo");
        Tap(Keys.Left);
        Assert.Same(Element(screen, "btnReload"), _desktop.FocusedKeyboardHandler);
        Tap(Keys.Z);
        Assert.Equal("mono", _settings.GetValue("audio.output"));

        // One screen for the buttons of the two players, opened with a parameter.
        ((MGButton)Element(screen, "btnButtons1")).TryHandleNavigationAction(UINavigationAction.Submit);
        Frames(1);
        ((MGButton)Element(screen, "btnButtons2")).TryHandleNavigationAction(UINavigationAction.Submit);
        Frames(1);
        Assert.Equal(new[] { "Buttons player=one", "Buttons player=two" }, _sampleOpened);

        // Closed from RELOAD, it opens there again, with SPLASH still chosen.
        Tap(Keys.X);
        Assert.Null(_stack.Top);
        screen = OpenSampleOptions();
        Assert.Same(Element(screen, "btnReload"), _desktop.FocusedKeyboardHandler);
        Assert.Equal(Visibility.Visible, Element(screen, "splashOn").Visibility);
    }

    private readonly List<string> _sampleOpened = new();

    private DataDrivenScreen OpenSampleOptions()
    {
        string path = Path.Combine(FindRepositoryRoot(), "Projects", "PixelUiSample", "Screens", "options.uiscreen");
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(File.ReadAllText(path)));

        var assets = new AssetContentManager();
        var soundId = Guid.NewGuid();
        assets.Register(soundId, new SoundAsset());
        var context = Context();
        context = new UIScreenActionContext
        {
            ScreenExists = context.ScreenExists,
            WorldExists = context.WorldExists,
            AcquireSound = _ => assets.Acquire<SoundAsset>(soundId),
            AcquireFont = _ => new MemoryStream(),
            IsTopScreen = context.IsTopScreen,
            OpenScreen = context.OpenScreen,
            OpenScreenWithParameters = (name, parameters) => _sampleOpened.Add($"{name} player={parameters["player"]}"),
            ReadScreenParameters = name =>
            {
                var target = new UIScreenAsset();
                target.Load(JObject.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!, name.ToLowerInvariant() + ".uiscreen"))));
                return target.Parameters;
            },
            CloseScreen = context.CloseScreen,
            ChangeWorld = context.ChangeWorld,
            PlaySound = context.PlaySound,
            Quit = context.Quit,
            StartFade = context.StartFade,
            IsFadeRunning = context.IsFadeRunning,
            HasUIInputMapping = true,
            UserSettings = _settings,
            IsGamePadConnected = context.IsGamePadConnected,
            Memory = _memory,
        };

        var screen = new DataDrivenScreen(asset, path, context);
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
