using CasaEngine.Engine.Physics;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.SaveGames;
using CasaEngine.Framework.UserSettings;

namespace CasaEngine.Framework.Application;

public static class GameSettings
{
    public static ProjectSettings ProjectSettings { get; } = new();
    public static AssemblyManager AssemblyManager { get; } = new();

    /// <summary>The plugins of the project (ADR-0406). Loads nothing for a project without enabled plugin.</summary>
    public static PluginManager PluginManager { get; } = new();

    /// <summary>The typed data schemas and asset loaders of the plugins, which a game applies to its content manager (ADR-0406).</summary>
    public static PluginAssetRegistrations PluginAssets { get; } = new();

    public static GraphicsSettings GraphicsSettings { get; } = new();
    public static PhysicsEngineSettings PhysicsEngineSettings { get; } = new();

    /// <summary>
    /// The game's save-game slots (ADR-0044). Construction touches no disk: the per-user folder is resolved from
    /// <see cref="ProjectSettings"/> at the first save-game I/O call.
    /// </summary>
    public static SaveGameService SaveGames { get; } = new();

    /// <summary>The settings the project offers its player, kept apart from the save games (ADR-0462). Empty until the game starts.</summary>
    public static UserSettingsService UserSettings { get; } = new();

    public static EngineRuntimeContext CreateRuntimeContext() => EngineRuntimeContext.FromGlobals();
}