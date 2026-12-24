using CasaEngine.Framework.Application;

namespace CasaEngine.EditorServices.PlayMode;

/// <summary>How a play session starts: from the open world or as the full game, and with which launch arguments.</summary>
public sealed class EditorPlayOptions
{
    /// <summary>The open world, without arguments.</summary>
    public static EditorPlayOptions Default { get; } = new();

    public GameStartMode Mode { get; init; } = GameStartMode.OpenWorld;

    /// <summary>What the game reads in <see cref="GameInstanceContext.LaunchArguments"/>.</summary>
    public IReadOnlyList<string> LaunchArguments { get; init; } = [];
}
