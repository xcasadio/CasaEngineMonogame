using CasaEngine.Tests.UserSettings;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The animations two rows play when their buttons are exchanged (ADR-0398).</summary>
public sealed partial class DataDrivenScreenInputBindingRowsTests
{
    [Theory]
    [InlineData("leave_animation", "nothing", "names 'nothing' as its 'leave_animation', which 'ui_animations' does not declare")]
    [InlineData("enter_animation", "nothing", "names 'nothing' as its 'enter_animation', which 'ui_animations' does not declare")]
    [InlineData("leave_animation", "endless", "names 'endless' as its 'leave_animation', which never ends")]
    [InlineData("enter_animation", "endlessPart", "names 'endlessPart' as its 'enter_animation', which never ends")]
    [InlineData("leave_animation", "ends", "names 'ends' as its 'leave_animation', which has a 'completed_command'")]
    [InlineData("enter_animation", "leaveA", "the row 'rowX', which names an animation of another row")]
    public void AWrongAnimation_FailsTheLoad(string field, string name, string expected)
    {
        var envelope = Animated();
        ((JArray)envelope["ui_animations"]!).Add(JObject.Parse("""
            { "name": "endless", "animation": { "version": 1, "root": { "kind": "Property", "element": "imgX", "path": "Opacity", "valueType": "Single", "duration": "00:00:01", "to": "0", "repeatForever": true } } }
            """));
        ((JArray)envelope["ui_animations"]).Add(JObject.Parse("""
            { "name": "endlessPart", "animation": { "version": 1, "root": { "kind": "Storyboard", "children": [
              { "kind": "Property", "element": "imgX", "path": "Opacity", "valueType": "Single", "duration": "00:00:01", "to": "0", "repeatForever": true } ] } } }
            """));
        var ends = Fade("ends", "imgX", 0.1, 0);
        ends["completed_command"] = "Back";
        ((JArray)envelope["ui_animations"]).Add(ends);
        envelope["input_binding_rows"]!["rows"]![2]![field] = name;

        string error = LoadFails(envelope);

        Assert.Contains("menu.uiscreen", error);
        Assert.Contains(expected, error);
    }

    // Leave takes 0.2 s for A and 0.1 s for B, enter 0.1 s for A and 0.2 s for B: 0.4 s in all.
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    public void AnExchange_ChangesTheImagesBetweenTheTwoAnimations_AtTheSameTimeAtAnyFrameRate(int framesPerSecond)
    {
        var screen = Open(Animated());
        Tap(Keys.Z);
        _step = TimeSpan.FromSeconds(1.0 / framesPerSecond);

        Frames(1, Keys.Z);
        var start = _now;
        Assert.Equal("", Held(screen));

        // The game has its new buttons at once.
        Assert.Equal(new[] { InputBindingSettingTests.Player1 }, _player.Changes);
        double changed = -1;
        double ended = -1;

        for (int i = 0; i < framesPerSecond && ended < 0; i++)
        {
            Assert.True(screen.IsCommandSuspended);
            Assert.Equal(changed < 0 ? "attack guard jump" : "guard attack jump", Shown(screen));
            Frames(1);

            if (changed < 0 && Shown(screen) != "attack guard jump")
            {
                changed = (_now - start).TotalSeconds;
                Assert.Equal(0f, Element(screen, "imgA").Opacity);
                Assert.Equal(0f, Element(screen, "imgB").Opacity);
            }

            if (!screen.IsCommandSuspended)
            {
                ended = (_now - start).TotalSeconds;
            }
        }

        double frame = _step.TotalSeconds;
        Assert.InRange(changed, 0.2 - 0.0001, 0.2 + frame + 0.0001);
        Assert.InRange(ended, 0.4 - 0.0001, 0.4 + 2 * frame + 0.0001);
        Assert.Equal("guard attack jump", Shown(screen));
        Assert.Equal(1f, Element(screen, "imgA").Opacity);
        Assert.Equal(1f, Element(screen, "imgB").Opacity);
        Assert.Equal("rowB", Focused());
    }

    [Fact]
    public void NoInput_IsReadUntilTheExchangeEnds()
    {
        var envelope = Animated();
        envelope["cancel_command"] = "Back";
        envelope["hide_focus_markers_while_blocked"] = true;
        envelope["focus_markers"] = JArray.Parse("""[ { "element": "rowB", "marker": "focusOn" } ]""");
        var screen = Open(envelope);
        Tap(Keys.Z);
        Frames(1);
        Assert.Equal(Visibility.Visible, Element(screen, "focusOn").Visibility);
        Tap(Keys.Z);

        Assert.Equal(Visibility.Hidden, Element(screen, "focusOn").Visibility);
        Assert.True(_stack.IsNavigationSuspended);
        Tap(Keys.Down);
        Tap(Keys.X);
        Tap(Keys.Z);
        Click(screen, "back");
        Click(screen, "rowX");
        Assert.True(screen.IsCommandSuspended);

        // The confirm still held when the exchange ends does not take the row.
        Frames(60, Keys.Z);

        Assert.False(screen.IsCommandSuspended);
        Assert.Equal(Visibility.Visible, Element(screen, "focusOn").Visibility);
        Assert.Equal("rowB", Focused());
        Assert.Equal("", Held(screen));
        Assert.Empty(_calls);
        Assert.Single(_player.Changes);

        Frames(1);
        Tap(Keys.Z);
        Assert.Equal("heldB", Held(screen));
    }

    [Fact]
    public void TwoRowsWithoutAnimation_ChangeAtOnce_EvenWhenAnotherRowHasSome()
    {
        var envelope = Animated();
        ((JObject)envelope["input_binding_rows"]!["rows"]![0]!).Remove("leave_animation");
        ((JObject)envelope["input_binding_rows"]["rows"][0]).Remove("enter_animation");
        var screen = Open(envelope);
        Tap(Keys.Z);

        Click(screen, "rowX");

        Assert.False(screen.IsCommandSuspended);
        Assert.Equal("jump guard attack", Shown(screen));
    }

    [Fact]
    public void AScreenClosedDuringAnExchange_KeepsItsNewButtons_AndLeavesNothingBehind()
    {
        var screen = Open(Animated());
        Tap(Keys.Z);
        Tap(Keys.Z);
        Assert.True(screen.IsCommandSuspended);

        Close(screen);
        Open(Envelope(Rows()));
        Frames(60);

        Assert.Equal(Buttons.B, _player.Service.GetButton(InputBindingSettingTests.Player1, "Attack"));
        Assert.False(_stack.IsNavigationSuspended);
    }

    [Fact]
    public void AResetDuringTheLeave_ShowsItsButtonsOnceTheRowsLeft()
    {
        var screen = Open(Animated());
        Tap(Keys.Z);
        Tap(Keys.Z);

        _player.Service.Reset(InputBindingSettingTests.Player1);
        _player.Service.SwapButtons(InputBindingSettingTests.Player1, "Guard", "Jump");
        Assert.Equal("attack guard jump", Shown(screen));
        Frames(60);

        Assert.False(screen.IsCommandSuspended);
        Assert.Equal("attack jump guard", Shown(screen));
    }

    /// <summary>
    /// The screen drops a reset clicked while the exchange plays. Only one clicked on the very frame of the confirm runs: the
    /// exchange has begun, and ends on the buttons of the asset.
    /// </summary>
    [Theory]
    [InlineData(true, "attack guard jump")]
    [InlineData(false, "guard attack jump")]
    public void AResetOfTheScreenDuringAnExchange_LetsTheAnimationsEnd(bool isOnTheFrameOfTheConfirm, string expected)
    {
        var envelope = Animated();
        envelope["ui_commands"] = Resetting(InputBindingSettingTests.Player1)["ui_commands"];
        var screen = Open(envelope);
        Tap(Keys.Z);

        Assert.True(((MGButton)Element(screen, "rowB")).TryHandleNavigationAction(UINavigationAction.Submit));
        Frames(isOnTheFrameOfTheConfirm ? 0 : 1);
        Click(screen, "back");

        Assert.True(screen.IsCommandSuspended);
        Assert.Equal("", Held(screen));
        Assert.Equal("attack guard jump", Shown(screen));
        Frames(60);

        Assert.False(screen.IsCommandSuspended);
        Assert.Equal(expected, Shown(screen));
        Assert.Equal(1f, Element(screen, "imgA").Opacity);
        Assert.Equal(1f, Element(screen, "imgB").Opacity);
        Assert.Equal(isOnTheFrameOfTheConfirm ? Buttons.A : Buttons.B, _player.Service.GetButton(InputBindingSettingTests.Player1, "Attack"));
    }

    [Fact]
    public void AResetByTheGameWhileARowIsTaken_ShowsItsButtons_AndTheExchangeStartsFromThem()
    {
        var screen = Open(Envelope(Rows()));
        _player.Service.SwapButtons(InputBindingSettingTests.Player1, "Attack", "Jump");
        Tap(Keys.Z);

        _player.Service.Reset(InputBindingSettingTests.Player1);
        Assert.Equal("attack guard jump", Shown(screen));
        Assert.Equal("heldA", Held(screen));
        Tap(Keys.Z);

        Assert.Equal("guard attack jump", Shown(screen));
    }

    [Fact]
    public void AModalScreenOpenedByTheGameDuringAnExchange_OnlyDelaysItsEnd()
    {
        var below = Open(Animated());
        Tap(Keys.Z);
        Tap(Keys.Z);
        var modal = Envelope(Rows());
        modal["is_modal"] = true;
        var above = Open(modal);
        Frames(60);
        Assert.False(_stack.IsNavigationSuspended);
        Assert.Equal("attack guard jump", Shown(below));

        Close(above);
        Frames(60);

        Assert.False(below.IsCommandSuspended);
        Assert.Equal("guard attack jump", Shown(below));
    }

    [Fact]
    public void AScreenWithRows_AllocatesNothingOfItsOwnPerFrame()
    {
        var screen = Open(Animated());
        var time = new Microsoft.Xna.Framework.GameTime(_now, _step);
        for (int i = 0; i < 10; i++)
        {
            screen.Update(time);
        }

        long allocated = AllocationWindow.Start();
        for (int i = 0; i < 120; i++)
        {
            screen.Update(time);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - allocated);
    }

    /// <summary>The rows A and B leave and enter with a fade of their image; the row X has no animation.</summary>
    private static JObject Animated()
    {
        var envelope = Envelope(Rows());
        envelope["ui_animations"] = new JArray(
            Fade("leaveA", "imgA", 0.2, 0), Fade("enterA", "imgA", 0.1, 1), Fade("leaveB", "imgB", 0.1, 0), Fade("enterB", "imgB", 0.2, 1));
        var rows = envelope["input_binding_rows"]!["rows"]!;
        rows[0]!["leave_animation"] = "leaveA";
        rows[0]["enter_animation"] = "enterA";
        rows[1]!["leave_animation"] = "leaveB";
        rows[1]["enter_animation"] = "enterB";
        return envelope;
    }

    private static JObject Fade(string name, string element, double seconds, int to) => new()
    {
        ["name"] = name,
        ["animation"] = new JObject
        {
            ["version"] = 1,
            ["root"] = new JObject
            {
                ["kind"] = "Property",
                ["element"] = element,
                ["path"] = "Opacity",
                ["valueType"] = "Single",
                ["duration"] = TimeSpan.FromSeconds(seconds).ToString("c"),
                ["to"] = to.ToString(),
            },
        },
    };
}
