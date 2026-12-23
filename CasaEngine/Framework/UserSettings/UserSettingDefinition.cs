using CasaEngine.Framework.Input;

namespace CasaEngine.Framework.UserSettings;

/// <summary>
/// One setting a project declares in its <c>.userSettings</c> asset (ADR-0396). Immutable and valid by construction: the
/// factories refuse what <see cref="UserSettingsAsset"/> refuses in a file.
/// </summary>
public sealed class UserSettingDefinition
{
    /// <summary>The text of a boolean setting that is off, and its first value.</summary>
    public const string FalseText = "false";

    /// <summary>The text of a boolean setting that is on, and its second value.</summary>
    public const string TrueText = "true";

    /// <summary>The highest player number of a <see cref="UserSettingType.InputBindings"/> setting. The first is 1.</summary>
    public const int MaxPlayer = PlayerInputMappings.PlayerCount;

    private static readonly string[] BooleanValues = { FalseText, TrueText };

    private UserSettingDefinition(string name, UserSettingType type, IReadOnlyList<string> values, int defaultIndex, string engineTarget)
    {
        if (engineTarget != null)
        {
            UserSettingTargets.Check(engineTarget, values);
        }

        Name = name;
        Type = type;
        Values = values;
        DefaultIndex = defaultIndex;
        EngineTarget = engineTarget;
    }

    private UserSettingDefinition(string name, int player, IReadOnlyList<string> actions)
        : this(name, UserSettingType.InputBindings, Array.Empty<string>(), 0, null)
    {
        Player = player;
        Actions = actions;
    }

    public string Name { get; }

    public UserSettingType Type { get; }

    /// <summary>
    /// The values the setting may take, in the declared order. <c>false</c> then <c>true</c> for a boolean. Empty for input
    /// bindings, which have <see cref="Actions"/>.
    /// </summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>
    /// The value of a setting the player never changed: one of <see cref="Values"/>. Null for input bindings, whose defaults
    /// are the buttons of the player input mapping.
    /// </summary>
    public string Default => Values.Count == 0 ? null : Values[DefaultIndex];

    /// <summary>The player of input bindings, from 1 to <see cref="MaxPlayer"/>. 0 for another type.</summary>
    public int Player { get; }

    /// <summary>The actions whose button the player may change, in the declared order. Empty for another type.</summary>
    public IReadOnlyList<string> Actions { get; } = Array.Empty<string>();

    /// <summary>The part of the engine that follows this setting, <c>audio.output_mode</c>, or null.</summary>
    public string EngineTarget { get; }

    internal int DefaultIndex { get; }

    /// <exception cref="ArgumentException">
    /// The name is empty, there are fewer than two values, a value is empty or repeated, the default is not one of them, or the engine
    /// target is unknown or does not accept them all.
    /// </exception>
    public static UserSettingDefinition Choice(string name, IReadOnlyList<string> values, string defaultValue, string engineTarget = null)
    {
        CheckName(name);
        ArgumentNullException.ThrowIfNull(values);

        if (values.Count < 2)
        {
            throw new ArgumentException($"a choice needs at least two values, but has {values.Count}.");
        }

        var copy = new string[values.Count];
        for (int i = 0; i < copy.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(values[i]))
            {
                throw new ArgumentException($"value {i} is empty.");
            }

            if (Array.IndexOf(copy, values[i], 0, i) >= 0)
            {
                throw new ArgumentException($"the value '{values[i]}' is declared twice.");
            }

            copy[i] = values[i];
        }

        int defaultIndex = Array.IndexOf(copy, defaultValue);
        if (defaultIndex < 0)
        {
            throw new ArgumentException($"the default '{defaultValue}' is not one of its values.");
        }

        return new UserSettingDefinition(name, UserSettingType.Choice, Array.AsReadOnly(copy), defaultIndex, engineTarget);
    }

    /// <exception cref="ArgumentException">The name is empty, or the engine target is unknown or does not accept a boolean.</exception>
    public static UserSettingDefinition Boolean(string name, bool defaultValue, string engineTarget = null)
    {
        CheckName(name);
        return new UserSettingDefinition(name, UserSettingType.Boolean, Array.AsReadOnly(BooleanValues), defaultValue ? 1 : 0, engineTarget);
    }

    /// <summary>The gamepad buttons <paramref name="player"/> gives to <paramref name="actions"/> (ADR-0398).</summary>
    /// <exception cref="ArgumentException">
    /// The name is empty, the player is not between 1 and <see cref="MaxPlayer"/>, there are fewer than two actions, or an action is
    /// empty or repeated.
    /// </exception>
    public static UserSettingDefinition InputBindings(string name, int player, IReadOnlyList<string> actions)
    {
        CheckName(name);
        ArgumentNullException.ThrowIfNull(actions);

        if (player < 1 || player > MaxPlayer)
        {
            throw new ArgumentException($"the player {player} is not between 1 and {MaxPlayer}.");
        }

        if (actions.Count < 2)
        {
            throw new ArgumentException($"input bindings need at least two actions to exchange, but have {actions.Count}.");
        }

        var copy = new string[actions.Count];
        for (int i = 0; i < copy.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(actions[i]))
            {
                throw new ArgumentException($"action {i} is empty.");
            }

            if (Array.IndexOf(copy, actions[i], 0, i) >= 0)
            {
                throw new ArgumentException($"the action '{actions[i]}' is declared twice.");
            }

            copy[i] = actions[i];
        }

        return new UserSettingDefinition(name, player, Array.AsReadOnly(copy));
    }

    /// <summary>The index of a value, ordinal and case sensitive, or -1.</summary>
    internal int IndexOf(string value)
    {
        for (int i = 0; i < Values.Count; i++)
        {
            if (string.Equals(Values[i], value, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static void CheckName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("a setting needs a name.");
        }
    }
}
