using CasaEngine.Engine.Input;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The <c>input_commands</c> of data-driven screens through the frame <c>UIRoot</c> runs: the real
/// <see cref="UINavigationInput"/> reads the keyboard, then the real <see cref="ScreenStack"/> updates its screens, a
/// screen opened during that update included.
/// </summary>
public sealed class DataDrivenScreenInputCommandFrameTests : IDisposable
{
    private const string Markup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="320" Height="200">
          <TextBlock Name="lblTitle" Text="Screen" />
        </Window>
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("data-driven-input-frame-").FullName;
    private readonly List<string> _calls = new();
    private readonly Dictionary<string, DataDrivenScreen> _screens = new();
    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly UIScreenActionContext _context;
    private readonly ScreenStack _stack = new(null);
    private readonly UINavigationInput _navigation;
    private int _frame;

    public DataDrivenScreenInputCommandFrameTests()
    {
        File.WriteAllText(Path.Combine(_root, "screen.xaml"), Markup);
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        _navigation = new UINavigationInput(_desktop, Mapping());

        _context = new UIScreenActionContext
        {
            ScreenExists = name => _screens.ContainsKey(name),
            WorldExists = _ => false,
            AcquireSound = _ => throw new NotSupportedException(),
            IsTopScreen = screen => ReferenceEquals(_stack.Top, screen),
            OpenScreen = name =>
            {
                _calls.Add($"open:{name}");
                _stack.PushBuilt(_screens[name]);
            },
            CloseScreen = _ => _calls.Add("close"),
            ChangeWorld = _ => { },
            PlaySound = _ => { },
            Quit = () => _calls.Add("quit"),
            StartFade = _ => { },
            IsFadeRunning = () => false,
            HasUIInputMapping = true,
            InputExists = name => _navigation.HasEntry(name),
            WasInputPressed = name => _navigation.WasEntryPressed(name),
        };
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void APress_ThatOpensAScreen_DoesNotRunTheInputCommandOfThatScreen_UntilItIsPressedAgain()
    {
        var next = Build("Next", Command("Quit", Action("quit")));
        _screens["Next"] = next;
        var first = Build("First", Command("Go", Action("open_screen", "Next")));
        _stack.PushBuilt(first);
        Frames(4);

        Tap(Keys.S);

        Assert.Equal(new[] { "open:Next" }, _calls);
        Assert.Same(next, _stack.Top);

        Tap(Keys.S);

        Assert.Equal(new[] { "open:Next", "quit" }, _calls);
    }

    [Fact]
    public void APress_RunsTheInputCommand_OfAScreenThatHasBeenOpenForAFrame()
    {
        var screen = Build("Only", Command("Quit", Action("quit")));
        _stack.PushBuilt(screen);
        Frames(1);

        Tap(Keys.S);

        Assert.Equal(new[] { "quit" }, _calls);
    }

    /// <summary>A screen whose only input command runs <paramref name="command"/> on <c>start</c>.</summary>
    private DataDrivenScreen Build(string name, JObject command)
    {
        var envelope = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = name,
            ["ui_commands"] = new JArray(command),
            ["input_commands"] = new JArray(new JObject { ["input"] = "start", ["command"] = (string)command["name"] }),
        };

        var asset = new UIScreenAsset();
        asset.Load(envelope);
        asset.SourceXamlFile = "screen.xaml";

        var screen = new DataDrivenScreen(asset, Path.Combine(_root, $"{name}.uiscreen"), _context);
        _desktop.Windows.Add(screen.BuildWindow(_desktop));
        return screen;
    }

    private void Tap(Keys key)
    {
        Frames(1, new KeyboardState(key));
        Frames(1);
    }

    private void Frames(int count, KeyboardState keyboard = default)
    {
        for (int i = 0; i < count; i++)
        {
            _frame++;
            _runtime.ApplyFrame(new UpdateBaseArgs(
                TimeSpan.FromMilliseconds(16 * _frame),
                TimeSpan.FromMilliseconds(16),
                new MouseState(-100, -100, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                keyboard));
            UIRoot.RunFrame(_desktop, _navigation, _stack, new GameTime(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16)));
        }
    }

    private static JObject Command(string name, JObject action)
        => new() { ["name"] = name, ["actions"] = new JArray(action) };

    private static JObject Action(string type, string target = null)
        => target == null ? new JObject { ["type"] = type } : new JObject { ["type"] = type, ["target"] = target };

    private static ButtonsMapping Mapping()
    {
        var mapping = new ButtonsMapping { Name = "ui-mapping" };
        mapping.Buttons.Add(Entry("Submit", Keys.Z));
        mapping.Buttons.Add(Entry("Cancel", Keys.X));
        mapping.Buttons.Add(Entry("NavigateUp", Keys.Up));
        mapping.Buttons.Add(Entry("NavigateDown", Keys.Down));
        mapping.Buttons.Add(Entry("NavigateLeft", Keys.Left));
        mapping.Buttons.Add(Entry("NavigateRight", Keys.Right));
        mapping.Buttons.Add(Entry("start", Keys.S));
        return mapping;
    }

    private static InputMapping Entry(string name, Keys key)
        => new() { Name = name, KeyButton = new KeyButton(key), AlternativeKeyButton = new KeyButton() };
}
