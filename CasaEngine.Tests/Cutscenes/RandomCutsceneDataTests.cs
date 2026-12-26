using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The data of random branches and varying delays (ADR-0544): JSON, load losses and validation.</summary>
public sealed class RandomCutsceneDataTests
{
    private const string Loop = "{'type':'Repeat','count':0,'actions':[__]}";

    // ---- JSON ----

    [Fact]
    public void SaveLoad_RoundTripsTheWeightsAndTheExtraSeconds()
    {
        const string json = "{'type':'RandomChoice','actions':[{'type':'Wait','weight':3.0,'seconds':1.0,'random_extra_seconds':2.0},{'type':'At','weight':0.0,'seconds':0.5,'random_extra_seconds':0.25,'actions':[]}]}";
        var asset = Load(json);

        var choice = Assert.IsType<RandomChoiceCutsceneActionData>(asset.RootAction);
        Assert.Equal([3f, 0f], choice.Actions.Select(action => action.Weight));
        Assert.Equal(2f, Assert.IsType<WaitCutsceneActionData>(choice.Actions[0]).RandomExtraSeconds);
        Assert.Equal(0.25f, Assert.IsType<AtCutsceneActionData>(choice.Actions[1]).RandomExtraSeconds);
        Assert.Equal(JObject.Parse(json).ToString(), Save(asset).ToString());
    }

    [Fact]
    public void Save_LeavesTheDefaultsOut_AndTheWeightOfAnActionThatIsNotABranch()
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 1f, Weight = 5f });
        var choice = new RandomChoiceCutsceneActionData { Weight = 4f };
        choice.Actions.Add(sequence);
        choice.Actions.Add(new AtCutsceneActionData());

        string saved = Save(new CutsceneAsset { RootAction = choice }).ToString();

        Assert.DoesNotContain("weight", saved);
        Assert.DoesNotContain("random_extra_seconds", saved);
    }

    [Fact]
    public void Load_ReadsAWeight_OnlyOnABranch()
    {
        var asset = Load("{'type':'Sequence','actions':[{'type':'Wait','seconds':1,'weight':5}]}");

        Assert.Equal(1f, ((SequenceCutsceneActionData)asset.RootAction).Actions[0].Weight);
        Assert.Empty(asset.Validate().Messages);
    }

    [Theory]
    [InlineData("'abc'")]
    [InlineData("null")]
    [InlineData("[1]")]
    public void AWeightThatIsNotANumber_IsReported_AndIsALossOfASave(string weight)
    {
        string json = $"{{'type':'RandomChoice','actions':[{{'type':'Sequence','weight':{weight},'actions':[{{'type':'Wait','seconds':1}}]}}]}}";
        var asset = Load(json);

        var error = Assert.Single(asset.Validate().Messages);
        Assert.Equal(CutsceneValidationSeverity.Error, error.Severity);
        Assert.Equal("root_action.actions[0]", error.Path);
        Assert.StartsWith("Sequence.weight must be a number", error.Message);
        var loss = Assert.Single(CutsceneLoadFidelity.FindLosses(File(json), asset));
        Assert.Equal("weight", loss.Key);
    }

    [Fact]
    public void AFileThatSpellsTheDefaultsOut_LosesNothing()
    {
        const string json = "{'type':'RandomChoice','actions':[{'type':'Wait','weight':1,'seconds':1,'random_extra_seconds':0}]}";

        Assert.Empty(CutsceneLoadFidelity.FindLosses(File(json), Load(json)));
    }

    [Theory]
    [InlineData("Wait", "")]
    [InlineData("At", ",'actions':[{'type':'Wait','seconds':1}]")]
    public void ExtraSecondsThatAreNotANumber_AreReported_AndAreALossOfASave(string type, string children)
    {
        string json = $"{{'type':'{type}','seconds':1,'random_extra_seconds':'long'{children}}}";
        var asset = Load(json);

        Assert.StartsWith($"{type}.random_extra_seconds must be a number", Assert.Single(asset.Validate().Messages).Message);
        Assert.Equal("random_extra_seconds", Assert.Single(CutsceneLoadFidelity.FindLosses(File(json), asset)).Key);
    }

    // ---- Validation ----

    [Theory]
    [InlineData("{'type':'Wait','seconds':1,'random_extra_seconds':-1}", "Wait.random_extra_seconds must be")]
    [InlineData("{'type':'At','seconds':1,'random_extra_seconds':-1,'actions':[{'type':'Wait','seconds':1}]}", "At.random_extra_seconds must be")]
    [InlineData("{'type':'RandomChoice','actions':[{'type':'Wait','seconds':1,'weight':-1},{'type':'Wait','seconds':1}]}", "Wait.weight must be")]
    [InlineData("{'type':'RandomChoice','actions':[{'type':'Wait','seconds':1,'weight':0},{'type':'Wait','seconds':1,'weight':0}]}", "RandomChoice needs at least one child")]
    public void Validate_RefusesValuesThatCannotBeDrawn(string json, string message)
    {
        var error = Assert.Single(Load(json).Validate().Messages);

        Assert.Equal(CutsceneValidationSeverity.Error, error.Severity);
        Assert.StartsWith(message, error.Message);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Validate_RefusesValuesThatAreNotFinite(float value)
    {
        var choice = new RandomChoiceCutsceneActionData();
        choice.Actions.Add(new WaitCutsceneActionData { Weight = value, RandomExtraSeconds = value });

        var messages = new CutsceneAsset { RootAction = choice }.Validate().Messages;

        Assert.Equal(2, messages.Count);
        Assert.All(messages, message => Assert.Contains("must be a finite number", message.Message));
    }

    [Fact]
    public void Validate_WarnsAboutAChoiceWithoutChildren_AndAcceptsABranchThatDoesNothing()
    {
        var warning = Assert.Single(Load("{'type':'RandomChoice','actions':[]}").Validate().Messages);

        Assert.Equal(CutsceneValidationSeverity.Warning, warning.Severity);
        Assert.Equal("RandomChoice action has no children.", warning.Message);
        Assert.Empty(Load("{'type':'RandomChoice','actions':[{'type':'Wait','seconds':1},{'type':'Sequence','actions':[]}]}").Validate().Messages);
    }

    [Theory]
    [InlineData("{'type':'RandomChoice','actions':[{'type':'Wait','seconds':1},{'type':'Sequence','actions':[]}]}")]
    [InlineData("{'type':'Event','name':'a'},{'type':'RandomChoice','actions':[{'type':'Wait','seconds':1},{'type':'Event','name':'b'}]}")]
    [InlineData("{'type':'At','actions':[{'type':'RandomChoice','actions':[{'type':'RandomChoice','actions':[{'type':'Wait'}]}]}]}")]
    public void Validate_RefusesAnEndlessLoop_WhoseLapCanPickAnInstantBranch(string lap)
    {
        var error = Assert.Single(Load(Loop.Replace("__", lap)).Validate().Messages, message => message.Severity == CutsceneValidationSeverity.Error);

        Assert.Equal("root_action", error.Path);
        Assert.StartsWith("Repeat has no end, and a lap can pass in no time", error.Message);
    }

    [Theory]
    [InlineData("{'type':'RandomChoice','actions':[{'type':'Wait','seconds':1},{'type':'Event','name':'b','weight':0}]}")]
    [InlineData("{'type':'RandomChoice','actions':[{'type':'Wait','random_extra_seconds':1},{'type':'Wait','seconds':1}]}")]
    [InlineData("{'type':'RandomChoice','actions':[{'type':'Event','name':'a'}]},{'type':'Wait','seconds':1}")]
    [InlineData("{'type':'RandomChoice','actions':[{'type':'Parallel','actions':[{'type':'Event','name':'a'}]}]}")]
    public void Validate_AcceptsAnEndlessLoop_WhoseLapTakesTime(string lap)
    {
        Assert.Empty(Load(Loop.Replace("__", lap)).Validate().Messages);
    }

    [Theory]
    [InlineData("{'type':'RandomChoice','actions':[{'type':'Sequence','actions':[__,!!]},{'type':'Wait','seconds':1}]}", false)]
    [InlineData("__,!!,{'type':'RandomChoice','actions':[{'type':'Wait','seconds':1}]}", false)]
    [InlineData("__,{'type':'RandomChoice','actions':[!!,{'type':'Sequence','actions':[!!]},{'type':'Wait','weight':0}]}", false)]
    [InlineData("__,{'type':'RandomChoice','actions':[!!,{'type':'Wait','seconds':1}]}", true)]
    [InlineData("{'type':'RandomChoice','actions':[__,!!]}", true)]
    public void Validate_WarnsAboutANamedSound_ThatALapMayNotStop(string lap, bool warns)
    {
        string json = Loop.Replace("__", lap + ",{'type':'Wait','seconds':1}")
            .Replace("__", $"{{'type':'PlaySound','name':'hum','sound_asset_id':'{Guid.NewGuid()}'}}")
            .Replace("!!", "{'type':'StopSound','name':'hum'}");

        var messages = Load(json).Validate().Messages;

        Assert.Equal(warns ? 1 : 0, messages.Count);
        Assert.All(messages, message => Assert.Equal(CutsceneValidationSeverity.Warning, message.Severity));
    }

    [Theory]
    [InlineData("{'type':'FaceEntity','entity':'$hero','toward':'Door','seconds':1}", "$hero")]
    [InlineData("{'type':'PlayClip','entity':'Hero','clip':'walk','start_seconds_add':'offset'}", "offset")]
    public void Play_ChecksTheReferencesOfEveryBranch_PickedOrNot(string branch, string missing)
    {
        var world = new World();
        var director = world.RuntimeSystems.CutsceneDirector;
        director.Play(Load($"{{'type':'RandomChoice','actions':[{{'type':'Wait','seconds':1}},{WithWeightZero(branch)}]}}"), new Dictionary<string, Entity>());

        Assert.Equal(CutsceneRuntimeState.Invalid, director.GetDebugSnapshot().State);
        Assert.Contains(director.GetDebugSnapshot().ValidationMessages, message => message.Path == "root_action.actions[1]" && message.Message.Contains(missing));
    }

    [Fact]
    public void Play_OnAGameDrivenClock_ChecksEveryBranch()
    {
        var world = new World();
        var director = world.RuntimeSystems.CreateCutsceneDirector(30);
        director.Play(Load("{'type':'RandomChoice','actions':[{'type':'Wait','seconds':1},{'type':'MoveSprite','entity':'a','x':0,'y':0,'speed':1,'weight':0}]}"));

        Assert.Contains(director.GetDebugSnapshot().ValidationMessages, message => message.Message.Contains("cannot play on a game-driven clock"));
    }

    // ---- Editing services ----

    [Fact]
    public void Describe_GivesTheBoundsOfAVaryingDelay()
    {
        Assert.Equal("Wait  1\u20133 s", CutsceneActionSummary.Describe(new WaitCutsceneActionData { Seconds = 1f, RandomExtraSeconds = 2f }));
        Assert.Equal("At  0.5 s", CutsceneActionSummary.Describe(new AtCutsceneActionData { Seconds = 0.5f }));
        Assert.Equal("RandomChoice  0 actions", CutsceneActionSummary.Describe(new RandomChoiceCutsceneActionData()));
    }

    private static string WithWeightZero(string action) => action[..^1] + ",'weight':0}";

    private static JObject File(string rootJson) => new() { ["version"] = 2, ["root_action"] = JObject.Parse(rootJson) };

    private static CutsceneAsset Load(string rootJson)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, File(rootJson));
        return asset;
    }

    private static JToken Save(CutsceneAsset asset)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(asset, node);
        return node["root_action"]!;
    }
}
