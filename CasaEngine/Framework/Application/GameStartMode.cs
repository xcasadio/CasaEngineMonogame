namespace CasaEngine.Framework.Application;

/// <summary>How a game session starts.</summary>
public enum GameStartMode
{
    /// <summary>The game from its first world, with its menus. Always the case with the launcher.</summary>
    FullGame,

    /// <summary>The world open in the editor.</summary>
    OpenWorld,
}
