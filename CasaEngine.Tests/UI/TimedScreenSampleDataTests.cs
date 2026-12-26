using System.Drawing;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// Guards the data of Projects/TimedScreenSample, a project with no gameplay DLL whose worlds chain timed screens
/// from their startup cutscenes (ADR-0088). Running it in the Launcher proves the timing; this proves the data
/// hangs together: every cutscene validates, and every id and target resolves in the sample's own catalogue.
/// </summary>
public class TimedScreenSampleDataTests
{
    private static readonly string[] WorldFiles = ["FirstWorld.world", "SecondWorld.world", "ThirdWorld.world"];

    [Theory]
    [InlineData("first.cutscene")]
    [InlineData("second.cutscene")]
    [InlineData("third.cutscene")]
    public void EveryCutscene_ValidatesWithNoError(string fileName)
    {
        var cutscene = LoadCutscene(Path.Combine(ProjectPath(), "Cutscenes", fileName));

        var result = CutsceneValidator.Validate(cutscene);

        Assert.True(result.IsValid, string.Join("; ", result.Messages.Select(message => message.Message)));
    }

    [Fact]
    public void EveryWorld_NamesACataloguedCutscene()
    {
        var catalog = Catalog();

        foreach (var worldFile in WorldFiles)
        {
            var world = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), worldFile)));
            var cutsceneId = (string?)world["startup_cutscene_asset_id"];

            Assert.False(string.IsNullOrEmpty(cutsceneId), worldFile);
            Assert.Contains(catalog, info => (string?)info["id"] == cutsceneId && (string?)info["asset_type"] == "cutscene");
        }
    }

    [Fact]
    public void EveryOpenScreenAndChangeWorldTarget_ResolvesInTheCatalogue()
    {
        var catalog = Catalog();
        var openScreens = 0;
        var changeWorlds = 0;

        foreach (var info in catalog.Where(info => (string?)info["asset_type"] == "cutscene"))
        {
            var cutscene = LoadCutscene(Path.Combine(ProjectPath(), (string)info["file_name"]!));

            foreach (var action in Flatten(cutscene.RootAction))
            {
                switch (action)
                {
                    case OpenScreenCutsceneActionData open:
                        openScreens++;
                        Assert.Contains(catalog, entry => (string?)entry["name"] == open.Target && (string?)entry["asset_type"] == "uiscreen");
                        break;
                    case ChangeWorldCutsceneActionData change:
                        changeWorlds++;
                        Assert.Contains(catalog, entry => (string?)entry["file_name"] == change.Target && (string?)entry["asset_type"] == "world");
                        break;
                }
            }
        }

        Assert.Equal(3, openScreens);
        Assert.Equal(3, changeWorlds);
    }

    [Fact]
    public void TheWorlds_ChainIntoEachOther()
    {
        var targets = new List<string?>();

        foreach (var name in new[] { "first.cutscene", "second.cutscene", "third.cutscene" })
        {
            var cutscene = LoadCutscene(Path.Combine(ProjectPath(), "Cutscenes", name));
            targets.Add(Flatten(cutscene.RootAction).OfType<ChangeWorldCutsceneActionData>().Single().Target);
        }

        Assert.Equal(["SecondWorld.world", "ThirdWorld.world", "FirstWorld.world"], targets);
    }

    [Fact]
    public void TheCommittedMask_HoldsThePixelsOfTheGenerator()
    {
        using var bitmap = new Bitmap(Path.Combine(ProjectPath(), "Images", "diagonal-mask.png"));

        Assert.Equal(TimedScreenSampleImages.MaskSize, bitmap.Width);
        Assert.Equal(TimedScreenSampleImages.MaskSize, bitmap.Height);
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var actual = bitmap.GetPixel(x, y);
                var color = TimedScreenSampleImages.MaskPixel(x, y);
                Assert.True(
                    actual.A == color.A && actual.R == color.R && actual.G == color.G && actual.B == color.B,
                    $"diagonal-mask.png differs at ({x}, {y}): committed ({actual.R},{actual.G},{actual.B},{actual.A}), generated ({color.R},{color.G},{color.B},{color.A}).");
            }
        }
    }

    [Fact]
    public void TheMask_SpansTheGreyLevels_DarkAtTheTopLeftAndLightAtTheBottomRight()
    {
        const int last = TimedScreenSampleImages.MaskSize - 1;

        Assert.InRange(TimedScreenSampleImages.Grey(0, 0), 0, TimedScreenSampleImages.NoiseMask);
        Assert.InRange(TimedScreenSampleImages.Grey(last, last), TimedScreenSampleImages.GradientMaximum, 254);
    }

    [Fact]
    public void TheMaskFade_NamesACataloguedTextureWhoseImageIsCatalogued()
    {
        var catalog = Catalog();
        var cutscene = LoadCutscene(Path.Combine(ProjectPath(), "Cutscenes", "first.cutscene"));

        var fade = Assert.Single(Flatten(cutscene.RootAction).OfType<FadeScreenCutsceneActionData>(), action => action.Mask != null);
        Assert.Equal(1f, fade.MaskFrom);
        Assert.Equal(0f, fade.MaskTo);
        Assert.Equal(Framework.Rendering.ScreenEffects.ScreenEffectLayer.AboveUI, fade.Layer);

        var textureInfo = catalog.Single(info => (string?)info["name"] == fade.Mask && (string?)info["asset_type"] == "texture");
        var texture = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), (string)textureInfo["file_name"]!)));
        Assert.Equal((string?)textureInfo["id"], (string?)texture["id"]);
        var imageId = (string?)texture["texture_asset_id"];
        var imageInfo = catalog.Single(info => (string?)info["id"] == imageId);
        Assert.Equal("png", (string?)imageInfo["asset_type"]);
        Assert.True(File.Exists(Path.Combine(ProjectPath(), (string)imageInfo["file_name"]!)));
    }

    [Fact]
    public void TheThirdWorld_RevealsThroughTheMaskBelowTheUI_ThenCoversTheUIToo()
    {
        var cutscene = LoadCutscene(Path.Combine(ProjectPath(), "Cutscenes", "third.cutscene"));
        var fades = Flatten(cutscene.RootAction).OfType<FadeScreenCutsceneActionData>().ToList();

        // The black that hides the world from the start is below the UI, so the text of the screen shows on it.
        Assert.Equal(Framework.Rendering.ScreenEffects.ScreenEffectLayer.BelowUI, fades[0].Layer);

        var mask = Assert.Single(fades, action => action.Mask != null);
        Assert.Equal("diagonal-mask", mask.Mask);
        Assert.Equal(1f, mask.MaskFrom);
        Assert.Equal(0f, mask.MaskTo);
        Assert.Equal(Framework.Rendering.ScreenEffects.ScreenEffectLayer.BelowUI, mask.Layer);

        Assert.Equal(Framework.Rendering.ScreenEffects.ScreenEffectLayer.AboveUI, fades[^1].Layer);
    }

    [Fact]
    public void TheProject_HasNoDllNoFirstScreenAndOneBufferedWorld()
    {
        var project = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "TimedScreenSample.json")));
        var first = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "FirstWorld.world")));
        var second = JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "SecondWorld.world")));

        Assert.Equal(string.Empty, (string?)project["GameplayDllName"]);
        Assert.Equal(string.Empty, (string?)project["FirstScreenName"]);
        Assert.Equal("FirstWorld.world", (string?)project["FirstWorldLoaded"]);
        Assert.Equal("BufferedFit", (string?)first["virtual_resolution"]?["mode"]);
        Assert.Null(second["virtual_resolution"]);
    }

    [Theory]
    [InlineData("first")]
    [InlineData("second")]
    [InlineData("third")]
    public void EveryScreen_PassesTheChecksOfADataDrivenScreen(string screenName)
    {
        var catalog = Catalog();
        JToken? Find(string key, string value, string assetType)
            => catalog.FirstOrDefault(info => (string?)info[key] == value && (string?)info["asset_type"] == assetType);

        var context = new UIScreenActionContext
        {
            ScreenExists = name => Find("name", name, "uiscreen") != null,
            WorldExists = worldFile => Find("file_name", worldFile, "world") != null,
            AcquireSound = static _ => throw new InvalidOperationException("The sample has no sound."),
            IsTopScreen = static _ => true,
            OpenScreen = static _ => { },
            CloseScreen = static _ => { },
            ChangeWorld = static _ => { },
            PlaySound = static _ => { },
            Quit = static () => { },
            StartFade = static _ => { },
            IsFadeRunning = static () => false,
            AcquireFont = name =>
            {
                Assert.NotNull(Find("name", name, "fnt"));
                return new MemoryStream();
            },
        };

        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var envelopePath = Path.Combine(ProjectPath(), "Screens", screenName + ".uiscreen");
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(File.ReadAllText(envelopePath)));
        var screen = new DataDrivenScreen(asset, envelopePath, context);

        Assert.NotNull(screen.BuildWindow(desktop));
        screen.Dispose();
    }

    private static IEnumerable<CutsceneActionData> Flatten(CutsceneActionData action)
    {
        yield return action;

        var children = action switch
        {
            SequenceCutsceneActionData sequence => sequence.Actions,
            AtCutsceneActionData at => at.Actions,
            _ => null,
        };

        if (children != null)
        {
            foreach (var child in children)
            {
                foreach (var nested in Flatten(child))
                {
                    yield return nested;
                }
            }
        }
    }

    private static CutsceneAsset LoadCutscene(string path)
    {
        var cutscene = new CutsceneAsset();
        cutscene.Load(JObject.Parse(File.ReadAllText(path)));
        return cutscene;
    }

    private static JToken Catalog()
        => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPath(), "AssetInfos.json")))["asset_infos"]!;

    private static string ProjectPath() => Path.Combine(FindRepositoryRoot(), "Projects", "TimedScreenSample");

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
