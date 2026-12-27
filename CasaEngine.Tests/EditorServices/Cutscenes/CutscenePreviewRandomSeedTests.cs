using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// The seed of the preview (ADR-0544): it is 0 when the document opens, and only Restart changes it, so that everything else the
/// author does plays the same branches and the same delays again.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutscenePreviewRandomSeedTests
{
    private static readonly GameTime Frame = new(TimeSpan.Zero, TimeSpan.FromSeconds(CutscenePreviewTransport.StepSeconds));

    private static CutscenePreviewSession OpenSession()
    {
        var session = new CutscenePreviewSession(CreateRuntime());
        Assert.True(session.SetNeutralWorld(), session.Error);
        return session;
    }

    /// <summary>What a preview needs of the runtime of the editor, without a graphics device.</summary>
    internal static HostedEditorGameAdapter CreateRuntime()
    {
        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, new GameComponentCollection());
        SetProperty(runtime, nameof(CasaEngineGame.PhysicsSystemComponent), new PhysicsSystemComponent(runtime));
        SetProperty(runtime, nameof(CasaEngineGame.AssetContentManager), new AssetContentManager { RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), _ => null) });
        return runtime;
    }

    private static void SetProperty(HostedEditorGameAdapter runtime, string name, object value)
        => typeof(CasaEngineGame).GetField($"<{name}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(runtime, value);

    // One branch of three, then three delays between 0.1 and 0.6 s.
    private static CutsceneAsset RandomCutscene()
    {
        var choice = new RandomChoiceCutsceneActionData();
        var root = new SequenceCutsceneActionData();
        root.Actions.Add(choice);
        for (int index = 0; index < 3; index++)
        {
            choice.Actions.Add(new WaitCutsceneActionData { Seconds = 0.1f * (index + 1) });
            root.Actions.Add(new WaitCutsceneActionData { Seconds = 0.1f, RandomExtraSeconds = 0.5f });
        }

        return new CutsceneAsset { RootAction = root };
    }

    private static int Seed(CutscenePreviewSession session) => session.World!.CutsceneDirector.PlayRandomSeed;

    private static string PlayToTheEnd(CutscenePreviewSession session, CutsceneAsset asset)
    {
        for (int frame = 0; frame < 600 && session.IsPlaying; frame++)
        {
            session.Tick(Frame);
        }

        Assert.False(session.IsPlaying);
        var root = (SequenceCutsceneActionData)asset.RootAction;
        var actions = ((RandomChoiceCutsceneActionData)root.Actions[0]).Actions.Concat(root.Actions.Skip(1));
        return string.Join(" ", actions.Select(action => session.Timings.Durations.TryGetValue(action, out double seconds) ? $"{seconds:0.000}" : "-"));
    }

    [Fact]
    public void Play_KeepsTheDraws_AndRestartChangesThem()
    {
        using var session = OpenSession();
        var asset = RandomCutscene();
        Assert.Equal(0, session.RandomSeed);

        session.Play(asset);
        string first = PlayToTheEnd(session, asset);
        session.Play(asset);
        Assert.Equal(first, PlayToTheEnd(session, asset));

        int version = session.TimingsVersion;
        Assert.True(session.Restart(asset), session.Error);
        Assert.Equal(1, session.RandomSeed);
        Assert.Equal(1, Seed(session));
        Assert.NotEqual(version, session.TimingsVersion);
        string second = PlayToTheEnd(session, asset);
        Assert.NotEqual(first, second);

        session.Play(asset);
        Assert.Equal(second, PlayToTheEnd(session, asset));
        Assert.Contains("-", first);
    }

    [Fact]
    public void TheEffectsOfACutscene_FollowTheSeedOfThePreview()
    {
        var bolt = new VisualEffectAsset { DurationSeconds = 5.0, RandomSeed = true };
        bolt.Elements.Add(new VisualEffectBeamElement
        {
            Anchor = new EffectAnchorData { Position = Vector3.Zero }, EndAnchor = new EffectAnchorData { Position = Vector3.UnitY }, Width = 0.1f,
        });
        Guid boltId = Guid.NewGuid();
        var assets = new AssetContentManager { RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => new AssetInfo(id) { Name = "bolt", FileName = "bolt.asset" }) };
        assets.RegisterAssetLoader(typeof(VisualEffectAsset), new BoltLoader(bolt));
        var runtime = CreateRuntime();
        SetProperty(runtime, nameof(CasaEngineGame.AssetContentManager), assets);
        using var session = new CutscenePreviewSession(runtime);
        Assert.True(session.SetNeutralWorld(), session.Error);
        var asset = new CutsceneAsset
        {
            RootAction = new SequenceCutsceneActionData
            {
                Actions = { new PlayEffectCutsceneActionData { EffectAssetId = boltId }, new WaitCutsceneActionData { Seconds = 1f } },
            },
        };

        session.Play(asset);
        uint first = PlayedSeed();
        session.Play(asset);
        Assert.Equal(first, PlayedSeed());
        session.Seek(asset, 0.5);
        Assert.Equal(first, PlayedSeed());
        session.Seek(asset, 0.1);
        Assert.Equal(first, PlayedSeed());

        session.Restart(asset);
        uint second = PlayedSeed();
        Assert.NotEqual(first, second);
        session.Play(asset);
        Assert.Equal(second, PlayedSeed());

        uint PlayedSeed()
        {
            session.Tick(Frame);
            session.Tick(Frame);
            VisualEffectRuntime effect = session.World!.CutsceneDirector.FindEffect(1);
            Assert.True(effect != null, session.Error);
            return effect!.Seed;
        }
    }

    private sealed class BoltLoader(VisualEffectAsset asset) : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => asset;

        public bool IsFileSupported(string fileName) => true;
    }

    [Fact]
    public void EveryOtherAction_KeepsTheSeed()
    {
        using var session = OpenSession();
        var asset = RandomCutscene();
        session.Restart(asset);

        void AssertKept(string action)
        {
            Assert.True(session.IsPlaying, action);
            Assert.Equal((1, 1), (session.RandomSeed, Seed(session)));
        }

        session.Seek(asset, 0.3);
        session.Tick(Frame);
        AssertKept("seek forward");
        int launches = session.LaunchCount;
        session.Seek(asset, 0.1);
        session.Tick(Frame);
        Assert.Equal(launches + 1, session.LaunchCount);
        AssertKept("seek back");
        session.Seek(asset, session.ElapsedSeconds - CutscenePreviewTransport.StepSeconds);
        session.Tick(Frame);
        AssertKept("step back");
        session.Seek(asset, 0);
        AssertKept("first instant");
        Assert.True(session.Resume());
        AssertKept("resume from the first instant");
        session.ClearTimings();
        session.Play(asset);
        AssertKept("edit while playing");
        session.ClearTimings();
        session.Seek(asset, 0.2);
        AssertKept("edit while paused");
        session.Stop();
        session.Rewind();
        session.Play(asset);
        AssertKept("play after a stop");
    }
}
