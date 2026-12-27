using CasaEngine.Core.Time;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// Guards RandomWorld.world and random.cutscene of Projects/SpriteCutsceneSample: a lamp that flickers and a ring that passes at
/// varying moments, each in an endless loop of its own (ADR-0544).
/// </summary>
public sealed class RandomWorldSampleDataTests
{
    [Fact]
    public void TheCutscene_HasNoMessage_NoLoss_AndSavesTheSameTextAfterAReload()
    {
        var session = CutsceneEditSession.Load(ReadJson("Cutscenes/random.cutscene"));

        Assert.Empty(session.Asset.Validate().Messages);
        Assert.Empty(session.LoadLosses);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(session.Asset, out var saved));
        var second = CutsceneEditSession.Load(JObject.Parse(saved.ToString()));
        Assert.Empty(second.LoadLosses);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(second.Asset, out var savedAgain));
        Assert.Equal(saved.ToString(), savedAgain.ToString());
    }

    [Fact]
    public void TheWorldAndTheCutscene_AreCatalogued_AndTheWorldStartsTheCutscene()
    {
        var catalog = ReadJson("AssetInfos.json")["asset_infos"]!;
        var world = ReadJson("RandomWorld.world");
        string cutsceneId = (string)ReadJson("Cutscenes/random.cutscene")["id"]!;

        Assert.Equal((string?)world["id"], (string?)Assert.Single(catalog, entry => (string?)entry["file_name"] == "RandomWorld.world")["id"]);
        Assert.Equal(cutsceneId, (string?)Assert.Single(catalog, entry => (string?)entry["file_name"] == "Cutscenes\\random.cutscene")["id"]);
        Assert.Equal(cutsceneId, (string?)world["startup_cutscene_asset_id"]);
        Assert.Equal(["camera", "lamp", "puff"], world["entity_references"]!.Select(reference => (string)reference["entity"]!["name"]!).Order());
    }

    [Fact]
    public void ThePlay_LightsTheLampInItsThreeWays_AndSendsTheRingAtVaryingMoments()
    {
        var world = new World();
        foreach (string name in new[] { "lamp", "puff" })
        {
            world.Entities.Add(new Entity { Name = name, RootComponent = new StaticSpriteComponent() });
        }

        var asset = CutsceneEditSession.Load(ReadJson("Cutscenes/random.cutscene")).Asset;
        var tints = new HashSet<CutsceneActionData>(ReferenceEqualityComparer.Instance);
        var passes = new List<double>();
        var director = world.CutsceneDirector;
        director.RandomSeed = 0;
        director.ActionStarted += (in CutsceneActionNotification notification) =>
        {
            if (notification.Action is TintSpriteCutsceneActionData)
            {
                tints.Add(notification.Action);
            }
            else if (notification.Action is MoveSpriteCutsceneActionData)
            {
                passes.Add(notification.ElapsedSeconds);
            }
        };
        director.Play(asset);
        for (int update = 1; update <= 60 * 30; update++)
        {
            world.Update(FrameTime.FromElapsedTime(1f / 60f, update));
        }

        Assert.True(director.IsPlaying, director.GetDebugSnapshot().ActiveActionStopReason);
        Assert.Equal(3, tints.Count);
        var gaps = passes.Zip(passes.Skip(1), (first, second) => second - first).ToList();
        Assert.True(gaps.Count >= 5);
        Assert.All(gaps, gap => Assert.InRange(gap, 2.5, 5.2));
        Assert.True(gaps.Max() - gaps.Min() > 0.5, string.Join(" ", gaps));
    }

    private static JObject ReadJson(string file)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory!.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return JObject.Parse(File.ReadAllText(Path.Combine(directory.FullName, "Projects", "SpriteCutsceneSample", file)));
    }
}
