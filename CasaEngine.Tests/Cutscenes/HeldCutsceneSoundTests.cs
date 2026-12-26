using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.Audio;
using Newtonsoft.Json.Linq;
using Xunit;
using static CasaEngine.Tests.Cutscenes.HeldSoundFixture;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>ADR-0419: a <c>PlaySound</c> with a name belongs to its play, which ends it. One without a name plays on, as before.</summary>
public sealed class HeldCutsceneSoundTests
{
    [Fact]
    public void ANamedSound_PlaysAsLongAsItsPlay_ThenFadesOutAtItsNormalEnd()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(0.5f));
        fixture.Tick();
        fixture.Service.Update(0.25f);
        Assert.True(fixture.Service.IsPlaying(FirstVoice));
        Assert.False(fixture.Service.IsFading(FirstVoice));

        fixture.Tick();
        fixture.Tick();

        Assert.Equal(CutsceneRuntimeState.Completed, fixture.State);
        fixture.AssertStopsWithTheShortFade(FirstVoice);
        Assert.Equal(0, fixture.Director.HeldSoundCount);
    }

    [Fact]
    public void ANamedSound_StopsWithAStoppedPlay()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));

        fixture.Director.Stop();

        fixture.AssertStopsWithTheShortFade(FirstVoice);
    }

    [Fact]
    public void ANamedSound_StopsWithAFailedPlay()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Sound(entity: "Ghost"));
        fixture.Tick();

        Assert.Equal(CutsceneRuntimeState.Failed, fixture.State);
        fixture.AssertStopsWithTheShortFade(FirstVoice);
    }

    [Fact]
    public void ANamedSound_StopsWithAReplacedPlay_AndTheSoundOfTheNewPlayGoesOn()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));

        fixture.Play(Sound("charge"), Wait(100f));

        fixture.AssertStopsWithTheShortFade(FirstVoice);
        Assert.True(fixture.Service.IsPlaying(SecondVoice));
        Assert.Equal(1, fixture.Director.HeldSoundCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANamedSoundWhosePlayEndsAsItStarts_IsStoppedAtOnce(bool isReplaced)
    {
        // A handler of ActionStarted ends the play: the action it was told about still runs, and starts its sound.
        var fixture = new HeldSoundFixture();
        fixture.Director.ActionStarted += (in CutsceneActionNotification notification) =>
        {
            if (notification.Action is not PlaySoundCutsceneActionData)
            {
                return;
            }

            if (isReplaced)
            {
                fixture.Director.Play(Asset(Wait(100f)));
            }
            else
            {
                fixture.Director.Stop();
            }
        };

        fixture.Play(Sound("charge"), Wait(100f));

        Assert.Equal(isReplaced ? CutsceneRuntimeState.Playing : CutsceneRuntimeState.Stopped, fixture.State);
        Assert.Equal(1, fixture.Backend.PlayCount);
        Assert.False(fixture.Service.IsAlive(FirstVoice));
    }

    [Fact]
    public void ANamedSound_StopsWhenItsEntityLeavesTheWorld_AndThePlayGoesOn()
    {
        var fixture = new HeldSoundFixture();
        Entity actor = fixture.AddActor("Actor");
        fixture.AddActor("Other");
        fixture.Play(Sound("charge", "Actor"), Sound("charge", "Other"), Sound("charge"), Wait(100f));

        fixture.World.Entities.Remove(actor);
        fixture.Tick();

        Assert.Equal(CutsceneRuntimeState.Playing, fixture.State);
        Assert.Equal(2, fixture.Director.HeldSoundCount);
        Assert.False(fixture.Service.IsFading(SecondVoice));
        fixture.AssertStopsWithTheShortFade(FirstVoice);
        Assert.Equal(2, fixture.Service.ActiveVoiceCount);
    }

    [Fact]
    public void TheClearOfTheWorld_CutsANamedSoundAtOnce()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));

        fixture.World.Clear();

        Assert.Equal(0, fixture.Service.ActiveVoiceCount);
        Assert.Equal(0, fixture.Director.HeldSoundCount);
    }

    [Fact]
    public void APausedVoice_IsStoppedAtOnce()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));
        fixture.Service.Pause(FirstVoice);

        fixture.Director.Stop();

        Assert.Equal(0, fixture.Service.ActiveVoiceCount);
    }

    [Fact]
    public void ASoundWithoutAName_PlaysOnAfterItsPlay()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound(), Wait(100f));
        Assert.Equal(0, fixture.Director.HeldSoundCount);

        fixture.Director.Stop();
        fixture.Service.Update(1f);

        Assert.True(fixture.Service.IsPlaying(FirstVoice));
        Assert.False(fixture.Service.IsFading(FirstVoice));
    }

    [Fact]
    public void ASoundThatDidNotStart_IsNotHeld()
    {
        var fixture = new HeldSoundFixture();
        fixture.Backend.RefusesPlay = true;

        fixture.Play(Sound("charge"), Wait(100f));

        Assert.Equal(0, fixture.Director.HeldSoundCount);
    }

    [Fact]
    public void OnAGameDrivenClock_ANamedSound_FollowsItsEntityAndItsPlay()
    {
        var fixture = new HeldSoundFixture();
        CutsceneDirector director = fixture.World.RuntimeSystems.CreateCutsceneDirector(10);
        Entity actor = fixture.AddActor("Actor");
        director.Play(Asset(Sound("charge", "Actor"), Sound("hum"), Wait(100f)));
        director.Step();
        Assert.Equal(2, director.HeldSoundCount);

        fixture.World.Entities.Remove(actor);
        director.Step();
        Assert.Equal(1, director.HeldSoundCount);
        fixture.AssertStopsWithTheShortFade(FirstVoice);

        director.Stop();
        fixture.AssertStopsWithTheShortFade(SecondVoice);
    }

    [Fact]
    public void TwoDirectors_EachEndTheirOwnSound()
    {
        var fixture = new HeldSoundFixture();
        CutsceneDirector other = fixture.World.RuntimeSystems.CreateCutsceneDirector(10);
        fixture.Play(Sound("charge"), Wait(100f));
        other.Play(Asset(Sound("charge"), Wait(100f)));
        other.Step();

        other.Stop();

        fixture.AssertStopsWithTheShortFade(SecondVoice);
        Assert.True(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void AVoice_IsStoppedOnTheServiceThatStartedIt()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(100f));
        AudioService other = fixture.ReplaceService();
        // The same handle, for another sound of the other service.
        Assert.Equal(FirstVoice, other.PlayClip(new FakeAudioClip(), AudioBusNames.Sfx, AudioVoiceParameters.Default));

        fixture.Director.Stop();

        fixture.AssertStopsWithTheShortFade(FirstVoice);
        Assert.False(other.IsFading(FirstVoice));
        Assert.True(other.IsPlaying(FirstVoice));
    }

    [Fact]
    public void AShortSoundRepeatedAThousandTimes_LeavesNoTraceInTheList()
    {
        var fixture = new HeldSoundFixture();
        var repeat = new RepeatCutsceneActionData { Count = 0 };
        repeat.Actions.Add(Sound("tick"));
        repeat.Actions.Add(Wait(0.25f));
        fixture.Play(repeat);

        for (int turn = 0; turn < 1000; turn++)
        {
            fixture.Backend.CompleteAllVoices();
            fixture.Service.Update(0.25f);
            fixture.Tick();
            Assert.InRange(fixture.Director.HeldSoundCount, 0, 1);
        }

        Assert.True(fixture.Backend.PlayCount > 900, $"only {fixture.Backend.PlayCount} sounds started");
    }

    [Fact]
    public void FollowingTheHeldSounds_AllocatesNothing()
    {
        var fixture = new HeldSoundFixture();
        Entity actor = fixture.AddActor("Actor");
        var sounds = new CutsceneHeldSounds(fixture.World);
        var clip = new FakeAudioClip();
        Turn();
        Turn();

        long before = AllocationWindow.Start();
        for (int turn = 0; turn < 200; turn++)
        {
            Turn();
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);

        void Turn()
        {
            for (int index = 0; index < 3; index++)
            {
                AudioVoiceHandle voice = fixture.Service.PlayClip(clip, AudioBusNames.Sfx, AudioVoiceParameters.Default);
                sounds.Add(fixture.Service, voice, "tick", actor);
            }

            sounds.Refresh();
            Assert.True(sounds.Count == 3);
            sounds.StopAll(letFadesFinish: false);
            fixture.Service.Update(1f);
        }
    }

    [Fact]
    public void StopSound_FadesTheSoundOut_WhileTheSequenceGoesOn()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Stop("charge", 0.3f), Sound(), Wait(100f));

        // The sound after the stop started in the same step.
        Assert.Equal(2, fixture.Backend.PlayCount);
        fixture.Service.Update(0.15f);
        Assert.Equal(0.5f, fixture.Service.GetVoiceVolume(FirstVoice), 0.01f);
        fixture.Service.Update(0.16f);
        Assert.False(fixture.Service.IsAlive(FirstVoice));
        Assert.True(fixture.Service.IsPlaying(SecondVoice));
        fixture.Tick();
        Assert.Equal(0, fixture.Director.HeldSoundCount);
    }

    [Fact]
    public void StopSound_WithoutAFade_StopsWithTheShortOne()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Stop("charge"), Wait(100f));

        fixture.AssertStopsWithTheShortFade(FirstVoice);
    }

    [Fact]
    public void StopSound_StopsEverySoundOfThatNameOnly()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Sound("Charge"), Sound("charge"), Stop("charge", 0.1f), Wait(100f));

        fixture.Service.Update(0.2f);

        Assert.False(fixture.Service.IsAlive(FirstVoice));
        Assert.True(fixture.Service.IsPlaying(SecondVoice));
        Assert.Equal(1, fixture.Service.ActiveVoiceCount);
    }

    [Fact]
    public void StopSound_WithoutAVoiceLeft_DoesNothing()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Wait(0.25f), Stop("charge", 1f), Wait(100f));
        fixture.Backend.CompleteAllVoices();
        fixture.Service.Update(0.25f);

        fixture.Tick();
        fixture.Tick();

        Assert.Equal(CutsceneRuntimeState.Playing, fixture.State);
        Assert.Equal(0, fixture.Service.ActiveVoiceCount);
    }

    [Fact]
    public void ASecondStopSound_ReplacesTheFadeOfTheFirst()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Stop("charge", 10f), Wait(0.25f), Stop("charge"), Wait(100f));
        fixture.Service.Update(5f);
        Assert.Equal(0.5f, fixture.Service.GetVoiceVolume(FirstVoice), 0.01f);

        fixture.Tick();
        fixture.Tick();

        fixture.AssertStopsWithTheShortFade(FirstVoice);
    }

    [Fact]
    public void StopSound_LeavesTheSoundOfAnotherPlayAlone()
    {
        var fixture = new HeldSoundFixture();
        CutsceneDirector other = fixture.World.RuntimeSystems.CreateCutsceneDirector(10);
        fixture.Play(Sound("charge"), Wait(100f));

        other.Play(Asset(Sound("charge"), Stop("charge"), Wait(100f)));
        other.Step();

        Assert.False(fixture.Service.IsFading(FirstVoice));
        fixture.AssertStopsWithTheShortFade(SecondVoice);
        Assert.True(fixture.Service.IsPlaying(FirstVoice));
    }

    [Fact]
    public void AFadeAskedByStopSound_FinishesAfterTheNormalEndOfThePlay()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Stop("charge", 1f));
        fixture.Tick();
        Assert.Equal(CutsceneRuntimeState.Completed, fixture.State);

        fixture.Service.Update(0.5f);
        Assert.Equal(0.5f, fixture.Service.GetVoiceVolume(FirstVoice), 0.01f);
        fixture.Service.Update(0.51f);
        Assert.False(fixture.Service.IsAlive(FirstVoice));
    }

    [Fact]
    public void AFadeAskedByStopSound_IsCutShortWhenThePlayIsStopped()
    {
        var fixture = new HeldSoundFixture();
        fixture.Play(Sound("charge"), Stop("charge", 10f), Wait(100f));
        fixture.Service.Update(1f);

        fixture.Director.Stop();

        fixture.AssertStopsWithTheShortFade(FirstVoice);
    }

    [Fact]
    public void StopSound_IsAllowedOnAGameDrivenClock()
    {
        Assert.Null(CutsceneDirector.GetWorldTimeReason(Stop("charge", 1f)));
    }

    [Fact]
    public void StopSound_IsWrittenAndReadBack()
    {
        var document = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { Name = "c", RootAction = Stop("charge", 0.5f) }, document);
        var root = (JObject)document["root_action"]!;
        Assert.Equal("StopSound", (string)root["type"]);

        var loaded = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(loaded, document);

        var action = Assert.IsType<StopSoundCutsceneActionData>(loaded.RootAction);
        Assert.Equal("charge", action.Name);
        Assert.Equal(0.5f, action.FadeOutSeconds);
        root.Remove("fade_out_seconds");
        CutsceneAssetJsonSerializer.Load(loaded, document);
        Assert.Equal(0f, Assert.IsType<StopSoundCutsceneActionData>(loaded.RootAction).FadeOutSeconds);
    }

    [Theory]
    [InlineData("{}", "StopSound.name is required.")]
    [InlineData("{\"name\":\" \"}", "StopSound.name must be a non-empty string")]
    [InlineData("{\"name\":\"charge\",\"fade_out_seconds\":\"1\"}", "StopSound.fade_out_seconds must be a number")]
    [InlineData("{\"name\":\"charge\",\"fade_out_seconds\":NaN}", "StopSound.fade_out_seconds must be a finite number")]
    [InlineData("{\"name\":\"charge\",\"fade_out_seconds\":1e39}", "StopSound.fade_out_seconds must be a finite number")]
    [InlineData("{\"name\":\"charge\",\"fade_out_seconds\":-1}", "StopSound.fade_out_seconds must be a finite number")]
    [InlineData("{\"name\":\"chrage\"}", "StopSound.name 'chrage' is not the name of a PlaySound")]
    public void AMalformedStopSound_IsRefused(string json, string expected)
    {
        JObject stop = JObject.Parse(json);
        stop["type"] = "StopSound";
        var document = new JObject();
        CutsceneAssetJsonWriter.Save(Asset(Sound("charge")), document);
        ((JArray)document["root_action"]!["actions"]!).Add(stop);
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, document);

        CutsceneValidationResult result = asset.Validate();

        Assert.False(result.IsValid);
        CutsceneValidationMessage message = Assert.Single(result.Messages);
        Assert.StartsWith(expected, message.Message);
        Assert.Equal("root_action.actions[1]", message.Path);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-0.1f)]
    public void AStopSoundBuiltWithAnUnusableFade_IsRefused(float seconds)
    {
        Assert.False(Asset(Sound("charge"), Stop("charge", seconds)).Validate().IsValid);
    }

    [Theory]
    [InlineData(0, "charge", false, true)]
    [InlineData(3, "charge", false, true)]
    [InlineData(1, "charge", false, false)]
    [InlineData(0, "charge", true, false)]
    [InlineData(0, null, false, false)]
    public void ANamedSoundRepeatedWithoutItsStop_IsAWarning(int count, string name, bool stopInside, bool expected)
    {
        var repeat = new RepeatCutsceneActionData { Count = count };
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(Sound(name));
        repeat.Actions.Add(parallel);
        repeat.Actions.Add(Wait(1f));
        if (stopInside)
        {
            repeat.Actions.Add(Stop(name));
        }

        // A stop outside the Repeat comes too late, or never.
        CutsceneValidationResult result = Asset(Sound("charge"), repeat, Stop("charge")).Validate();

        Assert.True(result.IsValid);
        Assert.Equal(expected, result.Messages.Count == 1);
        if (expected)
        {
            Assert.Equal(CutsceneValidationSeverity.Warning, result.Messages[0].Severity);
            Assert.Equal("root_action.actions[1].actions[0].actions[0]", result.Messages[0].Path);
            Assert.Contains("'charge'", result.Messages[0].Message);
        }
    }

    [Fact]
    public void TheName_IsWrittenOnlyWhenGiven_AndReadBack()
    {
        JObject named = Save(Sound("charge"));
        Assert.Equal("charge", (string)named["root_action"]!["name"]);
        Assert.Equal("charge", Load(named).Name);
        Assert.Equal(named["root_action"].ToString(), Save(Load(named))["root_action"]!.ToString());

        JObject unnamed = Save(Sound());
        Assert.False(((JObject)unnamed["root_action"]!).ContainsKey("name"));
        Assert.Equal(unnamed["root_action"].ToString(), Save(Load(unnamed))["root_action"]!.ToString());
        Assert.False(((JObject)Save(Sound(string.Empty))["root_action"]!).ContainsKey("name"));
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"  \"")]
    [InlineData("3")]
    [InlineData("null")]
    public void AMalformedName_IsRefused(string json)
    {
        JObject document = Save(Sound());
        document["root_action"]!["name"] = JToken.Parse(json);
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, document);

        Assert.Contains("name", Assert.Single(asset.Validate().Messages).Message);
    }

    [Fact]
    public void ANamedSoundThatWouldOutliveItsWorld_IsRefused()
    {
        PlaySoundCutsceneActionData sound = Sound("charge");
        Assert.True(Asset(sound).Validate().IsValid);

        sound.Lifetime = CutsceneAudioLifetime.Game;

        CutsceneValidationResult result = Asset(sound).Validate();
        Assert.False(result.IsValid);
        Assert.Contains("'charge'", Assert.Single(result.Messages).Message);

        sound.Name = null;
        Assert.True(Asset(sound).Validate().IsValid);
    }

    private static JObject Save(PlaySoundCutsceneActionData sound)
    {
        var document = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { Name = "c", RootAction = sound }, document);
        return document;
    }

    private static PlaySoundCutsceneActionData Load(JObject document)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, document);
        return Assert.IsType<PlaySoundCutsceneActionData>(asset.RootAction);
    }
}
