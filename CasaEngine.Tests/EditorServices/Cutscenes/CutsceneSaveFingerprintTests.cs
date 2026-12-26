using System.Security.Cryptography;
using System.Text;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Cutscenes;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// Pins the text the editor saves for each cutscene file that existed before the At action. The table is fixed on purpose:
/// it lists no folder, so that a cutscene added later does not change this test. A change of a fingerprint means that a
/// format change altered what the editor writes for a file that did not use it. The fingerprints were taken again when
/// the format went to version 2 (ADR-0392): the only change of each saved text was version and schema_version going
/// from 1 to 2, checked by hashing the new text with those two numbers set back to 1.
/// </summary>
public sealed class CutsceneSaveFingerprintTests
{
    public static IEnumerable<object[]> Fingerprints()
    {
        yield return ["Projects/SpriteCutsceneSample/Cutscenes/exit.cutscene",
            "a8d037dba44eb032af974d038ed6e5364cdc900e4c0c6a8c82ec071ab6d9143f"];
        yield return ["Projects/VideoSample/Cutscenes/play.cutscene",
            "e1b991a61326b760d558e29dc87431b5732dfbdd3b22d5aad6f7610adb5e6e87"];
        yield return ["Projects/VideoSpriteExitSample/Cutscenes/loop.cutscene",
            "f696bd0f991c906218e3a77d4f348178207f71c16d0dfd4f02bfcbf79dbf66ef"];
        yield return ["Projects/VideoSpriteSample/Cutscenes/exit.cutscene",
            "933ea63d73694ba00fe30c58374bd6353e987c41d08fae80c9b37d46007b7b59"];
    }

    // The cutscenes whose delays were rewritten with At (ADR-0542) left the table in the same way.
    // The two cutscenes of Projects/TimedScreenSample left the table when their content was rewritten in seconds with the
    // explicit form of FadeScreen (ADR-0340): they are no longer files of before the At action. Their save is covered by
    // the round trips of SecondsFadeCutsceneActionTests and by TimedScreenSampleDataTests.
    [Fact]
    public void TheTableHoldsTheFourFilesOfBeforeTheAtActionThatKeptTheirContent()
    {
        Assert.Equal(4, Fingerprints().Count());
    }

    [Theory]
    [MemberData(nameof(Fingerprints))]
    public void TheSavedTextOfAFile_HasTheFingerprintTakenBeforeTheAtAction(string relativePath, string expectedSha256)
    {
        string path = Path.Combine(FindRepositoryRoot(), relativePath);
        Assert.True(File.Exists(path), path);

        var session = CutsceneEditSession.Load(JObject.Parse(File.ReadAllText(path)));
        Assert.True(EditorAssetJsonSerializer.TrySerialize(session.Asset, out var saved));
        string text = saved.ToString(Formatting.Indented).Replace("\r\n", "\n");

        string actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        Assert.Equal(expectedSha256, actual);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("CasaEngine.MonoGame.sln was not found above the test assembly.");
    }
}
