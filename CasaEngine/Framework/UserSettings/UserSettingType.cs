namespace CasaEngine.Framework.UserSettings;

/// <summary>The kind of a declared player setting (ADR-0396).</summary>
public enum UserSettingType
{
    /// <summary>One value of a closed list of texts.</summary>
    Choice,

    /// <summary>Yes or no.</summary>
    Boolean,

    /// <summary>The gamepad buttons one player gave to some gameplay actions (ADR-0398).</summary>
    InputBindings,
}
