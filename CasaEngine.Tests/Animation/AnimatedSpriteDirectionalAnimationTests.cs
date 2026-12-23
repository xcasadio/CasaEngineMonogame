using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Animation;

/// <summary>How <see cref="AnimatedSpriteComponent"/> declares, loads and plays its directional animations.</summary>
public class AnimatedSpriteDirectionalAnimationTests
{
    internal static readonly Guid SetId = new("20000000-0000-0000-0000-000000000001");
    private static readonly Guid FrontId = new("20000000-0000-0000-0000-000000000002");
    private static readonly Guid BackId = new("20000000-0000-0000-0000-000000000003");

    internal static Animation2dData Animation(string name, float duration = 1f, AnimationType type = AnimationType.Loop)
    {
        var data = new Animation2dData { Name = name, AnimationType = type };
        data.Parts.Add(new Animation2dPartData { Id = "sprite" });
        var track = new Animation2dTrackData { TargetPartId = "sprite", Property = Animation2dTrackProperty.Visible };
        track.VisibleKeyframes.Add(new Animation2dBoolKeyframeData(0f, true));
        track.VisibleKeyframes.Add(new Animation2dBoolKeyframeData(duration, true));
        data.Tracks.Add(track);
        return data;
    }

    internal static DirectionalAnimation2d Set(string name, params Animation2dData[] animations)
    {
        var data = new DirectionalAnimation2dData { Name = name };
        for (var index = 0; index < animations.Length; index++)
        {
            data.Directions.Add(new DirectionalAnimation2dDirection { AngleDegrees = index * 360f / animations.Length, AnimationId = Guid.NewGuid() });
        }

        return new DirectionalAnimation2d(data, animations);
    }

    private static AnimatedSpriteComponent Component(out World world) => AnimatedSpriteClockTestHost.Create(out world, out _);

    [Fact]
    public void AName_StartsTheSet_AndThePlainAnimationsKeepWorking()
    {
        var component = Component(out _);
        component.AddAnimation(new Animation2d(Animation("idle")));
        component.AddDirectionalAnimation(Set("walk", Animation("walk_front"), Animation("walk_back")));
        Assert.True(component.SetCurrentAnimation("idle", true));
        component.Update(0.25f);

        Assert.True(component.SetCurrentAnimation("walk", true));

        Assert.Equal("walk", component.CurrentDirectionalAnimation.DirectionalAnimation2dData.Name);
        Assert.Equal("walk_front", component.CurrentAnimation.Animation2dData.Name);
        Assert.Equal(0f, component.CurrentAnimationTimeSeconds);
        component.Update(0.25f);
        Assert.Equal(0.25f, component.CurrentAnimationTimeSeconds);
        Assert.Single(component.Animations);

        Assert.True(component.SetCurrentAnimation("idle", true));
        Assert.Null(component.CurrentDirectionalAnimation);
        Assert.Equal("idle", component.CurrentAnimation.Animation2dData.Name);

        Assert.False(component.SetCurrentAnimation("run", true));
    }

    [Theory]
    [InlineData(false, 0.25f)]
    [InlineData(true, 0f)]
    public void PlayingTheCurrentSetAgain_RestartsItOnlyWhenAsked(bool forceReset, float expectedTime)
    {
        var component = Component(out _);
        component.AddDirectionalAnimation(Set("walk", Animation("walk_front")));
        component.SetCurrentAnimation("walk", true);
        component.Update(0.25f);

        component.SetCurrentAnimation("walk", forceReset);

        Assert.Equal(expectedTime, component.CurrentAnimationTimeSeconds);
    }

    [Fact]
    public void AnAnimationPlayedAloneAndInASet_IsTwoDifferentThingsToPlay()
    {
        var front = Animation("walk_front");
        var component = Component(out _);
        component.AddAnimation(new Animation2d(front));
        component.AddDirectionalAnimation(Set("walk", front));
        component.AddDirectionalAnimation(Set("stroll", front));
        component.SetCurrentAnimation("walk", true);
        component.Update(0.25f);

        component.SetCurrentAnimation("stroll", false);
        Assert.Equal("stroll", component.CurrentDirectionalAnimation.DirectionalAnimation2dData.Name);
        Assert.Equal(0f, component.CurrentAnimationTimeSeconds);

        component.Update(0.25f);
        component.SetCurrentAnimation("walk_front", false);
        Assert.Null(component.CurrentDirectionalAnimation);
        Assert.Equal(0f, component.CurrentAnimationTimeSeconds);

        component.SetCurrentAnimation("walk", false);
        Assert.NotNull(component.CurrentDirectionalAnimation);
    }

    [Fact]
    public void ANameSharedWithASet_IsRefused_AndNamed()
    {
        var component = Component(out var world);
        component.AddAnimation(new Animation2d(Animation("walk")));
        component.AddAnimation(new Animation2d(Animation("walk")));
        Assert.Contains("'walk'", Assert.Throws<InvalidOperationException>(() => component.AddDirectionalAnimation(Set("walk", Animation("front")))).Message);

        component.AddDirectionalAnimation(Set("run", Animation("front")));
        Assert.Contains("'run'", Assert.Throws<InvalidOperationException>(() => component.AddDirectionalAnimation(Set("run", Animation("front")))).Message);
        Assert.Contains("'run'", Assert.Throws<InvalidOperationException>(() => component.AddAnimation(new Animation2d(Animation("run")))).Message);

        //  What was refused was not kept: the component still enters a world.
        component.InitializeWithWorld(world);
        Assert.Equal(2, component.Animations.Count);
        Assert.Single(component.DirectionalAnimations);
    }

    [Fact]
    public void ASetLoadedByItsId_SharingAName_FailsTheInitialization()
    {
        var component = Component(out var world);
        UseAssets(world);
        component.AddAnimation(new Animation2d(Animation("walk")));
        component.DirectionalAnimationAssetIds.Add(SetId);

        Assert.Contains("'walk'", Assert.Throws<InvalidOperationException>(() => component.InitializeWithWorld(world)).Message);
    }

    [Fact]
    public void ASetLoadedByItsId_StartsAlone_AndItsAssetsAreHeldUntilDetach()
    {
        var component = Component(out var world);
        var manager = UseAssets(world);
        component.DirectionalAnimationAssetIds.Add(SetId);

        component.InitializeWithWorld(world);
        Assert.Equal("walk", component.CurrentDirectionalAnimation.DirectionalAnimation2dData.Name);
        Assert.Equal("walk_front", component.CurrentAnimation.Animation2dData.Name);
        component.Update(0.25f);
        Assert.Equal(0.25f, component.CurrentAnimationTimeSeconds);
        Assert.Equal(0, manager.CollectUnreferenced());

        //  A second world: rebuilt once, from the start.
        component.InitializeWithWorld(world);
        Assert.Single(component.DirectionalAnimations);
        Assert.Equal(0f, component.CurrentAnimationTimeSeconds);
        component.Update(0.25f);
        Assert.Equal(0.25f, component.CurrentAnimationTimeSeconds);

        component.Detach();
        Assert.Equal(3, manager.CollectUnreferenced());
    }

    [Fact]
    public void ASetAddedInCode_AndItsClone_EachEnterAWorldWithTheirOwnTime()
    {
        var component = Component(out var world);
        component.AddDirectionalAnimation(Set("walk", Animation("walk_front"), Animation("walk_back")));
        component.InitializeWithWorld(world);

        var clone = component.Clone();
        AnimatedSpriteClockTestHost.PlaceInWorld(clone, world);
        clone.InitializeWithWorld(world);
        clone.Update(0.5f);

        Assert.Single(clone.DirectionalAnimations);
        Assert.Equal("walk", clone.CurrentDirectionalAnimation.DirectionalAnimation2dData.Name);
        Assert.Equal(0.5f, clone.CurrentAnimationTimeSeconds);
        Assert.Equal(0f, component.CurrentAnimationTimeSeconds);
    }

    [Fact]
    public void TheIds_SurviveARoundTripAndAClone()
    {
        var component = new AnimatedSpriteComponent();
        component.DirectionalAnimationAssetIds.Add(SetId);
        component.DirectionalAnimationAssetIds.Add(FrontId);

        var loaded = Load(Save(component));

        Assert.Equal(new[] { SetId, FrontId }, loaded.DirectionalAnimationAssetIds);
        Assert.Equal(new[] { SetId, FrontId }, loaded.Clone().DirectionalAnimationAssetIds);
    }

    [Fact]
    public void AComponentWithoutASet_KeepsItsFileUnchanged()
    {
        var component = new AnimatedSpriteComponent();
        component.AnimationAssetIds.Add(FrontId);
        var first = Save(component);

        Assert.Null(first["root_component"]!["directional_animations"]);
        Assert.Equal(first["root_component"]!.ToString(), Save(Load(first))["root_component"]!.ToString());
    }

    [Fact]
    public void AListOfIdsThatIsNotAList_FailsTheLoad()
    {
        var node = Save(new AnimatedSpriteComponent());
        node["root_component"]!["directional_animations"] = SetId.ToString();

        Assert.Contains("directional_animations", Assert.Throws<InvalidDataException>(() => Load(node)).Message);
    }

    private sealed class Loader(Func<string, object> load) : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => load(Path.GetFileNameWithoutExtension(fileName));

        public bool IsFileSupported(string fileName) => true;
    }

    internal static AssetContentManager UseAssets(World world)
    {
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [SetId] = new(SetId) { Name = "walk", FileName = "walk.directionalAnim2d" },
            [FrontId] = new(FrontId) { Name = "walk_front", FileName = "walk_front.anim2d" },
            [BackId] = new(BackId) { Name = "walk_back", FileName = "walk_back.anim2d" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
        };
        manager.RegisterAssetLoader(typeof(Animation2dData), new Loader(name => Animation(name)));
        manager.RegisterAssetLoader(typeof(DirectionalAnimation2dData), new Loader(_ =>
        {
            var data = new DirectionalAnimation2dData();
            data.Directions.Add(new DirectionalAnimation2dDirection { AngleDegrees = 0f, AnimationId = FrontId });
            data.Directions.Add(new DirectionalAnimation2dDirection { AngleDegrees = 180f, AnimationId = BackId });
            return data;
        }));
        typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.AssetContentManager)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(world.Game, manager);
        return manager;
    }

    private static JObject Save(AnimatedSpriteComponent component)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { RootComponent = component }, node);
        return node;
    }

    private static AnimatedSpriteComponent Load(JObject node)
    {
        var entity = new Entity();
        entity.Load(node);
        return Assert.IsType<AnimatedSpriteComponent>(entity.RootComponent);
    }
}
