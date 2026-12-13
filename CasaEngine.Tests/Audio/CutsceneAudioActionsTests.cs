using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Audio;

public class CutsceneAudioActionsTests
{
    private static CutsceneAsset RoundTrip(CutsceneActionData rootAction)
    {
        var asset = new CutsceneAsset { Name = "audio cutscene", RootAction = rootAction };
        var document = new JObject();
        CutsceneAssetJsonSerializer.Save(asset, document);

        var reloaded = new CutsceneAsset();
        reloaded.Load(document);
        return reloaded;
    }

    [Fact]
    public void PlaySound_SurvivesARoundTrip()
    {
        var soundAssetId = Guid.NewGuid();

        var reloaded = RoundTrip(new PlaySoundCutsceneActionData
        {
            SoundAssetId = soundAssetId,
            Volume = 0.5f,
            BusName = "Voice",
        });

        var action = Assert.IsType<PlaySoundCutsceneActionData>(reloaded.RootAction);
        Assert.Equal(soundAssetId, action.SoundAssetId);
        Assert.Equal(0.5f, action.Volume, 4);
        Assert.Equal("Voice", action.BusName);
    }

    [Fact]
    public void PlaySound_WithoutAnEntity_IsSavedWithoutTheKey_AndAFileWithoutItIsSavedBackIdentical()
    {
        var withoutEntity = new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), Volume = 0.5f, BusName = "Voice" };
        var document = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { Name = "c", RootAction = withoutEntity }, document);

        Assert.Null(document["root_action"]!["entity"]);

        var reloaded = new CutsceneAsset();
        reloaded.Load(document);
        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(reloaded, saveAgain);

        Assert.Null(Assert.IsType<PlaySoundCutsceneActionData>(reloaded.RootAction).EntityName);
        Assert.Equal(document.ToString(), saveAgain.ToString());

        // An empty name is no entity either.
        var empty = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { Name = "c", RootAction = new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), EntityName = string.Empty } }, empty);
        Assert.Null(empty["root_action"]!["entity"]);
    }

    [Theory]
    [InlineData("Actor")]
    [InlineData("$actor")]
    public void PlaySound_WithAnEntity_SavesItAndLoadsItBack(string entity)
    {
        var asset = new CutsceneAsset
        {
            Name = "c",
            Roles = { "actor" },
            RootAction = new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), EntityName = entity },
        };
        var document = new JObject();
        CutsceneAssetJsonSerializer.Save(asset, document);

        Assert.Equal(entity, (string?)document["root_action"]!["entity"]);

        var reloaded = new CutsceneAsset();
        reloaded.Load(document);
        var action = Assert.IsType<PlaySoundCutsceneActionData>(reloaded.RootAction);

        Assert.Equal(entity, action.EntityName);
        Assert.Empty(action.FormatErrors);
        Assert.True(CutsceneValidator.Validate(reloaded).IsValid);
        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(reloaded, saveAgain);
        Assert.True(JToken.DeepEquals(document["root_action"], saveAgain["root_action"]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(4)]
    public void PlaySound_AMalformedEntity_IsRefusedByName(object entity)
    {
        var action = new JObject
        {
            ["type"] = CutsceneActionTypes.PlaySound,
            ["sound_asset_id"] = Guid.NewGuid().ToString(),
            ["entity"] = JToken.FromObject(entity),
        };
        var asset = new CutsceneAsset();
        asset.Load(new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "c", ["root_action"] = action });

        var result = CutsceneValidator.Validate(asset);

        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, x => x.Message.StartsWith("PlaySound.entity must be a non-empty string", StringComparison.Ordinal));
    }

    [Fact]
    public void PlaySound_ABoneAndAFollow_AreSavedAndLoadedBack()
    {
        var reloaded = RoundTrip(new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), EntityName = "$actor", Bone = "hand_r", Follow = true });

        var action = Assert.IsType<PlaySoundCutsceneActionData>(reloaded.RootAction);
        Assert.Equal("hand_r", action.Bone);
        Assert.True(action.Follow);
        Assert.Empty(action.FormatErrors);

        var document = new JObject();
        CutsceneAssetJsonSerializer.Save(reloaded, document);
        Assert.Equal("hand_r", (string?)document["root_action"]!["bone"]);
        Assert.True((bool)document["root_action"]!["follow"]!);
    }

    [Fact]
    public void PlaySound_WithoutABoneOrAFollow_IsSavedWithoutTheKeys()
    {
        var document = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { Name = "c", RootAction = new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), EntityName = "Actor", Bone = string.Empty } }, document);

        Assert.Null(document["root_action"]!["bone"]);
        Assert.Null(document["root_action"]!["follow"]);

        var reloaded = new CutsceneAsset();
        reloaded.Load(document);
        var action = Assert.IsType<PlaySoundCutsceneActionData>(reloaded.RootAction);
        Assert.Null(action.Bone);
        Assert.False(action.Follow);

        var saveAgain = new JObject();
        CutsceneAssetJsonSerializer.Save(reloaded, saveAgain);
        Assert.True(JToken.DeepEquals(document, saveAgain));
    }

    [Theory]
    [InlineData("bone", "")]
    [InlineData("bone", 4)]
    [InlineData("follow", "yes")]
    [InlineData("follow", 1)]
    public void PlaySound_AMalformedBoneOrFollow_IsRefusedByName(string key, object value)
    {
        var action = new JObject
        {
            ["type"] = CutsceneActionTypes.PlaySound,
            ["sound_asset_id"] = Guid.NewGuid().ToString(),
            ["entity"] = "Actor",
            [key] = JToken.FromObject(value),
        };
        var asset = new CutsceneAsset();
        asset.Load(new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "c", ["root_action"] = action });

        var result = CutsceneValidator.Validate(asset);

        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, x => x.Message.StartsWith($"PlaySound.{key} must be", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_RefusesABoneOrAFollowWithoutAnEntity()
    {
        var bone = new CutsceneAsset { RootAction = new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), Bone = "hand_r" } };
        var follow = new CutsceneAsset { RootAction = new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), Follow = true } };
        var both = new CutsceneAsset { RootAction = new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), EntityName = "Actor", Bone = "hand_r", Follow = true } };

        Assert.Equal("PlaySound.bone needs an entity.", Assert.Single(CutsceneValidator.Validate(bone).Messages).Message);
        Assert.Equal("PlaySound.follow needs an entity.", Assert.Single(CutsceneValidator.Validate(follow).Messages).Message);
        Assert.True(CutsceneValidator.Validate(both).IsValid);
    }

    [Fact]
    public void PlayMusic_SurvivesARoundTrip()
    {
        var soundAssetId = Guid.NewGuid();

        var reloaded = RoundTrip(new PlayMusicCutsceneActionData
        {
            SoundAssetId = soundAssetId,
            FadeInSeconds = 2.5f,
            Crossfade = false,
        });

        var action = Assert.IsType<PlayMusicCutsceneActionData>(reloaded.RootAction);
        Assert.Equal(soundAssetId, action.SoundAssetId);
        Assert.Equal(2.5f, action.FadeInSeconds, 4);
        Assert.False(action.Crossfade);
    }

    [Fact]
    public void StopMusic_SurvivesARoundTrip()
    {
        var reloaded = RoundTrip(new StopMusicCutsceneActionData { FadeOutSeconds = 1.5f });

        var action = Assert.IsType<StopMusicCutsceneActionData>(reloaded.RootAction);
        Assert.Equal(1.5f, action.FadeOutSeconds, 4);
    }

    [Fact]
    public void FadeMusic_SurvivesARoundTrip()
    {
        var reloaded = RoundTrip(new FadeMusicCutsceneActionData { TargetVolume = 0.25f, DurationSeconds = 3f });

        var action = Assert.IsType<FadeMusicCutsceneActionData>(reloaded.RootAction);
        Assert.Equal(0.25f, action.TargetVolume, 4);
        Assert.Equal(3f, action.DurationSeconds, 4);
    }

    [Fact]
    public void PlayMusic_DefaultsToCrossfadingWhenTheFlagIsAbsent()
    {
        var document = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "c",
            ["root_action"] = new JObject
            {
                ["type"] = CutsceneActionTypes.PlayMusic,
                ["sound_asset_id"] = Guid.NewGuid().ToString(),
            },
        };

        var asset = new CutsceneAsset();
        asset.Load(document);

        Assert.True(Assert.IsType<PlayMusicCutsceneActionData>(asset.RootAction).Crossfade);
    }

    [Fact]
    public void Lifetime_SurvivesARoundTripAndIsWrittenOnlyOffDefault()
    {
        var game = new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), Lifetime = CutsceneAudioLifetime.Game };
        var music = new PlayMusicCutsceneActionData { SoundAssetId = Guid.NewGuid(), Lifetime = CutsceneAudioLifetime.Game };
        var world = new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid() };

        Assert.Equal(CutsceneAudioLifetime.Game, Assert.IsType<PlaySoundCutsceneActionData>(RoundTrip(game).RootAction).Lifetime);
        Assert.Equal(CutsceneAudioLifetime.Game, Assert.IsType<PlayMusicCutsceneActionData>(RoundTrip(music).RootAction).Lifetime);
        Assert.Equal(CutsceneAudioLifetime.World, Assert.IsType<PlaySoundCutsceneActionData>(RoundTrip(world).RootAction).Lifetime);

        var document = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { Name = "c", RootAction = world }, document);
        Assert.Null(document["root_action"]!["lifetime"]);
        document = new JObject();
        CutsceneAssetJsonSerializer.Save(new CutsceneAsset { Name = "c", RootAction = game }, document);
        Assert.Equal("Game", (string?)document["root_action"]!["lifetime"]);
    }

    [Theory]
    [InlineData(CutsceneActionTypes.PlaySound, "PlaySound")]
    [InlineData(CutsceneActionTypes.PlayMusic, "PlayMusic")]
    public void Lifetime_IsWorldWhenAbsentAndAnUnknownValueIsRefusedByName(string type, string actionName)
    {
        CutsceneAsset Load(JToken? lifetime)
        {
            var action = new JObject { ["type"] = type, ["sound_asset_id"] = Guid.NewGuid().ToString() };
            if (lifetime != null)
            {
                action["lifetime"] = lifetime;
            }

            var asset = new CutsceneAsset();
            asset.Load(new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "c", ["root_action"] = action });
            return asset;
        }

        var absent = Load(null);
        Assert.True(CutsceneValidator.Validate(absent).IsValid);
        CutsceneAudioLifetime lifetimeOf(CutsceneAsset asset) => asset.RootAction switch
        {
            PlaySoundCutsceneActionData sound => sound.Lifetime,
            PlayMusicCutsceneActionData music => music.Lifetime,
            _ => throw new InvalidOperationException(),
        };
        Assert.Equal(CutsceneAudioLifetime.World, lifetimeOf(absent));

        var unknown = Load("Forever");
        Assert.Equal(CutsceneAudioLifetime.World, lifetimeOf(unknown));
        var result = CutsceneValidator.Validate(unknown);
        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, x => x.Message.StartsWith($"{actionName}.lifetime must be one of World, Game", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_AcceptsWellFormedAudioActions()
    {
        var asset = new CutsceneAsset
        {
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), Volume = 1f },
                    new PlayMusicCutsceneActionData { SoundAssetId = Guid.NewGuid(), FadeInSeconds = 1f },
                    new FadeMusicCutsceneActionData { TargetVolume = 0.5f, DurationSeconds = 2f },
                    new StopMusicCutsceneActionData { FadeOutSeconds = 1f },
                },
            },
        };

        Assert.True(CutsceneValidator.Validate(asset).IsValid);
    }

    [Fact]
    public void Validate_RejectsAPlaySoundWithoutAsset()
    {
        var asset = new CutsceneAsset { RootAction = new PlaySoundCutsceneActionData() };

        var result = CutsceneValidator.Validate(asset);

        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, x => x.Message.Contains("PlaySound.sound_asset_id"));
    }

    [Fact]
    public void Validate_RejectsAPlayMusicWithoutAsset()
    {
        var asset = new CutsceneAsset { RootAction = new PlayMusicCutsceneActionData() };

        Assert.False(CutsceneValidator.Validate(asset).IsValid);
    }

    [Fact]
    public void Validate_RejectsNegativeDurations()
    {
        var asset = new CutsceneAsset
        {
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlayMusicCutsceneActionData { SoundAssetId = Guid.NewGuid(), FadeInSeconds = -1f },
                    new StopMusicCutsceneActionData { FadeOutSeconds = -1f },
                    new FadeMusicCutsceneActionData { DurationSeconds = -1f },
                },
            },
        };

        var result = CutsceneValidator.Validate(asset);

        Assert.False(result.IsValid);
        Assert.Equal(3, result.Messages.Count(x => x.Message.Contains("greater than or equal to zero")));
    }

    [Fact]
    public void Validate_RejectsOutOfRangeVolumes()
    {
        var asset = new CutsceneAsset
        {
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new PlaySoundCutsceneActionData { SoundAssetId = Guid.NewGuid(), Volume = 2f },
                    new FadeMusicCutsceneActionData { TargetVolume = -0.5f },
                },
            },
        };

        var result = CutsceneValidator.Validate(asset);

        Assert.False(result.IsValid);
        Assert.Equal(2, result.Messages.Count(x => x.Message.Contains("between zero and one")));
    }
}
