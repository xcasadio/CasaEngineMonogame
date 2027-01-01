using CasaEngine.Core.Logging;
using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Compiler.Dialogue;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Dialogue;

/// <summary>
/// The named boxes of a world (ADR-0569), <see cref="World.DialogueBoxes"/>, in a headless game: real worlds, views and resumes, and
/// for each view a real <see cref="ScreenStack"/> on a headless desktop, disposed with its view as <see cref="UIRoot"/> is.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DialogueBoxesTests : IDisposable
{
    private readonly HeadlessGameRig _rig = new();
    private readonly CapturingLogger _log = new();

    public DialogueBoxesTests()
    {
        _rig.Manager.ViewManager.ViewAdded += static view => view.UIView = new FakeUi();
        _rig.Manager.ViewManager.ViewRemoved += static view => view.UIView?.Dispose();
        _rig.Set(typeof(CasaEngineGame), "<UIInputMapping>k__BackingField", new ButtonsMapping { Name = "ui" });
        Logs.AddLogger(_log);
    }

    public void Dispose() => Logs.RemoveLogger(_log);

    private FakeUi Ui => (FakeUi)_rig.Manager.ViewManager.ActiveView.UIView;

    [Fact]
    public void Show_OpensABoxThatIsNotModal_WithoutACloseButton()
    {
        var world = Install("First");

        var box = world.DialogueBoxes.Show("left", "Guide: Come in.");

        Assert.Same(box, Assert.Single(Ui.Stack.Screens));
        Assert.Same(box, world.DialogueBoxes.Find("left"));
        Assert.Contains("Come in.", box.LineTextForTests);
        Assert.Equal("Guide", box.Presenter.CurrentLine.Speaker);
        Assert.False(box.IsModal);
        Assert.Null(box.CloseButtonForTests);
        Assert.True(box.AcceptsInput);
        Assert.True(box.BlocksPlayer);
        Assert.Null(world.DialogueBoxes.Find("right"));
        Assert.Empty(_log.Warnings);
    }

    [Fact]
    public void TheNextLine_OfTheSameName_IsShownByTheSameBox()
    {
        var world = Install("First");
        var box = world.DialogueBoxes.Show("left", "First line.");
        var other = world.DialogueBoxes.Show("right", "Another box.");

        Assert.Same(box, world.DialogueBoxes.Show("left", "Second line."));

        Assert.Equal("Second line.", box.LineTextForTests);
        Assert.Equal("Another box.", other.LineTextForTests);
        Assert.Equal(new IUIScreen[] { box, other }, Ui.Stack.Screens);
    }

    [Fact]
    public void ABox_HasNoTitleBar_SoALowRectangleHoldsALine()
    {
        var box = Install("First").DialogueBoxes.Show("left", "First line.", new DialogueBoxOptions { Placement = new Rectangle(8, 8, 300, 54) });

        Assert.False(box.WindowForTests.IsTitleBarVisible);
        Assert.False(box.WindowForTests.IsCloseButtonVisible);
        Assert.Equal(54, box.WindowForTests.WindowHeight);
        Assert.Empty(_log.Warnings);
    }

    [Fact]
    public void ABoxTakesItsOptions_ThenTheDefaultOnes()
    {
        var world = Install("First");
        DialogueWindowAnimation open = new(), close = new(), ownClose = new();
        world.DialogueBoxes.DefaultOptions = new DialogueBoxOptions
        {
            FontFamily = "DefaultFont",
            CharactersPerSecond = 30f,
            OpenAnimation = open,
            CloseAnimation = close,
        };

        var plain = world.DialogueBoxes.Show("plain", "Line.");
        var own = world.DialogueBoxes.Show("own", "Line.", new DialogueBoxOptions
        {
            FontFamily = "OwnFont",
            CharactersPerSecond = 0f,
            CloseAnimation = ownClose,
            Placement = new Rectangle(8, 8, 140, 100),
            AcceptsInput = false,
            BlocksPlayer = false,
        });

        Assert.Equal("DefaultFont", FontOf(plain));
        Assert.Equal(30f, plain.CharactersPerSecond);
        Assert.Same(open, plain.OpenAnimation);
        Assert.True(plain.IsOpening);
        Assert.Same(close, plain.CloseAnimation);
        Assert.Null(plain.Placement);
        Assert.Equal("OwnFont", FontOf(own));
        Assert.Equal(0f, own.CharactersPerSecond);
        Assert.Same(open, own.OpenAnimation);
        Assert.Same(ownClose, own.CloseAnimation);
        Assert.Equal(new Rectangle(8, 8, 140, 100), own.Placement);
        Assert.False(own.AcceptsInput);
        Assert.False(own.BlocksPlayer);
    }

    [Fact]
    public void OptionsGivenToAnOpenBox_ChangeIt_ExceptItsFontAndItsOpening()
    {
        var world = Install("First");
        var box = world.DialogueBoxes.Show("left", "First line.", new DialogueBoxOptions
        {
            FontFamily = "OwnFont",
            Placement = new Rectangle(8, 8, 140, 100),
            BlocksPlayer = false,
        });
        box.Presenter.ShowChoices(["Yes", "No"]);
        var anchor = DialogueAnchor.AtPoint(Vector3.Zero);

        world.DialogueBoxes.Show("left", "Second line.", new DialogueBoxOptions
        {
            FontFamily = "OtherFont",
            OpenAnimation = new DialogueWindowAnimation(),
            Anchor = anchor,
            CharactersPerSecond = 10f,
            AcceptsInput = false,
        });

        Assert.Equal("OwnFont", FontOf(box));
        Assert.Null(box.OpenAnimation);
        Assert.Null(box.Placement);
        Assert.Same(anchor, box.Anchor);
        Assert.True(box.IsRevealing);
        Assert.False(box.AcceptsInput);
        Assert.False(box.BlocksPlayer);

        world.DialogueBoxes.Show("left", "Third line.");
        Assert.Same(anchor, box.Anchor);
        Assert.False(box.AcceptsInput);
    }

    [Fact]
    public void TheChosenAnswer_IsMarked_FromTheStart_AndWhenTheMouseMoves()
    {
        var world = Install("First");
        var box = world.DialogueBoxes.Show("question", "Go on?");
        box.Presenter.ShowChoices(["Yes", "No"]);
        Ui.Frames(3);
        AssertMarked(box, 0);

        Ui.Frame(new KeyboardState(Keys.Down));
        Ui.Frame(default);
        AssertMarked(box, 1);

        Ui.Mouse = new Point(-90, -90);
        Ui.Frames(2);
        AssertMarked(box, 1);

        var first = box.ChoiceButtonsForTests[0];
        Ui.Mouse = first.LayoutBounds.Center;
        Ui.Frames(2);
        AssertMarked(box, 1);
        Assert.Equal(SecondaryVisualState.Hovered, first.VisualState.Secondary);

        Ui.Frame(new KeyboardState(Keys.Up));
        Ui.Frame(default);
        AssertMarked(box, 0);
    }

    [Fact]
    public void TheMarkOfTheChosenAnswer_ComesBackWithTheFocus()
    {
        var world = Install("First");
        var box = world.DialogueBoxes.Show("question", "Go on?");
        box.Presenter.ShowChoices(["Yes", "No"]);
        Ui.Frames(3);
        Ui.Frame(new KeyboardState(Keys.Down));
        Ui.Frame(default);
        AssertMarked(box, 1);

        var other = world.DialogueBoxes.Show("other", "Sure?");
        other.Presenter.ShowChoices(["Yes", "No"]);
        Ui.Frames(3);
        AssertMarked(other, 0);
        Assert.DoesNotContain(box.ChoiceButtonsForTests, button => button.VisualState.IsFocused);

        world.DialogueBoxes.Close("other");
        Ui.Frames(3);
        AssertMarked(box, 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFocusGivenBackByABox_IsShown_OnlyWhenItWasBefore(bool isShown)
    {
        var world = Install("First");
        var window = new MGWindow(Ui.Desktop, 0, 0, 100, 60);
        var button = new MGButton(window);
        window.SetContent(button);
        Ui.Desktop.Windows.Add(window);
        Ui.Frames(2);
        if (isShown)
        {
            button.Focus(KeyboardFocusSource.Keyboard);
            Ui.Frames(2);
        }
        else
        {
            Ui.Click(button);
        }

        Assert.Equal(isShown, button.VisualState.IsFocused);
        var box = world.DialogueBoxes.Show("question", "Go on?");
        box.Presenter.ShowChoices(["Yes", "No"]);
        Ui.Frames(3);
        AssertMarked(box, 0);

        Ui.Click(box.ChoiceButtonsForTests[1]);
        Ui.Frames(2);

        Assert.False(box.Presenter.HasChoices);
        Assert.Same(button, Ui.Desktop.FocusedKeyboardHandler);
        Assert.Equal(isShown, button.VisualState.IsFocused);
    }

    [Fact]
    public void TheMarkOfAnAnswer_DoesNotTouchItsText()
    {
        var world = Install("First");
        var placement = new Rectangle(70, 57, 300, 180);
        var box = world.DialogueBoxes.Show("question", "Go on?", new DialogueBoxOptions { Placement = placement });
        box.Presenter.ShowChoices(["Yes", "No"]);
        Ui.Frames(3);

        foreach (var button in box.ChoiceButtonsForTests)
        {
            int frame = (int)((MGBorderedFillBrush)button.BackgroundBrush.FocusedValue).BorderThickness.Top;
            var text = Assert.IsType<MGTextBlock>(button.Content);
            Assert.True(text.LayoutBounds.Top > button.LayoutBounds.Top + button.BorderThickness.Top + frame, $"top {text.LayoutBounds} in {button.LayoutBounds}");
            Assert.True(text.LayoutBounds.Bottom < button.LayoutBounds.Bottom - button.BorderThickness.Bottom - frame, $"bottom {text.LayoutBounds} in {button.LayoutBounds}");
        }

        // The answers only are higher: neither the box, nor another button.
        var window = box.WindowForTests;
        Assert.Equal(placement, new Rectangle(window.Left, window.Top, window.WindowWidth, window.WindowHeight));
        Assert.Equal(1, new MGButton(window).Padding.Top);
        Assert.Empty(_log.Warnings);
    }

    private static void AssertMarked(DialogueScreen box, int choice)
    {
        for (int i = 0; i < box.ChoiceButtonsForTests.Count; i++)
        {
            var button = box.ChoiceButtonsForTests[i];
            Assert.Equal(i == choice, button.VisualState.IsFocused);
            Assert.Equal(i == choice, button.BackgroundUnderlay is MGBorderedFillBrush);
        }
    }

    [Fact]
    public void ARefusedLineOrPlace_ChangesNothing()
    {
        var world = Install("First");
        var box = world.DialogueBoxes.Show("left", "First line.");
        var both = new DialogueBoxOptions { Placement = new Rectangle(8, 8, 140, 100), Anchor = DialogueAnchor.AtPoint(Vector3.Zero) };

        Assert.Throws<FormatException>(() => world.DialogueBoxes.Show("left", "[speed=-1]No[/speed]", new DialogueBoxOptions { AcceptsInput = false }));
        Assert.Throws<FormatException>(() => world.DialogueBoxes.Show("right", "[speed=-1]No[/speed]"));
        Assert.Throws<ArgumentException>(() => world.DialogueBoxes.Show("left", "Second line.", both));
        Assert.Throws<ArgumentException>(() => world.DialogueBoxes.DefaultOptions = both);
        Assert.Throws<ArgumentException>(() => world.DialogueBoxes.Show(" ", "Second line."));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DialogueBoxOptions { Placement = new Rectangle(8, 8, 0, 100) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new DialogueBoxOptions { CharactersPerSecond = float.NaN });

        Assert.Equal("First line.", box.LineTextForTests);
        Assert.True(box.AcceptsInput);
        Assert.Same(box, Assert.Single(Ui.Stack.Screens));
    }

    [Fact]
    public void Close_PlaysTheClosingAnimation_AndTheNameIsFreeAtOnce()
    {
        var world = Install("First");
        var options = new DialogueBoxOptions { CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.05 } };
        var box = world.DialogueBoxes.Show("left", "Line.", options);

        Assert.True(world.DialogueBoxes.Close("left"));
        Assert.True(box.IsClosing);
        Assert.Contains(box, Ui.Stack.Screens);
        Assert.Null(world.DialogueBoxes.Find("left"));
        Assert.False(world.DialogueBoxes.Close("left"));

        Ui.Frames(5);
        Assert.Empty(Ui.Stack.Screens);
        Assert.False(box.Presenter.IsOpen);
    }

    [Fact]
    public void ALineForABoxThatIsClosing_OpensANewOne()
    {
        var world = Install("First");
        var options = new DialogueBoxOptions { CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.05 } };
        var closing = world.DialogueBoxes.Show("left", "First line.", options);
        world.DialogueBoxes.Close("left");

        var box = world.DialogueBoxes.Show("left", "Second line.", options);
        Ui.Frames(5);

        Assert.NotSame(closing, box);
        Assert.Same(box, Assert.Single(Ui.Stack.Screens));
        Assert.Same(box, world.DialogueBoxes.Find("left"));
        Assert.Equal("Second line.", box.LineTextForTests);
    }

    [Fact]
    public void ABoxThatClosesItself_OrThatTheGameTakesOffItsView_IsForgotten()
    {
        var world = Install("First");
        var submitted = world.DialogueBoxes.Show("left", "Line.");
        var takenOff = world.DialogueBoxes.Show("right", "Line.");

        Assert.True(submitted.HandleSubmit());
        Ui.RemoveScreen(takenOff);

        Assert.Null(world.DialogueBoxes.Find("left"));
        Assert.Null(world.DialogueBoxes.Find("right"));
        Assert.False(takenOff.Presenter.IsOpen);
        Assert.Empty(Ui.Stack.Screens);
    }

    [Fact]
    public void AHandlerOfTheEnd_CanOpenABoxOfTheSameName()
    {
        var world = Install("First");
        var box = world.DialogueBoxes.Show("left", "First line.");
        DialogueScreen next = null;
        box.Closed += (_, _) => next = world.DialogueBoxes.Show("left", "Second line.");

        world.DialogueBoxes.Close("left");

        Assert.NotNull(next);
        Assert.NotSame(box, next);
        Assert.Same(next, world.DialogueBoxes.Find("left"));
        Assert.Same(next, Assert.Single(Ui.Stack.Screens));
    }

    [Fact]
    public void AWorldThatIsCleared_ClosesItsBoxesAtOnce_AndForgetsItsValues()
    {
        var world = Install("First");
        var ui = Ui;
        world.DialogueBoxes.Values.Set("clock", 12);
        var closing = world.DialogueBoxes.Show("left", "Line.", new DialogueBoxOptions { CloseAnimation = new DialogueWindowAnimation() });
        var box = world.DialogueBoxes.Show("right", "Line.", new DialogueBoxOptions { CloseAnimation = new DialogueWindowAnimation() });
        world.DialogueBoxes.Close("left");
        Assert.True(ui.BlocksPlayer);

        // A handler that opens a box again must not keep one on the screen of the next world.
        box.Presenter.PresentationChanged += (_, _) => world.DialogueBoxes.Show("right", "Again.");
        world.Clear();

        Assert.Empty(ui.Stack.Screens);
        Assert.Empty(ui.Desktop.Windows);
        Assert.False(ui.BlocksPlayer);
        Assert.Null(world.DialogueBoxes.Find("right"));
        Assert.False(world.DialogueBoxes.Values.TryGet("clock", out _));
        Assert.False(closing.Presenter.IsOpen);
        Assert.Null(world.DialogueBoxes.Show("right", "Again."));
        Assert.Contains("is cleared", _log.Warnings[^1]);
    }

    [Fact]
    public void AWorldThatSleepsThenResumes_ForgetsItsBoxes_KeepsItsValues_AndOpensAVisibleBoxAgain()
    {
        var world = Install("First");
        world.DialogueBoxes.Values.Set("clock", 61);
        var before = world.DialogueBoxes.Show("left", "Before: none.");
        world.Sleep();
        var other = Install("Other");

        Assert.Null(world.DialogueBoxes.Find("left"));
        Assert.False(before.Presenter.IsOpen);
        Assert.Empty(Ui.Stack.Screens);
        Assert.False(Ui.BlocksPlayer);

        // The view shows the other world.
        Assert.Null(world.DialogueBoxes.Show("left", "Not now."));
        Assert.Contains("'First'", Assert.Single(_log.Warnings));
        Assert.Empty(Ui.Stack.Screens);

        DialogueScreen after = null;
        _rig.Manager.WorldResumed += (_, _) => after = world.DialogueBoxes.Show("left", "[value=clock format=time/] left.");
        _rig.Manager.ResumeWorld(world);
        _rig.UpdateWorld();

        Assert.NotNull(after);
        Assert.NotSame(before, after);
        Assert.Same(after, Assert.Single(Ui.Stack.Screens));
        Assert.Contains(after.WindowForTests, Ui.Desktop.Windows);
        Assert.Contains("01:01", after.LineTextForTests);
        other.Clear();
        Assert.Same(after, world.DialogueBoxes.Find("left"));
    }

    [Fact]
    public void WithoutAViewOfTheGame_NoBoxOpens_AndAWarningSaysSo()
    {
        Assert.Null(new World { Name = "Alone" }.DialogueBoxes.Show("left", "Line."));
        Assert.Contains("'Alone'", Assert.Single(_log.Warnings));

        var world = Install("First");
        _rig.Manager.ViewManager.Clear();
        Assert.Null(world.DialogueBoxes.Show("left", "Line."));
        Assert.Contains("'First'", _log.Warnings[^1]);
        Assert.Null(world.DialogueBoxes.Find("left"));
    }

    [Fact]
    public void UnderTheEditor_NoBoxOpensOnAViewOfTheEditor()
    {
        var world = Install("First");
        _rig.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;

        Assert.Null(world.DialogueBoxes.Show("left", "Line."));

        Assert.Empty(Ui.Stack.Screens);
    }

    [Fact]
    public void WithoutAUIInputMapping_ABoxThatWaitsForKeys_WarnsOnce()
    {
        _rig.Set(typeof(CasaEngineGame), "<UIInputMapping>k__BackingField", null);
        var world = Install("First");

        world.DialogueBoxes.Show("quiet", "Line.", new DialogueBoxOptions { AcceptsInput = false });
        Assert.Empty(_log.Warnings);

        world.DialogueBoxes.Show("left", "Line.");
        world.DialogueBoxes.Show("left", "Next line.");
        world.DialogueBoxes.Show("right", "Line.");
        Assert.Contains("UIInputMapping", Assert.Single(_log.Warnings));
    }

    [Fact]
    public void ABoxOpenWhileThePlayerWalks_TakesNoFocus_AndLeavesTheArrows()
    {
        var world = Install("First");
        var devices = new Devices();
        var input = new InputComponent(_rig.Game);
        input.SetProviders(devices, devices, devices);
        var router = new InputRouter(_rig.Manager.ViewManager);
        router.AssignPlayer(PlayerIndex.One, _rig.Manager.ViewManager.ActiveView.Id);
        input.InputRouter = router;
        var player = new PlayerInput(new PlayerController { IsInputEnable = true }, input);
        world.DialogueBoxes.Show("left", "Walk on.", new DialogueBoxOptions { BlocksPlayer = false });

        for (int i = 0; i < 10; i++)
        {
            devices.Keyboard = i % 2 == 0 ? new KeyboardState(Keys.Right) : default;
            Ui.Frame(devices.Keyboard);
            input.Update(new GameTime(TimeSpan.FromMilliseconds(16 * i), TimeSpan.FromMilliseconds(16)));

            Assert.Null(Ui.Desktop.FocusedKeyboardHandler);
            Assert.Equal(i % 2 == 0, player.IsKeyPressed(Keys.Right));
        }

        world.DialogueBoxes.Show("left", "Stop.", new DialogueBoxOptions { BlocksPlayer = true });
        devices.Keyboard = new KeyboardState(Keys.Right);
        Ui.Frame(devices.Keyboard);
        input.Update(HeadlessGameRig.Time());
        Assert.False(player.IsKeyPressed(Keys.Right));
    }

    [Fact]
    public void AYarnRunner_PlaysInABox()
    {
        var world = Install("First");
        var box = world.DialogueBoxes.Show("left", string.Empty);
        var runner = new YarnDialogueRunner(box.Presenter);
        using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(box, runner);
        world.DialogueBoxes.Values.Set("clock", 5);

        YarnDialogueCompilationResult compiled = new YarnDialogueCompiler().CompileString(
            """
            title: Start
            ---
            First line.
            [value=clock/] left.
            ===
            """, "boxes.yarn");
        Assert.True(runner.Start(DialogueAsset.FromCompiledProgram("Boxes", "Start", compiled.ProgramBytes, compiled.LineTexts)));
        Assert.Equal("First line.", box.LineTextForTests);

        box.HandleSubmit();
        Assert.Contains("5", box.LineTextForTests);
        Assert.Same(box, world.DialogueBoxes.Find("left"));

        box.HandleSubmit();
        Assert.Null(world.DialogueBoxes.Find("left"));
        Assert.Empty(Ui.Stack.Screens);
    }

    [Theory]
    [InlineData("close")]
    [InlineData("closing animation")]
    [InlineData("taken off its view")]
    [InlineData("other world")]
    [InlineData("cleared world")]
    [InlineData("new box of the same name")]
    public void ARunnerWhoseBoxIsGone_Stops_AndItsEndIsToldOnce(string reason)
    {
        var world = Install("First");
        bool isAnimated = reason is "closing animation" or "new box of the same name";
        var box = world.DialogueBoxes.Show(
            "left", string.Empty, new DialogueBoxOptions { CloseAnimation = isAnimated ? new DialogueWindowAnimation { DurationSeconds = 0.05 } : null });
        var (runner, commands) = Play(box);
        var runningAtTheEnd = new List<bool>();
        box.Presenter.PresentationChanged += (_, e) =>
        {
            if (e.CurrentState == DialogueRuntimeState.Closed)
            {
                runningAtTheEnd.Add(runner.IsRunning);
            }
        };

        switch (reason)
        {
            case "close":
                world.DialogueBoxes.Close("left");
                break;
            case "closing animation":
                world.DialogueBoxes.Close("left");
                Ui.Frames(1);
                Assert.Equal("First line.", box.LineTextForTests);
                Ui.Frames(5);
                break;
            case "taken off its view":
                Ui.RemoveScreen(box);
                break;
            case "other world":
                Install("Other");
                break;
            case "cleared world":
                world.Clear();
                break;
            case "new box of the same name":
                world.DialogueBoxes.Close("left");
                Assert.NotSame(box, world.DialogueBoxes.Show("left", "Another line."));
                break;
        }

        Assert.False(runner.IsRunning);
        Assert.False(Assert.Single(runningAtTheEnd));
        Assert.False(runner.Continue());
        box.HandleSubmit();
        Assert.Empty(commands);
        Assert.Single(runningAtTheEnd);
    }

    [Theory]
    [InlineData("close")]
    [InlineData("other world")]
    [InlineData("cleared world")]
    public void ADialogueStartedByAHandlerOfTheEnd_OutlivesTheBox(string reason)
    {
        var world = Install("First");
        var box = world.DialogueBoxes.Show("left", string.Empty);
        var (runner, commands) = Play(box);
        DialogueAsset next = Compile();
        int ends = 0;
        box.Presenter.PresentationChanged += (_, e) =>
        {
            if (e.CurrentState == DialogueRuntimeState.Closed && ++ends == 1)
            {
                Assert.True(runner.Start(next));
            }
        };

        switch (reason)
        {
            case "close":
                world.DialogueBoxes.Close("left");
                break;
            case "other world":
                Install("Other");
                break;
            case "cleared world":
                world.Clear();
                break;
        }

        Assert.Equal(1, ends);
        Assert.True(runner.IsRunning);
        Assert.True(box.Presenter.IsOpen);
        Assert.Null(world.DialogueBoxes.Find("left"));
        Assert.True(runner.Continue());
        Assert.Equal(["one", "two"], commands);
        runner.Stop();
        Assert.Equal(2, ends);
    }

    [Fact]
    public void ACommandThatClosesTheBox_IsTheLastOne()
    {
        var world = Install("First");
        var box = world.DialogueBoxes.Show("left", string.Empty);
        var (runner, commands) = Play(box);
        runner.RemoveCommandHandler("mark");
        runner.AddCommandHandler("mark", arguments =>
        {
            commands.Add(arguments[0]);
            world.DialogueBoxes.Close("left");
        });

        box.HandleSubmit();

        Assert.Equal("one", Assert.Single(commands));
        Assert.False(runner.IsRunning);
        Assert.Empty(Ui.Stack.Screens);
    }

    [Fact]
    public void ARunnerWhoseBoxShowsAnotherLine_OrIsUnderAnother_GoesOn()
    {
        var world = Install("First");
        var box = world.DialogueBoxes.Show("left", string.Empty);
        var (runner, commands) = Play(box);

        world.DialogueBoxes.Show("left", "A line of the game.");
        world.DialogueBoxes.Show("right", "Another box.");
        world.DialogueBoxes.Close("right");
        Ui.Frames(3);
        Assert.True(runner.IsRunning);

        box.HandleSubmit();
        Assert.Equal(["one", "two"], commands);
        Assert.Equal("Second line.", box.LineTextForTests);
    }

    [Fact]
    public void ABoxWhosePushFails_IsNotLeftOnTheView()
    {
        var world = Install("First");
        Ui.FailsAfterPush = true;

        Assert.Throws<InvalidOperationException>(() => world.DialogueBoxes.Show("left", "Line."));

        Assert.Empty(Ui.Stack.Screens);
        Assert.Empty(Ui.Desktop.Windows);
        Assert.False(Ui.BlocksPlayer);
        Assert.Null(world.DialogueBoxes.Find("left"));

        Ui.FailsAfterPush = false;
        var box = world.DialogueBoxes.Show("left", "Line.");
        Assert.Same(box, Assert.Single(Ui.Stack.Screens));
    }

    [Fact]
    public void AScript_OpensAndClosesBoxes_DuringTheUpdateOfTheWorld()
    {
        var script = new Hook();
        var world = HeadlessGameRig.NewWorld("First", "Camera");
        world.AddEntity(new Entity { Name = "Script", RootComponent = script });
        Install(world);
        script.OnUpdate = () => world.DialogueBoxes.Show("left", "Line.");
        _rig.UpdateWorld();
        Ui.Frames(2);
        var box = Assert.IsType<DialogueScreen>(Assert.Single(Ui.Stack.Screens));

        script.OnUpdate = () =>
        {
            world.DialogueBoxes.Close("left");
            world.DialogueBoxes.Show("right", "Line.");
        };
        _rig.UpdateWorld();
        Ui.Frames(2);

        Assert.NotSame(box, Assert.Single(Ui.Stack.Screens));
        Assert.Null(world.DialogueBoxes.Find("left"));
        Assert.Same(Ui.Stack.Top, world.DialogueBoxes.Find("right"));
    }

    [Fact]
    public void AHandlerOfABox_OpensAndClosesBoxes_DuringTheUpdateOfTheInterface()
    {
        var world = Install("First");
        var first = world.DialogueBoxes.Show("left", "A line.", new DialogueBoxOptions { CharactersPerSecond = 1000f });
        var second = world.DialogueBoxes.Show("right", "A line that is typed slowly.", new DialogueBoxOptions { CharactersPerSecond = 10f });
        first.RevealCompleted += (_, _) =>
        {
            world.DialogueBoxes.Close("left");
            world.DialogueBoxes.Show("middle", "Line.");
        };

        Ui.Frames(20);

        Assert.Equal(new IUIScreen[] { second, world.DialogueBoxes.Find("middle") }, Ui.Stack.Screens);
        Assert.True(second.VisibleCharacterLimitForTests > 0);
    }

    // ---- helpers ----

    /// <summary>Plays a dialogue in the box: a line, two commands, a line.</summary>
    private static (YarnDialogueRunner Runner, List<string> Commands) Play(DialogueScreen box)
    {
        var commands = new List<string>();
        var runner = new YarnDialogueRunner(box.Presenter);
        runner.AddCommandHandler("mark", arguments => commands.Add(arguments[0]));
        DialogueScreenYarnBinding.ContinueWith(box, runner);
        Assert.True(runner.Start(Compile()));
        Assert.True(runner.IsRunning);
        return (runner, commands);
    }

    private static DialogueAsset Compile()
    {
        YarnDialogueCompilationResult compiled = new YarnDialogueCompiler().CompileString(
            """
            title: Start
            ---
            First line.
            <<mark one>>
            <<mark two>>
            Second line.
            ===
            """, "boxes.yarn");
        return DialogueAsset.FromCompiledProgram("Boxes", "Start", compiled.ProgramBytes, compiled.LineTexts);
    }

    private World Install(string name)
    {
        var world = HeadlessGameRig.NewWorld(name, "Camera");
        Install(world);
        return world;
    }

    private void Install(World world)
    {
        _rig.Manager.SetWorldToLoad(world);
        _rig.UpdateWorld();
    }

    private static string FontOf(DialogueScreen screen)
        => screen.WindowForTests.TryGetElementByName("lblLine", out MGTextBlock line) ? line.FontFamily : null;

    /// <summary>A component that runs a delegate in the update of its world.</summary>
    private sealed class Hook : TransformComponent
    {
        public Action OnUpdate { get; set; }

        public override void Update(float elapsedTime)
        {
            base.Update(elapsedTime);
            OnUpdate?.Invoke();
        }
    }

    /// <summary>The interface of a view as <see cref="UIRoot"/> makes it, without a graphics device.</summary>
    internal sealed class FakeUi : IUIViewRuntime
    {
        private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
        private int _frame;
        private ButtonState _left = ButtonState.Released;

        public FakeUi()
        {
            (Desktop, _runtime) = HeadlessUiTestHarness.NewDesktop();
            Stack = new ScreenStack(null, Desktop);
        }

        public MGDesktop Desktop { get; }
        public ScreenStack Stack { get; }

        /// <summary>Outside the view until a test moves it.</summary>
        public Point Mouse { get; set; } = new(-100, -100);

        /// <summary>A push throws once the screen is on the stack.</summary>
        public bool FailsAfterPush { get; set; }

        public bool IsPointerOverUI => false;
        public bool IsPointerCaptured => false;
        public bool IsKeyboardCaptured => UIRoot.IsKeyboardCapturedBy(Desktop);
        public bool HasModalInput => Stack.HasModalInput;
        public bool BlocksPlayer => Stack.BlocksPlayer;
        public UIViewInputState InputState => new(false, false, IsKeyboardCaptured, HasModalInput);
        public UIViewMetrics Metrics { get; private set; } = new(new Point(1, 1), new Point(1, 1), 1.0f, Rectangle.Empty);

        /// <summary>Presses and releases the left button on an element, then takes the mouse away.</summary>
        public void Click(MGElement element)
        {
            Mouse = element.LayoutBounds.Center;
            Frames(2);
            _left = ButtonState.Pressed;
            Frame(default);
            _left = ButtonState.Released;
            Frame(default);
            Mouse = new Point(-100, -100);
            Frames(2);
        }

        public void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Frame(default);
            }
        }

        public void Frame(KeyboardState keyboard)
        {
            _frame++;
            var total = TimeSpan.FromMilliseconds(16 * _frame);
            _runtime.ApplyFrame(new UpdateBaseArgs(
                total,
                TimeSpan.FromMilliseconds(16),
                new MouseState(Mouse.X, Mouse.Y, 0, _left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                keyboard));
            UIRoot.RunFrame(Desktop, null, Stack, new GameTime(total, TimeSpan.FromMilliseconds(16)));
        }

        public void Update(GameTime gameTime)
        {
        }

        public void Draw()
        {
        }

        public void UpdateMetrics(UIViewMetrics metrics) => Metrics = metrics;

        public void PushScreen(IUIScreen screen)
        {
            // What ScreenStack.Push does with a UIRoot.
            Desktop.Windows.Add(((XamlUIScreenBase)screen).BuildWindow(Desktop));
            Stack.PushBuilt(screen);
            if (FailsAfterPush)
            {
                throw new InvalidOperationException("The push fails.");
            }

            screen.Show();
        }

        public IUIScreen PopScreen() => Stack.Pop();

        public void RemoveScreen(IUIScreen screen) => Stack.Remove(screen);

        // As UIRoot.Dispose.
        public void Dispose() => Stack.CloseView();
    }

    private sealed class Devices : IKeyboardStateProvider, IMouseStateProvider, IGamePadStateProvider
    {
        public KeyboardState Keyboard { get; set; }

        KeyboardState IKeyboardStateProvider.GetState() => Keyboard;

        MouseState IMouseStateProvider.GetState() => default;

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone) => default;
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
