using CasaEngine.Core.Logging;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.DataBinding;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;

namespace CasaEngine.Tests.Dialogue;

/// <summary>
/// The look of the answers declared in the replacement markup, by a button named <c>btnChoice</c> in <c>pnlChoices</c> (ADR-0613): what
/// each answer takes from it, and what happens when it cannot be used. The warnings are captured through the engine's static log seam.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DialogueScreenChoiceTemplateTests : IDisposable
{
    private const string StyledButton = """
        <Button Name="btnChoice" HorizontalAlignment="Stretch" Padding="8,4" Background="rgba(10,20,30,255)" FocusedBackground="rgba(200,100,50,255)">
          <TextBlock Text="Sample answer" Foreground="rgba(1,2,3,255)" />
        </Button>
        """;

    private const string BoundButton = """
        <Button Name="btnChoice"><StackPanel Orientation="Horizontal">
          <TextBlock Text="{dataBinding:MGBinding Path=Index, Mode=OneTime}" />
          <TextBlock Text="{dataBinding:MGBinding Path=Text, Mode=OneTime}" />
        </StackPanel></Button>
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("dialogue-choices-").FullName;
    private readonly Guid _screenId = Guid.NewGuid();
    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly ScreenStack _stack;
    private readonly List<DialogueScreen> _screens = [];
    private int _frame;

    public DialogueScreenChoiceTemplateTests()
    {
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        _stack = new ScreenStack(null, _desktop);
    }

    public void Dispose()
    {
        foreach (DialogueScreen screen in _screens)
        {
            screen.Dispose();
        }

        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void WithoutATemplate_TheAnswersKeepTheLookMadeInCode()
    {
        DialogueScreen builtIn = Open(null, out _, out List<string> builtInWarnings);
        DialogueScreen replaced = Open(Markup(string.Empty), out _, out List<string> warnings);

        Assert.Empty(builtInWarnings);
        Assert.Empty(warnings);
        foreach (MGButton button in builtIn.ChoiceButtonsForTests.Concat(replaced.ChoiceButtonsForTests))
        {
            Assert.Equal(HorizontalAlignment.Left, button.HorizontalAlignment);
            Assert.Equal(new MGButton(builtIn.WindowForTests).Padding.Left, button.Padding.Left);
            Assert.True(button.Padding.Top >= 3 && button.Padding.Bottom >= 3);
        }

        Assert.Equal(builtIn.ChoiceButtonsForTests.Select(x => x.LayoutBounds.Size), replaced.ChoiceButtonsForTests.Select(x => x.LayoutBounds.Size));
    }

    [Fact]
    public void EachAnswer_TakesTheLookOfTheTemplate_AtTheFirstOpening_WithoutAWarning()
    {
        DialogueScreen screen = Open(Markup(StyledButton), out DialogueService service, out List<string> warnings);

        Assert.Empty(warnings);
        Assert.Equal(new[] { "Yes", "No" }, screen.ChoiceButtonsForTests.Select(TextOf));
        foreach (MGButton button in screen.ChoiceButtonsForTests)
        {
            Assert.Equal(HorizontalAlignment.Stretch, button.HorizontalAlignment);
            Assert.Equal(new MonoGame.Extended.Thickness(8, 4, 8, 4), button.Padding);
            Assert.Equal(new Color(10, 20, 30, 255), Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.NormalValue).Color);
            Assert.Equal(new Color(200, 100, 50, 255), Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.FocusedValue).Color);
        }

        Assert.False(screen.WindowForTests.TryGetElementByName("btnChoice", out MGElement _));
        Assert.Equal(2, ((MGStackPanel)screen.WindowForTests.GetElementByName("pnlChoices")).Children.Count);

        // A second list is made the same way.
        List<string> later = CaptureWarnings(() => service.ShowChoices(["One", "Two", "Three"]));
        Assert.Empty(later);
        Assert.Equal(new[] { "One", "Two", "Three" }, screen.ChoiceButtonsForTests.Select(TextOf));
    }

    [Fact]
    public void TheStyleOfTheMarkup_ReachesTheAnswers()
    {
        const string styles = """
            <Window.Styles><Style TargetType="Button"><Setter Property="Padding" Value="21,9" /></Style></Window.Styles>
            """;

        DialogueScreen screen = Open(Markup("<Button Name=\"btnChoice\" />", styles), out _, out List<string> warnings);

        Assert.Empty(warnings);
        Assert.All(screen.ChoiceButtonsForTests, x => Assert.Equal(new MonoGame.Extended.Thickness(21, 9, 21, 9), x.Padding));
        Assert.Equal(new[] { "Yes", "No" }, screen.ChoiceButtonsForTests.Select(TextOf));
    }

    [Fact]
    public void TheBindingsOfTheTemplate_ReadTheAnswer()
    {
        DialogueScreen screen = Open(Markup(BoundButton), out _, out List<string> warnings);

        Assert.Empty(warnings);
        Assert.Equal(new[] { "0|Yes", "1|No" }, screen.ChoiceButtonsForTests.Select(
            x => string.Join('|', ((MGStackPanel)x.Content).Children.Cast<MGTextBlock>().Select(t => t.Text))));
    }

    [Fact]
    public void TheBindingsOfAnAnswer_GoAwayWithIt()
    {
        DialogueScreen screen = Open(Markup(BoundButton), out DialogueService service, out _);
        List<MGTextBlock> texts = screen.ChoiceButtonsForTests.SelectMany(x => ((MGStackPanel)x.Content).Children.Cast<MGTextBlock>()).ToList();
        Assert.Equal(4, DataBindingManager.Bindings.Count(x => texts.Contains(x.TargetObject)));

        service.ShowLine(new DialogueLine("Another line."));

        Assert.DoesNotContain(DataBindingManager.Bindings, x => texts.Contains(x.TargetObject));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EachAnswer_ValidatesItsOwnIndex(int index)
    {
        Open(Markup(StyledButton), out DialogueService service, out _);
        int? selected = null;
        service.ChoiceSelected += (_, e) => selected = e.SelectedIndex;
        service.ShowChoices(["Yes", "No"], index);
        Frames(4);

        Step(new KeyboardState(Keys.Enter), NoButton);
        Frames(2);

        Assert.Equal(index, selected);
    }

    [Theory]
    [InlineData("<Button Name=\"btnChoice\" IsEnabled=\"False\" />", "")]
    [InlineData("<Button Name=\"btnChoice\" Visibility=\"Collapsed\" />", "")]
    [InlineData("<Button Name=\"btnChoice\" Visibility=\"Hidden\" />", "")]
    [InlineData("<Button Name=\"btnChoice\" IsHitTestVisible=\"False\" />", "")]
    [InlineData("<Button Name=\"btnChoice\" />", "<Window.Styles><Style TargetType=\"Button\"><Setter Property=\"IsEnabled\" Value=\"False\" /></Style></Window.Styles>")]
    [InlineData("<Button Name=\"btnChoice\" IsEnabled=\"{dataBinding:MGBinding Path=CanRun}\" />", "")]
    [InlineData("<Button Name=\"btnChoice\" Visibility=\"{dataBinding:MGBinding Path=Shown}\" />", "")]
    [InlineData("<Button Name=\"btnChoice\" IsHitTestVisible=\"{dataBinding:MGBinding Path=Reached}\" />", "")]
    [InlineData("<Button Name=\"btnChoice\" IsEnabled=\"{DynamicResource CanRun}\" />", "")]
    [InlineData("<Button Name=\"btnChoice\" />", "<Window.Styles><Style TargetType=\"Button\"><Setter Property=\"Visibility\" Value=\"Collapsed\" /></Style></Window.Styles>")]
    [InlineData("<Button Name=\"btnChoice\"><Button.FocusedBackground><NineSliceFillBrush SourceName=\"missing-frame\" TargetMargin=\"2\" /></Button.FocusedBackground></Button>", "")]
    [InlineData("<Button Name=\"btnChoice\"><Button.FocusedBackground><NineSliceFillBrush TargetMargin=\"2\" /></Button.FocusedBackground></Button>", "")]
    [InlineData("<Button Name=\"btnChoice\"><Button.FocusedBackground><TextureFillBrush SourceName=\"missing-frame\" FrameColumns=\"2\" /></Button.FocusedBackground></Button>", "")]
    [InlineData("<TextBlock Name=\"btnChoice\" Text=\"Sample\" />", "")]
    [InlineData("<Button Name=\"btnChoice\"><TextBlock Name=\"lblChoice\" Text=\"Sample\" /></Button>", "")]
    [InlineData("<StackPanel Orientation=\"Vertical\"><Button Name=\"btnChoice\" /></StackPanel>", "")]
    public void ATemplateThatCannotBeUsed_IsReportedOnce_AndTheQuestionIsStillAnswered(string template, string styles)
    {
        foreach (bool usesGamePad in new[] { false, true })
        {
            DialogueScreen screen = Open(Markup(template, styles), out DialogueService service, out List<string> warnings);

            string warning = Assert.Single(warnings);
            Assert.Contains("btnChoice", warning);
            Assert.Contains(_screenId.ToString(), warning);
            Assert.False(screen.WindowForTests.TryGetElementByName("btnChoice", out MGElement _));
            Assert.All(screen.ChoiceButtonsForTests, x => Assert.Equal(HorizontalAlignment.Left, x.HorizontalAlignment));
            Assert.Equal(new[] { "Yes", "No" }, screen.ChoiceButtonsForTests.Select(TextOf));
            Assert.Empty(CaptureWarnings(() => service.ShowChoices(["Yes", "No"], 1)));

            int? selected = null;
            service.ChoiceSelected += (_, e) => selected = e.SelectedIndex;
            Frames(4);
            Step(usesGamePad ? default : new KeyboardState(Keys.Enter), usesGamePad ? new GamePadState(Vector2.Zero, Vector2.Zero, 0f, 0f, Buttons.A) : NoButton);
            Frames(2);
            Assert.Equal(1, selected);

            _stack.Remove(screen);
            Frames(2);
        }
    }

    [Fact]
    public void ATemplateThatCannotBeBuilt_IsReportedWithItsCause()
    {
        Open(Markup("<Button Name=\"btnChoice\"><Button.FocusedBackground><NineSliceFillBrush SourceName=\"missing-frame\" /></Button.FocusedBackground></Button>"), out _, out List<string> warnings);

        Assert.Contains("missing-frame", Assert.Single(warnings));
    }

    [Fact]
    public void ATemplateWhoseContentReadsNothing_IsReportedOnce_AndKeepsItsLook()
    {
        const string template = "<Button Name=\"btnChoice\" Padding=\"8,4\"><StackPanel Orientation=\"Horizontal\"><TextBlock Text=\"Sample\" /></StackPanel></Button>";

        DialogueScreen screen = Open(Markup(template), out DialogueService service, out List<string> warnings);

        Assert.Contains("MGBinding", Assert.Single(warnings));
        Assert.All(screen.ChoiceButtonsForTests, x => Assert.Equal(new MonoGame.Extended.Thickness(8, 4, 8, 4), x.Padding));
        Assert.Empty(CaptureWarnings(() => service.ShowChoices(["One", "Two"])));
    }

    [Theory]
    [InlineData("<Button Name=\"btnChoice\" />")]
    [InlineData("<GroupBox><GroupBox.Header><Button Name=\"btnChoice\" /></GroupBox.Header></GroupBox>")]
    public void ATemplateOutsideTheChoicesPanel_IsReported_AndNotShown(string declaration)
    {
        DialogueScreen screen = Open(Markup(string.Empty).Replace("<StackPanel Name=\"pnlChoices\"", declaration + "<StackPanel Name=\"pnlChoices\""), out _, out List<string> warnings);

        Assert.Contains("pnlChoices", Assert.Single(warnings));
        Assert.False(screen.WindowForTests.TryGetElementByName("btnChoice", out MGElement left) && left.Visibility != Visibility.Collapsed);
        Assert.Equal(new[] { "Yes", "No" }, screen.ChoiceButtonsForTests.Select(TextOf));
    }

    [Fact]
    public void ANewTheme_KeepsWhatTheTemplateDeclares()
    {
        DialogueScreen screen = Open(Markup(StyledButton), out _, out _);

        _desktop.Resources.DefaultTheme = new MGTheme(MGTheme.BuiltInTheme.Light_Gray, _desktop.DefaultFontFamily);
        Frames(3);

        Assert.All(screen.ChoiceButtonsForTests, button =>
        {
            Assert.Equal(new Color(10, 20, 30, 255), Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.NormalValue).Color);
            Assert.Equal(new Color(200, 100, 50, 255), Assert.IsType<MGSolidFillBrush>(button.BackgroundBrush.FocusedValue).Color);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBox_HasRoomForTheAnswersOfTheTemplate(bool isAnchored)
    {
        DialogueScreen screen = Open(Markup("<Button Name=\"btnChoice\" Padding=\"8,20\" />"), out _, out _, box =>
        {
            if (isAnchored)
            {
                var camera = new PerspectiveCameraComponent { FieldOfView = MathHelper.PiOver2, NearPlane = 1f, FarPlane = 100f };
                camera.OnScreenResized(1024, 768);
                box.Anchor = DialogueAnchor.AtPoint(new Vector3(0f, 0f, -10f), camera);
            }
            else
            {
                box.Placement = new Rectangle(100, 100, 400, 400);
            }
        });

        Rectangle window = screen.WindowForTests.LayoutBounds;
        Assert.All(screen.ChoiceButtonsForTests, button =>
        {
            Assert.True(button.LayoutBounds.Height >= 40, $"{button.LayoutBounds}");
            Assert.True(window.Contains(button.LayoutBounds), $"{button.LayoutBounds} in {window}");
        });
        Assert.False(screen.ChoiceButtonsForTests[0].LayoutBounds.Intersects(screen.ChoiceButtonsForTests[1].LayoutBounds));
    }

    private static readonly GamePadState NoButton = new(Vector2.Zero, Vector2.Zero, 0f, 0f, Array.Empty<Buttons>());

    private static string TextOf(MGButton button) => ((MGTextBlock)button.Content).Text;

    private static string Markup(string template, string styles = "") => $$"""
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" xmlns:dataBinding="clr-namespace:MGUI.Core.UI.DataBinding;assembly=MGUI.Core"
                Left="0" Top="0" Height="150" TitleText="Dialogue" Padding="14">
          {{styles}}
          <StackPanel Name="pnlContent" Orientation="Vertical" Spacing="8">
            <TextBlock Name="lblLine" Text="" WrapText="True" FontSize="16" Foreground="White" />
            <StackPanel Name="pnlChoices" Orientation="Vertical" Spacing="4">{{template}}</StackPanel>
          </StackPanel>
        </Window>
        """;

    private DialogueScreen Open(string markup, out DialogueService service, out List<string> warnings, Action<DialogueScreen> configure = null)
    {
        var presenter = new DialogueService();
        DialogueScreen screen = null;
        warnings = CaptureWarnings(() =>
        {
            screen = markup == null
                ? new DialogueScreen(presenter) { ShowCloseButton = false }
                : new DialogueScreen(presenter, static () => { }, null, DialogueMarkupAssets.Create(_root, _screenId, markup)) { ShowCloseButton = false };
            screen.BuildWindow(_desktop);
            _desktop.Windows.Add(screen.WindowForTests);
            _stack.PushBuilt(screen);
            screen.Show();
            configure?.Invoke(screen);
            presenter.ShowLine(new DialogueLine("A question?"));
            presenter.ShowChoices(["Yes", "No"]);
            Frames(4);
        });
        Assert.Equal(markup != null, screen.UsesReplacementMarkupForTests);
        _screens.Add(screen);
        service = presenter;
        return screen;
    }

    private void Frames(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Step(default, NoButton);
        }
    }

    private void Step(KeyboardState keyboard, GamePadState gamePad)
    {
        _frame++;
        _runtime.Input.GamePad.StateOverride = gamePad;
        _runtime.ApplyFrame(new MGUI.Shared.Rendering.UpdateBaseArgs(
            TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16), new MouseState(-100, -100, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released), keyboard));
        UIRoot.RunFrame(_desktop, null, _stack, new GameTime(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16)));
    }

    private static List<string> CaptureWarnings(Action action)
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            action();
        }
        finally
        {
            Logs.Close(); // detaches every logger added during this test, including `logger`.
        }

        return logger.Warnings;
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
