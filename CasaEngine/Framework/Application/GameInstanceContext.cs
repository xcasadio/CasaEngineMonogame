namespace CasaEngine.Framework.Application;

/// <summary>What <see cref="GameInstance.OnStart"/> receives: how and where the game starts. No reference or text is null.</summary>
public sealed class GameInstanceContext
{
    internal GameInstanceContext(
        CasaEngineGame game,
        IReadOnlyList<string> launchArguments,
        string projectPath,
        GameStartMode startMode,
        bool isInEditor)
    {
        ArgumentNullException.ThrowIfNull(game);

        Game = game;
        LaunchArguments = launchArguments ?? Array.Empty<string>();
        ProjectPath = projectPath ?? string.Empty;
        StartMode = startMode;
        IsInEditor = isInEditor;
    }

    /// <summary>The running game.</summary>
    public CasaEngineGame Game { get; }

    /// <summary>
    /// The arguments of the game, in order and uninterpreted: those after the project file on the command line of the
    /// launcher, or those of the play options in the editor. Empty when there are none.
    /// </summary>
    public IReadOnlyList<string> LaunchArguments { get; }

    /// <summary>The directory of the project. Empty when the game has no project.</summary>
    public string ProjectPath { get; }

    /// <summary>Whether the full game starts or only the world open in the editor.</summary>
    public GameStartMode StartMode { get; }

    /// <summary>True when the game is played in the editor.</summary>
    public bool IsInEditor { get; }
}
