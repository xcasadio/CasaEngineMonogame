using System.Security.Cryptography;
using System.Text;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.SaveGames;

namespace CasaEngine.EditorServices.PlayMode;

/// <summary>
/// Where a game played in the editor saves (ADR-0454):
/// <c>LocalApplicationData/&lt;ProjectName&gt;.editor-play-&lt;key&gt;/SaveGames</c>, next to the folder of the game and never in
/// it. The key comes from the project folder, so two projects of the same name do not share their saves. A project name holds no
/// '.', so no game can have this folder for its own.
/// </summary>
internal static class EditorPlaySaveGameFolder
{
    private const string Mark = ".editor-play-";
    private const int KeyBytes = 6;

    /// <summary>
    /// The folder of the project in <paramref name="projectDirectory"/>, asked at the first save-game call: the project name is
    /// read then, and a name the game would refuse is refused the same way.
    /// </summary>
    public static Func<string> ForProject(string projectDirectory)
        => () => Resolve(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            GameSettings.ProjectSettings.ProjectName,
            projectDirectory);

    /// <exception cref="InvalidOperationException">The folder of the game itself cannot be resolved safely.</exception>
    public static string Resolve(string localApplicationDataPath, string projectName, string projectDirectory)
    {
        string gameSaveFolder = SaveGameFileStorage.ResolveDefaultFolderPath(localApplicationDataPath, projectName);
        string gameFolder = Path.GetDirectoryName(gameSaveFolder)!;

        // Windows paths: neither the case nor a final separator makes another project.
        string location = Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectDirectory)).ToUpperInvariant();
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(location));
        string key = Convert.ToHexString(hash, 0, KeyBytes).ToLowerInvariant();

        return Path.Combine(gameFolder + Mark + key, SaveGameFileStorage.DefaultFolderName);
    }
}
