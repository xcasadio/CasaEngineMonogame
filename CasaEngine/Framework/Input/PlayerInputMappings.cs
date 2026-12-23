using CasaEngine.Core.Logging;
using CasaEngine.Engine.Input;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Input;

/// <summary>
/// The gameplay actions of each player (ADR-0398): one copy per player of the mapping named by
/// <see cref="Configuration.Project.ProjectSettings.PlayerInputMapping"/>, each read on the gamepad of its player. Empty when
/// the project names none; <see cref="PlayerInput"/> then reads the shared <see cref="InputMappingManager"/> alone.
/// </summary>
public sealed class PlayerInputMappings
{
    /// <summary>The number of players that have a copy, one per gamepad index.</summary>
    public const int PlayerCount = 4;

    private readonly InputMappingManager _shared;
    private ButtonsMapping[] _copies = Array.Empty<ButtonsMapping>();
    private InputSequenceRecognizer[] _recognizers = Array.Empty<InputSequenceRecognizer>();

    // The facade of each player, which knows whether that player may read input now. Null: nobody closes it.
    private readonly PlayerInput[] _facades = new PlayerInput[PlayerCount];

    // Seconds of real time since the start, for the times of the input sequences (ADR-0400).
    private double _now;

    internal PlayerInputMappings(InputMappingManager shared)
    {
        _shared = shared;
        _shared.MappingAdded = action => WarnIfDeclaredTwice(action.Name);
    }

    /// <summary>True when the project names no player mapping, or none is loaded.</summary>
    public bool IsEmpty => _copies.Length == 0;

    /// <summary>
    /// Replaces the copies. <paramref name="loadCopy"/> is called once per player and must return a new object each time. When
    /// it throws, the copies held before are kept.
    /// </summary>
    public void Load(Func<ButtonsMapping> loadCopy)
    {
        ArgumentNullException.ThrowIfNull(loadCopy);

        var copies = new ButtonsMapping[PlayerCount];
        for (int player = 0; player < copies.Length; player++)
        {
            var copy = loadCopy() ?? throw new InvalidOperationException("The player input mapping could not be read.");
            if (Array.IndexOf(copies, copy) >= 0)
            {
                throw new InvalidOperationException("Each player needs its own copy of the player input mapping.");
            }

            foreach (var action in copy.Buttons)
            {
                action.GamePadNumber = (PlayerIndex)player;
            }

            copies[player] = copy;
        }

        _recognizers = Array.ConvertAll(copies, static copy => new InputSequenceRecognizer(copy));
        _copies = copies;

        foreach (var action in copies[0].Buttons)
        {
            if (_shared.Contains(action.Name))
            {
                WarnIfDeclaredTwice(action.Name);
            }
        }

        foreach (var sequence in copies[0].Sequences)
        {
            if (_shared.Contains(sequence.Name))
            {
                WarnIfDeclaredTwice(sequence.Name);
            }
        }
    }

    /// <summary>Forgets the copies: the players read the shared list alone again.</summary>
    public void Clear()
    {
        _copies = Array.Empty<ButtonsMapping>();
        _recognizers = Array.Empty<InputSequenceRecognizer>();
        Array.Clear(_facades);
    }

    /// <summary>
    /// The facade of a player that decides from now on when its input is closed: the last one built, or the one of the world that
    /// is resumed. The world changes, so what the player did in the one before is forgotten.
    /// </summary>
    internal void Register(PlayerInput facade)
    {
        int index = (int)facade.PlayerIndex;
        if (index >= 0 && index < _facades.Length)
        {
            _facades[index] = facade;
            if (index < _recognizers.Length)
            {
                _recognizers[index].Forget();
            }
        }
    }

    /// <summary>The action of that name in the copy of a player (exact, ordinal match). False when there is none.</summary>
    public bool TryGet(PlayerIndex player, string name, out InputMapping action)
    {
        int index = (int)player;
        if (index >= 0 && index < _copies.Length)
        {
            var actions = _copies[index].Buttons;
            for (int i = 0; i < actions.Count; i++)
            {
                if (actions[i].Name == name)
                {
                    action = actions[i];
                    return true;
                }
            }
        }

        action = null;
        return false;
    }

    /// <summary>The state of the input sequence of that name for a player (exact, ordinal match). False when there is none.</summary>
    internal bool TryReadSequence(PlayerIndex player, string name, out bool isPressed, out bool isJustPressed)
    {
        int index = (int)player;
        if (index >= 0 && index < _recognizers.Length)
        {
            return _recognizers[index].TryRead(name, out isPressed, out isJustPressed);
        }

        isPressed = isJustPressed = false;
        return false;
    }

    /// <summary>See <see cref="PlayerInput.TryConsumeAction"/>.</summary>
    /// <param name="isKnown">False when the mapping of the player has neither an action nor a sequence of this name.</param>
    internal bool TryConsume(PlayerIndex player, string name, float withinSeconds, out bool isKnown)
    {
        int index = (int)player;
        if (index >= 0 && index < _recognizers.Length)
        {
            return _recognizers[index].TryTake(name, withinSeconds, out isKnown);
        }

        isKnown = false;
        return false;
    }

    /// <param name="elapsedSeconds">The real time since the last update, without the time scale of the game.</param>
    /// <param name="isWindowActive">False forgets the sequences in progress and the presses not taken of every player.</param>
    internal void Update(KeyboardManager keyboardManager, MouseManager mouseManager, GamePadManager gamePadManager, double elapsedSeconds, bool isWindowActive = true)
    {
        _now += elapsedSeconds;
        for (int player = 0; player < _copies.Length; player++)
        {
            var actions = _copies[player].Buttons;
            for (int i = 0; i < actions.Count; i++)
            {
                actions[i].Update(keyboardManager, mouseManager, gamePadManager);
            }

            if (isWindowActive && _facades[player] is null or { CanReadActions: true })
            {
                _recognizers[player].Update(_now);
            }
            else
            {
                _recognizers[player].Forget();
            }
        }
    }

    // Code may add an action at any time, so the shared list reports each one it receives.
    private void WarnIfDeclaredTwice(string name)
    {
        if (TryGet(PlayerIndex.One, name, out _) || TryReadSequence(PlayerIndex.One, name, out _, out _))
        {
            Logs.WriteWarning($"Input: the action '{name}' is in the player input mapping and in the shared list. PlayerInput reads the one of the player.");
        }
    }
}
