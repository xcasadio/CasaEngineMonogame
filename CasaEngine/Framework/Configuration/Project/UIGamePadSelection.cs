using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Configuration.Project;

/// <summary>
/// The gamepads that drive the UI (ADR-0404): all of them, or a list. The value of the project setting
/// <see cref="ProjectSettings.UIGamePads"/>.
/// </summary>
public sealed class UIGamePadSelection
{
    private readonly PlayerIndex[] _playerIndices;

    /// <summary>Every gamepad, from 1 to 4.</summary>
    public static UIGamePadSelection All { get; } =
        new(true, new[] { PlayerIndex.One, PlayerIndex.Two, PlayerIndex.Three, PlayerIndex.Four });

    private UIGamePadSelection(bool isAll, PlayerIndex[] playerIndices)
    {
        IsAll = isAll;
        _playerIndices = playerIndices;
    }

    /// <summary>True for <see cref="All"/>, which a project file writes <c>"All"</c>.</summary>
    public bool IsAll { get; }

    /// <summary>The chosen gamepads, in the order they were given. Never empty.</summary>
    public IReadOnlyList<PlayerIndex> PlayerIndices => _playerIndices;

    /// <summary>Only the given gamepads.</summary>
    /// <exception cref="ArgumentException">The list is empty, names a gamepad twice, or one out of 1 to 4.</exception>
    public static UIGamePadSelection Of(params PlayerIndex[] playerIndices)
    {
        ArgumentNullException.ThrowIfNull(playerIndices);

        if (playerIndices.Length == 0)
        {
            throw new ArgumentException("At least one gamepad is needed.", nameof(playerIndices));
        }

        for (int i = 0; i < playerIndices.Length; i++)
        {
            if (playerIndices[i] is < PlayerIndex.One or > PlayerIndex.Four)
            {
                throw new ArgumentException($"{playerIndices[i]} is not a gamepad from 1 to 4.", nameof(playerIndices));
            }

            if (Array.IndexOf(playerIndices, playerIndices[i]) != i)
            {
                throw new ArgumentException($"Gamepad {playerIndices[i]} is given twice.", nameof(playerIndices));
            }
        }

        return new UIGamePadSelection(false, (PlayerIndex[])playerIndices.Clone());
    }
}
