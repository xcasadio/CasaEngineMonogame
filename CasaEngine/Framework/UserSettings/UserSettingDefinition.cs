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

    public string Name { get; }

    public UserSettingType Type { get; }

    /// <summary>The values the setting may take, in the declared order. <c>false</c> then <c>true</c> for a boolean.</summary>
    public IReadOnlyList<string> Values { get; }

    /// <summary>The value of a setting the player never changed: one of <see cref="Values"/>.</summary>
    public string Default => Values[DefaultIndex];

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
