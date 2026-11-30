using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.Video;
using CasaEngine.Framework.Video.Mdec;
using CasaEngine.Tests.Video;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// Guards the data of Projects/VideoAudioSample, a project with no gameplay DLL whose startup cutscene plays a synthetic
/// MDEC clip with a beep track on a screen and then loops (ADR-0162). Listening and looking at it in the Launcher proves
/// the sync; this proves the data hangs together: the committed clip is byte for byte what the generator produces, its
/// audio section is a valid wav, the cutscene validates and every id and name resolves in the sample's own catalogue.
/// </summary>
public class VideoAudioSampleDataTests
{
    private static readonly string ClipPath = Path.Combine(ProjectPath(), "Videos", "beeps.mdecvideo");

    [Fact]
    public void TheCommittedClip_IsByteForByteTheOutputOfTheGenerator()
    {
        var committed = File.ReadAllBytes(ClipPath);

        Assert.True(VideoAudioSampleClip.Build().AsSpan().SequenceEqual(committed), "Videos/beeps.mdecvideo differs from VideoAudioSampleClip.Build().");
    }

    [Fact]
    public void TheCommittedClip_LoadsWithItsPictureAndItsSoundTheSameLength()
    {
        using var stream = File.OpenRead(ClipPath);

        var asset = MdecVideoAsset.Read(stream, "beeps.mdecvideo");

        Assert.Equal(VideoAudioSampleClip.Width, asset.Width);
        Assert.Equal(VideoAudioSampleClip.Height, asset.Height);
        Assert.Equal(VideoAudioSampleClip.FrameCount, asset.FrameCount);
        Assert.True(asset.HasAudio);
        Assert.Equal(VideoAudioSampleClip.SampleRate, asset.AudioSampleRate);
        Assert.Equal(1, asset.AudioChannelCount);
        Assert.Equal(VideoAudioSampleClip.Seconds * VideoAudioSampleClip.SampleRate, asset.AudioFrameCount);
        Assert.Equal(TimeSpan.FromSeconds(VideoAudioSampleClip.Seconds), asset.AudioDuration);
    }

    [Fact]
    public void EveryBeep_StartsAtTheSampleOfTheFrameThatStartsTheFlash()
    {
        var wav = VideoAudioSampleClip.BuildAudio();
        const int dataStart = 44;

        for (var frame = 0; frame < VideoAudioSampleClip.FrameCount; frame++)
        {
            var sample = (long)frame * VideoAudioSampleClip.SampleRate / VideoAudioSampleClip.FramesPerSecond;
            var first = BitConverter.ToInt16(wav, dataStart + (int)sample * 2);
            var inSecond = frame % (int)VideoAudioSampleClip.FramesPerSecond;

            if (inSecond == 0)
            {
                Assert.NotEqual(0, first);
            }
            else if (inSecond >= VideoAudioSampleClip.FlashFrames + 1)
            {
                Assert.Equal(0, first);
            }
        }
    }

    [Fact]
    public void TheCutscene_ValidatesAndPlaysTheScreenThenReloadsTheWorld()
    {
        var cutscene = new CutsceneAsset();
        cutscene.Load(JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "Cutscenes", "play.cutscene"))));

        var result = CutsceneValidator.Validate(cutscene);
        var actions = ((SequenceCutsceneActionData)cutscene.RootAction).Actions;

        Assert.True(result.IsValid, string.Join("; ", result.Messages.Select(message => message.Message)));
        var play = Assert.IsType<PlayVideoCutsceneActionData>(actions[0]);
        var change = Assert.IsType<ChangeWorldCutsceneActionData>(actions[1]);
        Assert.Contains(Catalog(), entry => (string?)entry["name"] == play.Target && (string?)entry["asset_type"] == "uiscreen");
        Assert.Contains(Catalog(), entry => (string?)entry["file_name"] == change.Target && (string?)entry["asset_type"] == "world");
    }

    [Fact]
    public void TheWorld_AndTheScreen_NameCataloguedAssets()
    {
        var world = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "VideoAudioWorld.world")));
        var xaml = File.ReadAllText(Path.Combine(ProjectPath(), "Screens", "beeps.xaml"));
        var cutsceneId = (string?)world["startup_cutscene_asset_id"];

        Assert.Contains(Catalog(), info => (string?)info["id"] == cutsceneId && (string?)info["asset_type"] == "cutscene");
        Assert.Contains("SourceName=\"beeps\"", xaml);
        Assert.Contains(Catalog(), info => (string?)info["name"] == "beeps" && (string?)info["asset_type"] == "mdecvideo"
            && (string?)info["file_name"] == "Videos\\beeps.mdecvideo");
    }

    [Fact]
    public void EveryFrameDecodes_AndTheFlashFramesAreBrighterThanTheOthers()
    {
        var file = File.ReadAllBytes(ClipPath);
        using var stream = new MemoryStream(file);
        var asset = MdecVideoAsset.Read(stream, "beeps.mdecvideo");
        var macroblocks = MdecFrameDecoder.MacroblockCount(asset.Width, asset.Height);
        var rgba = new byte[asset.Width * asset.Height * 4];
        var flashSum = 0L;
        var darkSum = 0L;

        for (var frame = 0; frame < asset.FrameCount; frame++)
        {
            var bytes = file.AsSpan((int)asset.GetFrameOffset(frame), asset.GetFrameLength(frame));
            var words = new ushort[MdecBitstreamDecoder.MaxWordCount(bytes.Length)];
            var count = MdecBitstreamDecoder.Decode(bytes, frame, macroblocks, words);
            MdecFrameDecoder.Decode(words.AsSpan(0, count), frame, asset.Width, asset.Height, rgba);

            var sum = 0L;
            for (var i = 1; i < rgba.Length; i += 4)
            {
                sum += rgba[i];
            }

            if (VideoAudioSampleClip.IsFlashFrame(frame))
            {
                flashSum += sum;
            }
            else
            {
                darkSum += sum;
            }
        }

        var flashFrames = VideoAudioSampleClip.Seconds * VideoAudioSampleClip.FlashFrames;
        var otherFrames = VideoAudioSampleClip.FrameCount - flashFrames;
        Assert.True(flashSum / flashFrames > 2 * (darkSum / otherFrames), $"flash {flashSum / flashFrames}, other {darkSum / otherFrames}");
    }

    private static JToken Catalog()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "AssetInfos.json")))["asset_infos"]!;

    private static string ProjectPath() => Path.Combine(FindRepositoryRoot(), "Projects", "VideoAudioSample");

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

        throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }
}
