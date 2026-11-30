namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Where a move intent of a <see cref="CharacterControllerComponent"/> comes from. Only a <see cref="Player"/> intent is
/// turned by <see cref="CharacterControllerSettings.InputHeadingOffset"/>.
/// </summary>
public enum MoveIntentSource
{
    /// <summary>A script, a motion command, a driver: the default.</summary>
    Other = 0,

    /// <summary>The player input (<see cref="CharacterControllerComponent.ApplyInputSnapshot"/>).</summary>
    Player = 1,
}
