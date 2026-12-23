using System;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.UserSettings;

namespace CasaEngine.EditorServices.PlayMode;

/// <summary>
/// The player settings of a play session (ADR-0396): the declaration of the project, each value at its default, saves kept
/// in memory until the session stops. The editor never reads nor writes the file of the player.
/// </summary>
public static class EditorUserSettingsSession
{
    /// <summary>False, with the reason in the log, when the project's declaration is refused.</summary>
    public static bool TryStart(CasaEngineGame game)
    {
        ArgumentNullException.ThrowIfNull(game);

        try
        {
            ProjectUserSettings.StartEditorSession(
                GameSettings.UserSettings, game.RuntimeContext?.ProjectSettings, game.AssetContentManager, game.AudioSystemComponent?.Service,
                game.InputComponent?.PlayerInputMappings);
            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Logs.WriteError($"Play mode: the player settings of the project are refused. {exception.Message}");
            return false;
        }
    }

    /// <summary>Forgets the settings of the session and their subscribers.</summary>
    public static void Stop() => GameSettings.UserSettings.Start(null, null);
}
