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
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { Name = "c", RootAction = sound }, document);
        return document;
    }

    private static PlaySoundCutsceneActionData Load(JObject document)
    {
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, document);
        return Assert.IsType<PlaySoundCutsceneActionData>(asset.RootAction);
    }
}
