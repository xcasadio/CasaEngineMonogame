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

    internal PlayerInputMappings(InputMappingManager shared)
    {
        _shared = shared;
        _shared.MappingAdded = WarnIfDeclaredTwice;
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

        _copies = copies;

        foreach (var action in copies[0].Buttons)
        {
            if (_shared.Contains(action.Name))
            {
                WarnIfDeclaredTwice(action);
            }
        }
    }

    /// <summary>Forgets the copies: the players read the shared list alone again.</summary>
    public void Clear() => _copies = Array.Empty<ButtonsMapping>();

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

    internal void Update(KeyboardManager keyboardManager, MouseManager mouseManager, GamePadManager gamePadManager)
    {
        for (int player = 0; player < _copies.Length; player++)
        {
            var actions = _copies[player].Buttons;
            for (int i = 0; i < actions.Count; i++)
            {
                actions[i].Update(keyboardManager, mouseManager, gamePadManager);
            }
        }
    }

    // Code may add an action at any time, so the shared list reports each one it receives.
    private void WarnIfDeclaredTwice(InputMapping action)
    {
        if (TryGet(PlayerIndex.One, action.Name, out _))
        {
            Logs.WriteWarning($"Input: the action '{action.Name}' is in the player input mapping and in the shared list. PlayerInput reads the one of the player.");
        }
    }
}
