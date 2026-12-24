using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.SaveGames;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices.PlayMode;

/// <summary>
/// What a play session asks of the engine that a game must not do itself: these members are internal to the engine, and this
/// service sees them for the editor, like <see cref="EditorWorldSleepService"/>.
/// </summary>
internal static class EditorGameSessionService
{
    /// <summary>Begins a session in <paramref name="host"/>, once the policy of the game is set.</summary>
    public static void Begin(CasaEngineGame game, IGameHost host) => game.BeginGameSession(host);

    /// <summary>
    /// Keeps <paramref name="saves"/> apart from the saves of the real game, for as long as the editor runs: in a folder of the
    /// project that is open (ADR-0454). Code of a game that is still alive after Stop saves there too.
    /// </summary>
    public static void SeparateSaveGames(SaveGameService saves) => saves.UseHostFolder(EditorPlaySaveGameFolder.ForOpenProject);

    /// <summary>Creates and starts the game instance of the project, if it has one. A start that fails goes up.</summary>
    public static void StartInstance(CasaEngineGame game, EditorPlayOptions options)
        => game.StartGameInstance(options.Mode, options.LaunchArguments, isInEditor: true);

    /// <summary>
    /// Ends the session: its current world, its game instance, its views, then the services of the engine. It never throws, and it
    /// does nothing without a session.
    /// </summary>
    public static void End(CasaEngineGame game) => game.EndGameSession();

    /// <summary>
    /// Sets the current world aside without clearing it, with every world asked for. The caller owns the returned world, null when
    /// there is none.
    /// </summary>
    public static World? DetachCurrentWorld(CasaEngineGame game) => game.GameManager.DetachCurrentWorld();

    /// <summary>True when a world waits for the next update of the game.</summary>
    public static bool HasPendingWorld(CasaEngineGame game) => game.GameManager.HasPendingWorldLoad;

    /// <summary>The file name or the name of the world that waits for the next update of the game, or null.</summary>
    public static string? GetPendingWorldName(CasaEngineGame game)
    {
        var manager = game.GameManager;
        return !manager.HasPendingWorldLoad
            ? null
            : manager.PendingWorldToLoad ?? manager.PendingWorldToResume?.Name ?? manager.CurrentWorld?.Name;
    }

    /// <summary>How many times the time scale was written: it tells a write of the game from the ones of the editor.</summary>
    public static int CountTimeScaleWrites(CasaEngineGame game) => game.GameManager.TimeScaleWrites;

    /// <summary>
    /// Makes the world of <paramref name="fileName"/> come from <paramref name="create"/>, and not from its file, each time the
    /// game loads it by name.
    /// </summary>
    public static void ReplaceWorldFile(CasaEngineGame game, string? fileName, Func<World> create)
    {
        string? replaced = Normalize(fileName);
        game.GameManager.WorldSourceOverride = replaced == null
            ? null
            : assetInfo => string.Equals(Normalize(assetInfo.FileName), replaced, StringComparison.OrdinalIgnoreCase) ? create() : null;
    }

    /// <summary>Every world comes from its file again.</summary>
    public static void RestoreWorldFiles(CasaEngineGame game) => game.GameManager.WorldSourceOverride = null;

    /// <summary>Gives a registered view a new interface, without the screens of the previous one.</summary>
    public static void RecreateViewUI(CasaEngineGame game, RenderView view) => game.RecreateViewUI(view);

    private static string? Normalize(string? fileName) => string.IsNullOrWhiteSpace(fileName) ? null : fileName.Replace('\\', '/');
}
