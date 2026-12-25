using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

public sealed class CutscenePreviewWorldResolverTests : IDisposable
{
    private static readonly Guid CutsceneId = Guid.Parse("00000000-0000-0000-0000-0000000000c1");
    private static readonly Guid WorldA = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid WorldB = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid WorldC = Guid.Parse("00000000-0000-0000-0000-00000000000c");
    private static readonly Guid WorldD = Guid.Parse("00000000-0000-0000-0000-00000000000d");

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-preview-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private static List<CutscenePreviewWorldCandidate> Worlds() =>
    [
        new(WorldD, "d.world", Guid.Empty),
        new(WorldC, "c.world", CutsceneId),
        new(WorldB, "b.world", Guid.Empty),
        new(WorldA, "a.world", Guid.Empty),
    ];

    private static Guid[] Ids(CutscenePreviewWorldChoice choice) => choice.Worlds.Select(w => w.WorldId).ToArray();

    [Fact]
    public void SelectingARememberedWorldDoesNotReorderManualChoices()
    {
        CutscenePreviewWorldChoice choice = CutscenePreviewWorldResolver.Resolve(Worlds(), CutsceneId, WorldD);

        Assert.Equal([WorldA, WorldB, WorldC, WorldD], Ids(choice));
        Assert.Equal(WorldD, choice.SelectedWorldId);
        Assert.Equal(WorldC, choice.AutomaticWorldId);
    }

    [Fact]
    public void WithoutARememberedWorld_TheStartupWorldOfTheCutsceneComesFirst()
    {
        CutscenePreviewWorldChoice choice = CutscenePreviewWorldResolver.Resolve(Worlds(), CutsceneId, Guid.Empty);
        Assert.Equal(WorldC, choice.SelectedWorldId);
    }

    [Fact]
    public void AProjectWithCataloguedButUnlinkedWorldsUsesNeutralPreview()
    {
        CutscenePreviewWorldChoice choice = CutscenePreviewWorldResolver.Resolve(Worlds(), Guid.NewGuid(), Guid.Empty);

        Assert.Equal([WorldA, WorldB, WorldC, WorldD], Ids(choice));
        Assert.Equal(Guid.Empty, choice.SelectedWorldId);
    }

    [Fact]
    public void ARememberedWorldThatMatchesNoWorld_IsIgnored()
    {
        CutscenePreviewWorldChoice choice = CutscenePreviewWorldResolver.Resolve(Worlds(), CutsceneId, Guid.NewGuid());

        Assert.Equal(WorldC, choice.SelectedWorldId);
        Assert.Equal(4, choice.Worlds.Count);
    }

    [Fact]
    public void AProjectWithoutWorld_UsesNeutralPreview()
    {
        CutscenePreviewWorldChoice choice = CutscenePreviewWorldResolver.Resolve([], CutsceneId, WorldA);

        Assert.Equal(Guid.Empty, choice.SelectedWorldId);
        Assert.Empty(choice.Worlds);
    }

    [Theory]
    [InlineData("{\"name\":\"w\",\"startup_cutscene_asset_id\":\"18086f73-c97d-5066-a58f-34a8253ead66\"}", "18086f73-c97d-5066-a58f-34a8253ead66")]
    [InlineData("{\"name\":\"w\"}", "00000000-0000-0000-0000-000000000000")]
    [InlineData("{\"nested\":{\"startup_cutscene_asset_id\":\"18086f73-c97d-5066-a58f-34a8253ead66\"}}", "00000000-0000-0000-0000-000000000000")]
    [InlineData("{\"startup_cutscene_asset_id\":\"not a guid\"}", "00000000-0000-0000-0000-000000000000")]
    [InlineData("{\"startup_cutscene_asset_id\":12}", "00000000-0000-0000-0000-000000000000")]
    public void TheStartupCutsceneIsReadFromTheTopLevelKeyOnly(string json, string expected)
    {
        Guid id = CutscenePreviewWorldResolver.ReadStartupCutsceneAssetId(new StringReader(json));

        Assert.Equal(Guid.Parse(expected), id);
    }

    [Fact]
    public void TheSampleKeepsItsDemoButPlaysAndScrubsTheUnboundCutsceneInAFreshNeutralWorld()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "CasaEngine.MonoGame.sln")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string sample = Path.Combine(root.FullName, "Projects", "SkinnedAnimationSample");
        var entries = Assert.IsType<JArray>(JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")))["asset_infos"]);
        var worlds = entries.Where(entry => (string?)entry["asset_type"] == "world").Select(entry =>
        {
            string fileName = (string)entry["file_name"]!;
            string path = Path.Combine(sample, fileName);
            using var startup = File.OpenText(path);
            using var bindings = File.OpenText(path);
            return new CutscenePreviewWorldCandidate(Guid.Parse((string)entry["id"]!), fileName,
                CutscenePreviewWorldResolver.ReadStartupCutsceneAssetId(startup),
                CutscenePreviewWorldResolver.ReadBoundCutsceneAssetIds(bindings));
        }).ToArray();
        Guid approach = Guid.Parse((string)entries.Single(entry => (string?)entry["name"] == "Approach")["id"]!);
        Guid unbound = Guid.Parse((string)entries.Single(entry => (string?)entry["name"] == "UnboundPreview")["id"]!);
        Assert.Equal("DemoWorld.world", worlds.Single(world => world.WorldId ==
            CutscenePreviewWorldResolver.Resolve(worlds, approach, Guid.Empty).SelectedWorldId).FileName);
        Assert.Equal(Guid.Empty, CutscenePreviewWorldResolver.Resolve(worlds, unbound, Guid.Empty).SelectedWorldId);

        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, new GameComponentCollection());
        typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.PhysicsSystemComponent)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, new PhysicsSystemComponent(runtime));
        typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.AssetContentManager)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, new AssetContentManager { RuntimeContext = new EngineRuntimeContext(null, sample, _ => null) });

        using var session = new CutscenePreviewSession(runtime);
        Assert.True(session.SetNeutralWorld(), session.Error);
        var openingWorld = session.World;
        var asset = new CutsceneAsset();
        asset.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, "Cutscenes", "UnboundPreview.cutscene"))));

        Assert.True(session.Play(asset), session.Error);
        Assert.True(session.IsPlaying);
        Assert.True(session.IsNeutralWorld);
        Assert.NotSame(openingWorld, session.World);
        var playedWorld = session.World;
        session.Tick(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1d / 30)));
        Assert.True(session.Seek(asset, 0), session.Error);
        Assert.NotSame(playedWorld, session.World);
        Assert.True(session.IsNeutralWorld);
        Assert.Empty(session.World!.Entities);
        Assert.Same(GameplayExecutionPolicies.EditorLivePreview, session.World.ExecutionPolicy);

        // ADR-0416: a seek plays the cutscene again, so an effect with a random seed keeps the one of its file.
        Assert.False(session.World.CutsceneDirector.DrawsEffectSeeds);

        asset.Roles.Add("actor");
        Assert.True(session.Play(asset));
        Assert.Equal(CutsceneRuntimeState.Invalid, session.State);
        Assert.Contains("actor", session.Error);
        Assert.False(session.SetWorld(Guid.NewGuid()));
        Assert.False(session.IsNeutralWorld);
        Assert.Null(session.World);
        Assert.Contains("Cannot load the preview world", session.Error);
    }

    [Fact]
    public void ASettingsFile_RoundTrips()
    {
        var settings = new CutscenePreviewSettings();
        settings.SetWorldId(CutsceneId, WorldB);
        settings.Save(_directory);

        Assert.True(File.Exists(CutscenePreviewSettings.GetPath(_directory)));
        CutscenePreviewSettings loaded = CutscenePreviewSettings.Load(_directory);
        Assert.Equal(WorldB, loaded.GetWorldId(CutsceneId));
        Assert.Equal(Guid.Empty, loaded.GetWorldId(Guid.NewGuid()));

        loaded.SetWorldId(CutsceneId, Guid.Empty);
        loaded.Save(_directory);
        var noPreference = CutscenePreviewSettings.Load(_directory).GetWorldId(CutsceneId);
        Assert.Equal(Guid.Empty, noPreference);
        Assert.Equal(WorldC, CutscenePreviewWorldResolver.Resolve(Worlds(), CutsceneId, noPreference).SelectedWorldId);
    }

    [Fact]
    public void AMissingSettingsFile_GivesEmptySettings()
    {
        Assert.Equal(Guid.Empty, CutscenePreviewSettings.Load(_directory).GetWorldId(CutsceneId));
    }

    [Fact]
    public void AnUnreadableSettingsFile_GivesEmptySettings()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CutscenePreviewSettings.GetPath(_directory))!);
        File.WriteAllText(CutscenePreviewSettings.GetPath(_directory), "{ not json");

        Assert.Equal(Guid.Empty, CutscenePreviewSettings.Load(_directory).GetWorldId(CutsceneId));
    }

    // ---- demo worlds (ADR-0313) ----

    private static readonly Guid DemoWorld = Guid.Parse("00000000-0000-0000-0000-00000000000e");

    private static List<CutscenePreviewWorldCandidate> WorldsWithADemo() =>
    [
        new(WorldD, "d.world", Guid.Empty),
        new(WorldC, "c.world", CutsceneId),
        new(DemoWorld, "z-demo.world", Guid.Empty, new[] { Guid.NewGuid(), CutsceneId }),
        new(WorldB, "b.world", Guid.Empty),
    ];

    [Fact]
    public void ADemoWorldThatBindsTheCutscene_ComesAfterTheRememberedWorld_AndBeforeItsStartupWorld()
    {
        var remembered = CutscenePreviewWorldResolver.Resolve(WorldsWithADemo(), CutsceneId, WorldD);
        Assert.Equal(WorldD, remembered.SelectedWorldId);
        var automatic = CutscenePreviewWorldResolver.Resolve(WorldsWithADemo(), CutsceneId, Guid.Empty);
        Assert.Equal(DemoWorld, automatic.SelectedWorldId);
    }

    [Fact]
    public void ADemoWorldThatBindsAnotherCutscene_KeepsItsOrdinaryRank()
    {
        var choice = CutscenePreviewWorldResolver.Resolve(
            [new(WorldD, "d.world", Guid.Empty), new(DemoWorld, "z-demo.world", Guid.Empty, new[] { Guid.NewGuid() }), new(WorldB, "b.world", Guid.Empty)],
            CutsceneId,
            Guid.Empty);
        Assert.Equal([WorldB, WorldD, DemoWorld], Ids(choice));
        Assert.Equal(Guid.Empty, choice.SelectedWorldId);
    }

    private const string DemoWorldJson = """
        {
          "name": "Demo",
          "demo_world": true,
          "entity_references": [
            { "asset_id": "00000000-0000-0000-0000-000000000000", "entity": { "name": "Bindings", "components": [
              { "type": "CutsceneBindingComponent", "cutscene_asset_id": "00000000-0000-0000-0000-0000000000c1", "roles": { "self": "Hero" } },
              { "type": "CutsceneBindingComponent", "cutscene_asset_id": "00000000-0000-0000-0000-0000000000c2" },
              { "type": "CutsceneBindingComponent", "cutscene_asset_id": "00000000-0000-0000-0000-0000000000c1" },
              { "type": "CutsceneBindingComponent", "cutscene_asset_id": "not a guid" },
              { "type": "CameraTrackComponent", "cutscene_asset_id": "00000000-0000-0000-0000-0000000000c3" }
            ] } }
          ]
        }
        """;

    [Fact]
    public void ReadBoundCutsceneAssetIds_ReadsEachBindingOfADemoWorldOnce()
    {
        IReadOnlyList<Guid> ids = CutscenePreviewWorldResolver.ReadBoundCutsceneAssetIds(new StringReader(DemoWorldJson));

        Assert.Equal([CutsceneId, Guid.Parse("00000000-0000-0000-0000-0000000000c2")], ids);
    }

    [Fact]
    public void ReadBoundCutsceneAssetIds_ReadsNothingFromAWorldThatIsNotADemoWorld()
    {
        string normalWorld = DemoWorldJson.Replace("\"demo_world\": true,", string.Empty);

        Assert.Empty(CutscenePreviewWorldResolver.ReadBoundCutsceneAssetIds(new StringReader(normalWorld)));
    }

    // ---- the view of the preview (ADR-0313) ----

    [Fact]
    public void TheViewOfACutscene_RoundTrips_AndNullForgetsIt()
    {
        var settings = new CutscenePreviewSettings();
        Assert.Null(settings.GetView3d(CutsceneId));

        settings.SetView3d(CutsceneId, true);
        settings.SetView3d(WorldA, false);
        settings.Save(_directory);

        CutscenePreviewSettings loaded = CutscenePreviewSettings.Load(_directory);
        Assert.True(loaded.GetView3d(CutsceneId));
        Assert.False(loaded.GetView3d(WorldA));

        loaded.SetView3d(CutsceneId, null);
        loaded.SetView3d(WorldA, null);
        loaded.Save(_directory);
        Assert.Null(CutscenePreviewSettings.Load(_directory).GetView3d(CutsceneId));
        Assert.DoesNotContain("views", File.ReadAllText(CutscenePreviewSettings.GetPath(_directory)), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownView_IsIgnored()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CutscenePreviewSettings.GetPath(_directory))!);
        File.WriteAllText(
            CutscenePreviewSettings.GetPath(_directory),
            "{ \"worlds\": {}, \"views\": { \"" + CutsceneId + "\": \"4D\" } }");

        Assert.Null(CutscenePreviewSettings.Load(_directory).GetView3d(CutsceneId));
    }
}
