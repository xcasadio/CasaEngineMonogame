using CasaEngine.Framework.Cutscenes;
using CasaEngine.Tests.Audio;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// Guards the data of Projects/CutsceneAudioLifetimeSample (ADR-0161): a world music with the Game lifetime and a world
/// sound with the default lifetime, started by one world and followed by a ChangeWorld. Hearing it in the Launcher proves
/// the sound; this proves the data hangs together.
/// </summary>
public class CutsceneAudioLifetimeSampleDataTests
{
    [Fact]
    public void TheCommittedSounds_AreByteForByteTheOutputOfTheTestGenerator()
    {
        var theme = File.ReadAllBytes(Path.Combine(ProjectPath(), "Audio", "theme.wav"));
        var drone = File.ReadAllBytes(Path.Combine(ProjectPath(), "Audio", "drone.wav"));

        var charge = File.ReadAllBytes(Path.Combine(ProjectPath(), "Audio", "charge.wav"));

        Assert.True(LifetimeSampleSounds.BuildCharge().AsSpan().SequenceEqual(charge), "Audio/charge.wav differs from LifetimeSampleSounds.BuildCharge().");
        Assert.True(LifetimeSampleSounds.BuildTheme().AsSpan().SequenceEqual(theme), "Audio/theme.wav differs from LifetimeSampleSounds.BuildTheme().");
        Assert.True(LifetimeSampleSounds.BuildDrone().AsSpan().SequenceEqual(drone), "Audio/drone.wav differs from LifetimeSampleSounds.BuildDrone().");
    }

    [Theory]
    [InlineData("first.cutscene")]
    [InlineData("second.cutscene")]
    public void EveryCutscene_ValidatesWithNoError(string file)
    {
        var result = CutsceneValidator.Validate(LoadCutscene(file));

        Assert.True(result.IsValid, string.Join("; ", result.Messages.Select(message => message.Message)));
    }

    [Fact]
    public void TheFirstCutscene_PlaysTheMusicForTheGameAndTheSoundForTheWorld_ThenChangesWorld()
    {
        var actions = Flatten(LoadCutscene("first.cutscene").RootAction).ToList();
        var catalog = Catalog();

        var music = Assert.Single(actions.OfType<PlayMusicCutsceneActionData>());
        var sound = Assert.Single(actions.OfType<PlaySoundCutsceneActionData>());
        var change = Assert.Single(actions.OfType<ChangeWorldCutsceneActionData>());
        Assert.Equal(CutsceneAudioLifetime.Game, music.Lifetime);
        Assert.Equal(CutsceneAudioLifetime.World, sound.Lifetime);
        Assert.Equal(CutsceneAudioLifetime.World, JsonLifetimeDefault());
        Assert.Equal("SecondWorld.world", change.Target);
        Assert.True(actions.IndexOf(music) < actions.IndexOf(change));
        Assert.True(actions.IndexOf(sound) < actions.IndexOf(change));
        Assert.Equal("theme", NameOf(catalog, music.SoundAssetId));
        Assert.Equal("drone", NameOf(catalog, sound.SoundAssetId));
    }

    [Fact]
    public void TheSecondCutscene_StopsTheGameMusicItselfThenChangesBackToTheFirstWorld()
    {
        var actions = Flatten(LoadCutscene("second.cutscene").RootAction).ToList();

        var stop = Assert.Single(actions.OfType<StopMusicCutsceneActionData>());
        var change = Assert.Single(actions.OfType<ChangeWorldCutsceneActionData>());
        Assert.True(stop.FadeOutSeconds > 0f);
        Assert.Equal("FirstWorld.world", change.Target);
        Assert.True(actions.IndexOf(stop) < actions.IndexOf(change));
    }

    /// <summary>ADR-0419: a sound with an attack and a loop, held by its name, then stopped with a fade while the cutscene goes on.</summary>
    [Fact]
    public void TheSecondCutscene_HoldsTheChargeAndStopsItWithAFade_AndTheChargeLoopsAfterItsAttack()
    {
        var actions = Flatten(LoadCutscene("second.cutscene").RootAction).ToList();

        var charge = Assert.Single(actions.OfType<PlaySoundCutsceneActionData>());
        var stop = Assert.Single(actions.OfType<StopSoundCutsceneActionData>());
        Assert.Equal("charge", NameOf(Catalog(), charge.SoundAssetId));
        Assert.Equal("charge", charge.Name);
        Assert.Equal(charge.Name, stop.Name);
        Assert.Equal(1f, stop.FadeOutSeconds);
        var held = Assert.Single(actions.OfType<AtCutsceneActionData>(), at => at.Actions.Contains(stop));
        Assert.True(actions.IndexOf(charge) < actions.IndexOf(held));
        Assert.True(held.Seconds > 2f, "The attack lasts one second: the loop must be heard several times.");

        var sound = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Audio", "charge.sound")));
        Assert.Equal(LifetimeSampleSounds.ChargeLoopStart, (int?)sound["loop_start_sample"]);
    }

    [Fact]
    public void TheSounds_PointAtCataloguedWavsAndTheMusicStreamsWhileTheDroneIsResident()
    {
        var catalog = Catalog();

        foreach (var (name, streaming) in new[] { ("theme", true), ("drone", false), ("charge", false) })
        {
            var info = Assert.Single(catalog, entry => (string?)entry["name"] == name);
            var sound = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), (string)info["file_name"]!)));

            Assert.Equal((string?)info["id"], (string?)sound["id"]);
            Assert.Equal(streaming, (bool?)sound["is_streaming"]);
            Assert.Equal(true, (bool?)sound["is_looped"]);
            var wav = Assert.Single(catalog, entry => (string?)entry["id"] == (string?)sound["audio_file_asset_id"]);
            Assert.Equal("wav", (string?)wav["asset_type"]);
        }
    }

    [Fact]
    public void EveryWorld_NamesACataloguedStartupCutscene_AndEveryChangeWorldTargetIsACataloguedWorld()
    {
        var catalog = Catalog();

        foreach (var worldFile in new[] { "FirstWorld.world", "SecondWorld.world" })
        {
            var cutsceneId = (string?)JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), worldFile)))["startup_cutscene_asset_id"];

            Assert.Contains(catalog, info => (string?)info["id"] == cutsceneId && (string?)info["asset_type"] == "cutscene");
        }

        foreach (var file in new[] { "first.cutscene", "second.cutscene" })
        {
            var change = Assert.Single(Flatten(LoadCutscene(file).RootAction).OfType<ChangeWorldCutsceneActionData>());

            Assert.Contains(catalog, info => (string?)info["file_name"] == change.Target && (string?)info["asset_type"] == "world");
        }
    }

    [Fact]
    public void EveryCataloguedFile_ExistsAndEveryIdAndNameIsUnique()
    {
        var catalog = Catalog();

        foreach (var info in catalog)
        {
            Assert.True(File.Exists(Path.Combine(ProjectPath(), (string)info["file_name"]!)), (string?)info["file_name"]);
        }

        Assert.Equal(catalog.Count(), catalog.Select(info => (string?)info["id"]).Distinct().Count());
        Assert.Equal(catalog.Count(), catalog.Select(info => (string?)info["name"]).Distinct().Count());
    }

    [Fact]
    public void TheProject_HasNoDllNoFirstScreenAndStartsOnTheFirstWorld()
    {
        var project = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "CutsceneAudioLifetimeSample.json")));

        Assert.Equal(string.Empty, (string?)project["GameplayDllName"]);
        Assert.Equal(string.Empty, (string?)project["FirstScreenName"]);
        Assert.Equal("FirstWorld.world", (string?)project["FirstWorldLoaded"]);
    }

    /// <summary>The sound action of the first cutscene names no lifetime in the file: the default is the world.</summary>
    private static CutsceneAudioLifetime JsonLifetimeDefault()
    {
        var root = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Cutscenes", "first.cutscene")))["root_action"]!;
        var sound = root["actions"]!.Single(action => (string?)action["type"] == "PlaySound");

        return sound["lifetime"] == null ? CutsceneAudioLifetime.World : CutsceneAudioLifetime.Game;
    }

    // The actions in the order they play: a Sequence or an At gives its own after itself.
    private static IEnumerable<CutsceneActionData> Flatten(CutsceneActionData action)
    {
        yield return action;

        var children = action switch
        {
            SequenceCutsceneActionData sequence => sequence.Actions,
            AtCutsceneActionData at => at.Actions,
            _ => null,
        };

        if (children == null)
        {
            yield break;
        }

        foreach (var child in children)
        {
            foreach (var nested in Flatten(child))
            {
                yield return nested;
            }
        }
    }

    private static string? NameOf(JToken catalog, Guid id)
        => (string?)catalog.Single(info => (string?)info["id"] == id.ToString())["name"];

    private static CutsceneAsset LoadCutscene(string file)
    {
        var cutscene = new CutsceneAsset();
        cutscene.Load(JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Cutscenes", file))));
        return cutscene;
    }

    private static JToken Catalog()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "AssetInfos.json")))["asset_infos"]!;

    private static string ProjectPath() => Path.Combine(RepositoryRoot(), "Projects", "CutsceneAudioLifetimeSample");

    private static string RepositoryRoot()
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

        throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }
}
