using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.SaveGames;

namespace CasaEngine.Framework.UserSettings;

/// <summary>Starts <see cref="UserSettingsService"/> with the declaration the project names (ADR-0406).</summary>
internal static class ProjectUserSettings
{
    /// <summary>For a game: the values of the player's file, read before the first world.</summary>
    /// <exception cref="InvalidOperationException">The project names a declaration it does not have, or has no usable name.</exception>
    /// <exception cref="InvalidDataException">The declaration is refused.</exception>
    public static void StartGame(UserSettingsService service, ProjectSettings project, AssetContentManager assets, AudioService audio, PlayerInputMappings playerMappings = null)
        => service.Start(LoadDeclaration(project, assets), new SaveGameFileStorage(UserFileKind.UserSettings), new UserSettingTargets(audio), playerMappings);

    /// <summary>
    /// For a play session of the editor: the values start at their defaults, and saving keeps them in memory until the
    /// session ends. The file of the player is neither read nor written.
    /// The engine targets follow the settings of the session; the editor gives them back when it stops.
    /// </summary>
    /// <inheritdoc cref="StartGame"/>
    public static void StartEditorSession(UserSettingsService service, ProjectSettings project, AssetContentManager assets, AudioService audio, PlayerInputMappings playerMappings = null)
        => service.Start(LoadDeclaration(project, assets), null, new UserSettingTargets(audio), playerMappings);

    private static UserSettingsAsset LoadDeclaration(ProjectSettings project, AssetContentManager assets)
        => string.IsNullOrWhiteSpace(project?.UserSettings)
            ? null
            : assets.LoadCopy<UserSettingsAsset>(GameManager.FindUserSettingsAsset(project.UserSettings).Id);
}
