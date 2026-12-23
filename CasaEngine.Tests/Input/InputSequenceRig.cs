using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Tests.Input;

/// <summary>Four players on four gamepads, driven by dated presses at a chosen frame rate.</summary>
internal sealed class InputSequenceRig
{
    public const Buttons Up = Buttons.DPadUp;
    public const Buttons Down = Buttons.DPadDown;
    public const Buttons Left = Buttons.DPadLeft;
    public const Buttons Right = Buttons.DPadRight;
    public const Buttons Attack = Buttons.A;
    public const Buttons Guard = Buttons.B;

    /// <summary>The frame rates every rule is checked at.</summary>
    public static readonly int[] Rates = { 30, 60, 144 };

    public sealed class PadStates : IGamePadStateProvider
    {
        public Buttons[] Held { get; } = new Buttons[4];

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone)
        {
            Buttons held = Held[(int)playerIndex];
            var leftStick = new Vector2(
                ((held & Buttons.LeftThumbstickRight) != 0 ? 1f : 0f) - ((held & Buttons.LeftThumbstickLeft) != 0 ? 1f : 0f),
                ((held & Buttons.LeftThumbstickUp) != 0 ? 1f : 0f) - ((held & Buttons.LeftThumbstickDown) != 0 ? 1f : 0f));
            return new GamePadState(leftStick, Vector2.Zero, 0f, 0f, held);
        }
    }

    private readonly KeyboardManager _keyboard = new();
    private readonly MouseManager _mouse = new();
    private readonly GamePadManager _gamePads = new();
    private readonly PadStates _pads = new();
    private readonly double _step;

    public InputSequenceRig(int framesPerSecond, params InputSequence[] sequences)
    {
        _step = 1d / framesPerSecond;
        Shared = new InputMappingManager();
        Mappings = new PlayerInputMappings(Shared);
        Mappings.Load(() => Mapping(sequences));
        for (int player = 0; player < Controllers.Length; player++)
        {
            CreateFacade(player);
        }

        Step();
    }

    /// <summary>What a world does for a player when it begins play.</summary>
    public void CreateFacade(int player)
    {
        Controllers[player] = new PlayerController { Player = new LocalPlayer { ControllerId = (PlayerIndex)player } };
        Players[player] = new PlayerInput(Controllers[player], _keyboard, _mouse, _gamePads, Shared, () => null!, Mappings);
    }

    public InputMappingManager Shared { get; }
    public PlayerInputMappings Mappings { get; }
    public PlayerController[] Controllers { get; } = new PlayerController[4];
    public PlayerInput[] Players { get; } = new PlayerInput[4];
    public bool IsWindowActive { get; set; } = true;
    public PlayerInput Input => Players[0];
    public Buttons[] Held => _pads.Held;

    public static ButtonsMapping Mapping(params InputSequence[] sequences)
    {
        var mapping = new ButtonsMapping { Name = "game", Directions = new InputDirections("Up", "Down", "Left", "Right") };
        foreach (var (name, button) in new[] { ("Up", Up), ("Down", Down), ("Left", Left), ("Right", Right), ("Attack", Attack), ("Guard", Guard) })
        {
            mapping.Buttons.Add(new InputMapping { Name = name, KeyButton = new KeyButton(button), AlternativeKeyButton = new KeyButton() });
        }

        mapping.Sequences.AddRange(sequences);
        InputSequenceValidator.ThrowIfInvalid(mapping);
        return mapping;
    }

    public void Step()
    {
        _gamePads.Update(_pads, (float)_step);
        _keyboard.Update(new KeyboardState());
        Shared.Update(_keyboard, _mouse, _gamePads);
        Mappings.Update(_keyboard, _mouse, _gamePads, _step, IsWindowActive);
    }

    public void Hold(Buttons buttons, double seconds)
    {
        Held[0] = buttons;
        for (int i = 0; i < (int)Math.Round(seconds / _step); i++)
        {
            Step();
        }
    }

    /// <summary>
    /// Plays the changes of the held buttons of player one at their times, then 0.5 s of nothing new. Returns the sequences
    /// completed, in order, separated by spaces; those of the same update are in the order of <paramref name="names"/>.
    /// </summary>
    public string Play(string[] names, params (double Time, Buttons Held)[] changes)
    {
        var completed = new List<string>();
        int next = 0;
        double end = changes[^1].Time + 0.5;
        for (int frame = 0; frame * _step <= end; frame++)
        {
            while (next < changes.Length && changes[next].Time <= frame * _step + 1e-9)
            {
                Held[0] = changes[next++].Held;
            }

            Step();
            completed.AddRange(names.Where(name => Input.IsActionJustPressed(name)));
        }

        return string.Join(' ', completed);
    }

    /// <summary>Short presses of 0.05 s, one after the other.</summary>
    public static (double, Buttons)[] Taps(params (double Time, Buttons Button)[] taps)
        => taps.SelectMany(tap => new[] { (tap.Time, tap.Button), (tap.Time + 0.05, (Buttons)0) }).ToArray();
}
