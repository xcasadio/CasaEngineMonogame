using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UserSettings;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.UserSettings;

/// <summary>The gamepad buttons a player chooses, a setting of the type <c>input_bindings</c> (ADR-0398).</summary>
public class InputBindingSettingTests
{
    internal const string Player1 = "input.player1";
    internal const string Player2 = "input.player2";

    /// <summary>Two players with Attack on A, Guard on B and Jump on X (a fixed key too), all three rebindable; Start is not.</summary>
    internal sealed class Rig : IGamePadStateProvider
    {
        private readonly KeyboardManager _keyboard = new();
        private readonly MouseManager _mouse = new();
        private readonly GamePadManager _gamePads = new();
        private readonly InputMappingManager _shared = new();

        public Rig(Func<ButtonsMapping>? mapping = null)
        {
            Mappings = new PlayerInputMappings(_shared);
            Mappings.Load(mapping ?? Mapping);
            One = Input(PlayerIndex.One);
            Two = Input(PlayerIndex.Two);
            Service.Start(Declaration(), null, null, Mappings);
            Service.SettingChanged += Changes.Add;
        }

        public Buttons[] Held { get; } = new Buttons[4];
        public PlayerInputMappings Mappings { get; }
        public UserSettingsService Service { get; } = new();
        public List<string> Changes { get; } = new();
        public PlayerInput One { get; }
        public PlayerInput Two { get; }

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone)
            => new(Vector2.Zero, Vector2.Zero, 0f, 0f, Held[(int)playerIndex]);

        public void Step(params Keys[] keys)
        {
            _gamePads.Update(this, 1f / 60f);
            _keyboard.Update(new KeyboardState(keys));
            Mappings.Update(_keyboard, _mouse, _gamePads, 1d / 60d);
        }

        /// <summary>Releases everything, then presses one button on the first pad.</summary>
        public string PressedByOne(Buttons button)
        {
            Held[0] = 0;
            Step();
            Held[0] = button;
            Step();
            return Pressed(One);
        }

        public static string Pressed(PlayerInput input)
            => string.Join(" ", new[] { "Attack", "Guard", "Jump", "Start" }.Where(input.IsActionPressed));

        private PlayerInput Input(PlayerIndex player)
            => new(new PlayerController { Player = new LocalPlayer { ControllerId = player } }, _keyboard, _mouse, _gamePads, _shared, () => null!, Mappings);
    }

    internal static UserSettingsAsset Declaration()
    {
        var asset = new UserSettingsAsset();
        asset.Add(UserSettingDefinition.InputBindings(Player1, 1, new[] { "Attack", "Guard", "Jump" }));
        asset.Add(UserSettingDefinition.InputBindings(Player2, 2, new[] { "Attack", "Guard", "Jump" }));
        asset.Add(UserSettingDefinition.Boolean("game.hints", true));
        return asset;
    }

    internal static ButtonsMapping Mapping() => Mapping(Buttons.A, Buttons.B, Buttons.X);

    internal static ButtonsMapping Mapping(Buttons attack, Buttons guard, Buttons jump)
    {
        var mapping = new ButtonsMapping { Name = "game" };
        mapping.Buttons.Add(Action("Attack", new KeyButton(attack), new KeyButton()));
        mapping.Buttons.Add(Action("Guard", new KeyButton(guard), new KeyButton()));
        mapping.Buttons.Add(Action("Jump", new KeyButton(Keys.Space), new KeyButton(jump)));
        mapping.Buttons.Add(Action("Start", new KeyButton(Buttons.Start), new KeyButton()));
        return mapping;
    }

    private static InputMapping Action(string name, KeyButton first, KeyButton second)
        => new() { Name = name, KeyButton = first, AlternativeKeyButton = second };

    [Fact]
    public void ASwap_ExchangesTheTwoActions_OfThatPlayerOnly()
    {
        var rig = new Rig();

        rig.Service.SwapButtons(Player1, "Attack", "Guard");

        Assert.Equal("Guard", rig.PressedByOne(Buttons.A));
        Assert.Equal("Attack", rig.PressedByOne(Buttons.B));
        Assert.Equal("Jump", rig.PressedByOne(Buttons.X));
        Assert.Equal("Start", rig.PressedByOne(Buttons.Start));
        Assert.Equal((Buttons.B, Buttons.A, Buttons.X), (Button("Attack"), Button("Guard"), Button("Jump")));
        Assert.Equal(new[] { Player1 }, rig.Changes);

        rig.Held[1] = Buttons.A;
        rig.Step();
        Assert.Equal("Attack", Rig.Pressed(rig.Two));

        Buttons Button(string action) => rig.Service.GetButton(Player1, action);
    }

    [Fact]
    public void AButtonStillHeld_PressesItsNewAction_OnlyAfterANewPress()
    {
        var rig = new Rig();
        Assert.Equal("Attack", rig.PressedByOne(Buttons.A));

        rig.Service.SwapButtons(Player1, "Attack", "Guard");
        for (int i = 0; i < 3; i++)
        {
            rig.Step();
            Assert.Equal("", Rig.Pressed(rig.One));
        }

        // The other button is free: it acts at its first press.
        rig.Held[0] = Buttons.A | Buttons.B;
        rig.Step();
        Assert.Equal("Attack", Rig.Pressed(rig.One));
        Assert.True(rig.One.IsActionJustPressed("Attack"));

        rig.Held[0] = 0;
        rig.Step();
        rig.Held[0] = Buttons.A;
        rig.Step();
        Assert.True(rig.One.IsActionJustPressed("Guard"));
        rig.Step();
        Assert.True(rig.One.IsActionPressed("Guard"));
        Assert.False(rig.One.IsActionJustPressed("Guard"));
    }

    [Fact]
    public void WhileTheButtonWaits_TheKeyOfTheActionStillWorks_AndTheReleaseIsSeen()
    {
        var rig = new Rig();
        rig.PressedByOne(Buttons.A);
        rig.Service.SwapButtons(Player1, "Attack", "Jump");

        rig.Step(Keys.Space);
        Assert.Equal("Jump", Rig.Pressed(rig.One));

        // The button is released and pressed again while the key is held; then only the button stays.
        rig.Held[0] = 0;
        rig.Step(Keys.Space);
        rig.Held[0] = Buttons.A;
        rig.Step(Keys.Space);
        rig.Step();
        Assert.Equal("Jump", Rig.Pressed(rig.One));
    }

    [Fact]
    public void Reset_GivesOnePlayerTheButtonsOfTheAsset()
    {
        var rig = new Rig();
        rig.Service.SwapButtons(Player1, "Attack", "Guard");
        rig.Service.SwapButtons(Player1, "Guard", "Jump");
        rig.Service.SwapButtons(Player2, "Attack", "Guard");
        rig.Changes.Clear();

        rig.Service.Reset(Player1);

        Assert.Equal("Attack", rig.PressedByOne(Buttons.A));
        Assert.Equal("Guard", rig.PressedByOne(Buttons.B));
        Assert.Equal("Jump", rig.PressedByOne(Buttons.X));
        Assert.Equal(Buttons.B, rig.Service.GetButton(Player2, "Attack"));
        Assert.Equal(new[] { Player1 }, rig.Changes);

        rig.Service.Reset(Player1);
        rig.Service.ResetAll();
        Assert.Equal(new[] { Player1, Player2 }, rig.Changes);
        Assert.Equal(Buttons.A, rig.Service.GetButton(Player2, "Attack"));
    }

    [Fact]
    public void AWrongCall_Throws_AndChangesNothing()
    {
        var rig = new Rig();

        Assert.Contains("'Start'", Assert.Throws<ArgumentException>(() => rig.Service.SwapButtons(Player1, "Attack", "Start")).Message);
        Assert.Throws<ArgumentException>(() => rig.Service.SwapButtons("game.hints", "Attack", "Guard"));
        Assert.Throws<ArgumentException>(() => rig.Service.GetButton("nope", "Attack"));
        Assert.Throws<ArgumentException>(() => rig.Service.GetValue(Player1));
        Assert.Throws<ArgumentException>(() => rig.Service.SetValue(Player1, "A"));
        Assert.Throws<ArgumentException>(() => rig.Service.GetBoolean(Player1));
        rig.Service.SwapButtons(Player1, "Attack", "Attack");

        Assert.Empty(rig.Changes);
        Assert.Equal(Buttons.A, rig.Service.GetButton(Player1, "Attack"));
    }

    public static TheoryData<string, string, string> Refusals => new()
    {
        { "same button", "'Attack' and 'Guard'", "have the same button A" },
        { "missing", "'Guard'", "has no action" },
        { "axis", "'Guard'", "is an axis" },
        { "no button", "'Guard'", "but has none" },
        { "two buttons", "'Guard'", "but has two" },
        { "combined", "'Guard'", "which is not one button" },
        { "no mapping", "PlayerInputMapping", "needs a project" },
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public void ADeclarationThatDoesNotFitTheMapping_IsRefused_AndKeepsTheSettingsBefore(string defect, string named, string reason)
    {
        var mappings = new PlayerInputMappings(new InputMappingManager());
        if (defect != "no mapping")
        {
            mappings.Load(() => Broken(defect));
        }

        var service = new UserSettingsService();
        var before = new UserSettingsAsset();
        before.Add(UserSettingDefinition.Boolean("before", false));
        service.Start(before, null);

        var error = Assert.Throws<InvalidDataException>(() => service.Start(Declaration(), null, null, mappings));

        Assert.Contains($"'{Player1}'", error.Message);
        Assert.Contains(named, error.Message);
        Assert.Contains(reason, error.Message);
        Assert.True(service.IsDeclared("before"));
    }

    private static ButtonsMapping Broken(string defect)
    {
        var mapping = Mapping();
        var guard = mapping.Buttons[1];
        switch (defect)
        {
            case "same button": guard.KeyButton = new KeyButton(Buttons.A); break;
            case "missing": mapping.Buttons.Remove(guard); break;
            case "axis": guard.ButtonBehavior = ButtonBehaviors.AnalogInput; break;
            case "no button": guard.KeyButton = new KeyButton(Keys.G); break;
            case "two buttons": guard.AlternativeKeyButton = new KeyButton(Buttons.Y); break;
            case "combined": guard.KeyButton = new KeyButton(Buttons.B | Buttons.Y); break;
        }

        return mapping;
    }

    [Fact]
    public void ReadingAnAction_AllocatesNothing()
    {
        var rig = new Rig();
        rig.Service.SwapButtons(Player1, "Attack", "Guard");
        rig.PressedByOne(Buttons.A);
        int pressed = Read();

        var before = AllocationWindow.Start();

        for (int i = 0; i < 1000; i++)
        {
            pressed += Read();
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.True(pressed > 0);

        int Read()
            => (rig.One.IsActionPressed("Guard") ? 1 : 0) + (rig.One.IsActionJustPressed("Guard") ? 1 : 0) + (int)rig.One.GetActionValue("Guard")
               + (rig.Service.GetButton(Player1, "Guard") == Buttons.A ? 1 : 0);
    }
}
