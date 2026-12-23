using System.Text.Json.Serialization;

namespace CasaEngine.RPGDemo.Data;

/// <summary>
/// The settings of a character, read from a <c>.typeddata</c> document whose schema the plugin declares (ADR-0404).
/// The initial values are those of a character without a document, such as the enemies.
/// </summary>
public sealed class CharacterSettings
{
    public const string Schema = "rpg-demo.character-settings";
    public const int Version = 1;

    /// <summary>Speed at full input, in world units per second.</summary>
    [JsonRequired]
    public float MaxSpeed { get; set; } = 120f;

    /// <summary>Time between two attacks, in seconds.</summary>
    [JsonRequired]
    public float AttackCooldownSeconds { get; set; } = 1f;
}
