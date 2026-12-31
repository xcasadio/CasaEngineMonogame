using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// A world open in the editor runs (its components are updated) before it is saved: what is written must not change
/// without an author choice, or a world with referenced entities can no longer be saved nor played.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditedWorldSaveStabilityTests : IDisposable
{
    private readonly AssetContentManager _manager = new();
    private readonly List<Guid> _catalogIds = new();
    private readonly World _world = Application.EntityLeavesWorldDetachTests.CreateWorld();
    private readonly Guid _sheetId = Guid.NewGuid();

    public EditedWorldSaveStabilityTests()
    {
        var texture2dId = Guid.NewGuid();
        _manager.Register(texture2dId, (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D)));
        _manager.Register(_sheetId, new CasaEngine.Framework.Assets.Textures.Texture(texture2dId, null));
        _world.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        typeof(CasaEngineGame).GetField("<AssetContentManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(_world.Game, _manager);
    }

    public void Dispose()
    {
        foreach (var id in _catalogIds)
        {
            AssetCatalog.RemoveInternal(id, out _);
        }

    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARootMotionBridge_DoesNotChangeWhatIsSaved(bool referenced)
    {
        var entity = Open(Rig(RootMotionMode.Observe), referenced);
        var before = Save();

        RunOneFrame();
        var first = Save();
        var second = Save();

        Assert.DoesNotContain("\"root_motion_mode\"", first.ToString());
        Assert.Equal(before.ToString(), first.ToString());
        Assert.Equal(first.ToString(), second.ToString());

        // The bridge is stopped in the edited world; played, what it asks for drives the animation and is not written.
        var mesh = (SkinnedMeshComponent)entity.RootComponent!;
        Assert.Equal(RootMotionMode.Observe, ((IRootMotionDeltaSource)mesh).RootMotionMode);
        Play();
        RunOneFrame();
        Assert.Equal(RootMotionMode.Apply, ((IRootMotionDeltaSource)mesh).RootMotionMode);
        Assert.Equal(RootMotionMode.Observe, mesh.RootMotionMode);
    }

    [Fact]
    public void AnAuthoredRootMotionMode_IsSaved_BridgeOrNot_AndAChoiceOfTheAuthorDrivesTheScreen()
    {
        var entity = Open(Rig(RootMotionMode.Apply), referenced: false);
        var mesh = (SkinnedMeshComponent)entity.RootComponent!;

        Play();
        RunOneFrame();
        Assert.Contains("\"root_motion_mode\": \"Apply\"", Save().ToString());

        mesh.RootMotionMode = RootMotionMode.Observe;

        Assert.Equal(RootMotionMode.Observe, ((IRootMotionDeltaSource)mesh).RootMotionMode);
        Assert.DoesNotContain("\"root_motion_mode\"", Save().ToString());
    }

    [Fact]
    public void ACopyMadeWhileTheBridgeForces_GetsTheChosenModeBack_WhenForcingStops()
    {
        var entity = Open(Rig(RootMotionMode.Observe), referenced: false);
        Play();
        RunOneFrame();

        var copy = entity.Clone();
        var bridge = copy.Components.OfType<CharacterControllerRootMotionBridgeComponent>().Single();
        bridge.ForceApplyRootMotionMode = false;
        bridge.Update(1f / 60f);

        var mesh = (SkinnedMeshComponent)copy.RootComponent!;
        Assert.Equal(RootMotionMode.Observe, mesh.RootMotionMode);
        Assert.Equal(RootMotionMode.Observe, ((IRootMotionDeltaSource)mesh).RootMotionMode);
    }

    [Theory]
    [InlineData(RootMotionMode.Observe)]
    [InlineData(RootMotionMode.Apply)]
    public void ABridgeThatStopsForcing_PutsTheChosenModeBackInForce_Once(RootMotionMode chosen)
    {
        var entity = Open(Rig(chosen), referenced: false);
        var mesh = (SkinnedMeshComponent)entity.RootComponent!;
        var source = (IRootMotionDeltaSource)mesh;
        var bridge = entity.Components.OfType<CharacterControllerRootMotionBridgeComponent>().Single();
        Play();
        RunOneFrame();
        Assert.Equal(RootMotionMode.Apply, source.RootMotionMode);

        bridge.ForceApplyRootMotionMode = false;
        RunOneFrame();

        Assert.Equal(chosen, source.RootMotionMode);
        Assert.Equal(chosen, mesh.RootMotionMode);

        // Only once: what is put in force afterwards is left alone.
        var other = chosen == RootMotionMode.Apply ? RootMotionMode.Observe : RootMotionMode.Apply;
        source.RootMotionMode = other;
        RunOneFrame();
        Assert.Equal(other, source.RootMotionMode);
    }

    [Theory]
    [InlineData("rename")]
    [InlineData("homonym")]
    public void AReferencedSpriteKnownByName_IsSavedAfterARenameOrAHomonym(string change)
    {
        var hero = AddSprite("hero");
        var node = SpriteEntity(hero.Id);
        node.DescendantsAndSelf().OfType<JProperty>().Single(p => p.Name == "sprite_asset_id").Remove();
        Open(node, referenced: true);
        var before = Save();

        RunOneFrame();
        ChangeCatalog(change, hero.Id);
        var first = Save();

        Assert.DoesNotContain("sprite_asset_id", first.ToString());
        Assert.Equal(before.ToString(), first.ToString());
        Assert.Equal(first.ToString(), Save().ToString());
    }

    [Theory]
    [InlineData("rename", false)]
    [InlineData("rename", true)]
    [InlineData("homonym", false)]
    [InlineData("homonym", true)]
    public void AChosenSprite_WritesTheSameWhateverTheCatalog_AndIsFoundAgain(string change, bool referenced)
    {
        var hero = AddSprite("hero");
        Open(SpriteEntity(hero.Id), referenced);
        var before = Save();

        RunOneFrame();
        ChangeCatalog(change, hero.Id);
        var first = Save();

        Assert.Equal(before.ToString(), first.ToString());
        Assert.Equal(first.ToString(), Save().ToString());
        // A referenced entity stays in its own file: the world holds the reference only.
        if (!referenced)
        {
            Assert.Contains(hero.Id.ToString(), first.ToString());
        }
    }

    [Fact]
    public void GoingBackToTheImageOfAnOldFile_WritesItAsBefore()
    {
        var hero = AddSprite("hero");
        var other = AddSprite("other");
        var node = SpriteEntity(hero.Id);
        node.DescendantsAndSelf().OfType<JProperty>().Single(p => p.Name == "sprite_asset_id").Remove();
        var entity = Open(node, referenced: true);
        var before = Save();
        var sprite = (StaticSpriteComponent)entity.RootComponent!;

        sprite.SpriteAssetId = other.Id;
        sprite.SpriteAssetId = hero.Id;

        Assert.Equal(before.ToString(), Save().ToString());
    }

    [Fact]
    public void PlayAfterOpening_TakesTheFileAsItWasOpened()
    {
        var hero = AddSprite("hero");
        Open(Rig(RootMotionMode.Observe), referenced: true);
        Open(SpriteEntity(hero.Id), referenced: true);
        var before = EditorWorldPlaySnapshot.Capture(_world);

        RunOneFrame();
        ChangeCatalog("homonym", hero.Id);

        Assert.Equal(before.ToString(), EditorWorldPlaySnapshot.Capture(_world).ToString());
    }

    [Theory]
    [InlineData("placed")]
    [InlineData("root")]
    [InlineData("child")]
    public void ACharacterOverNothing_DoesNotFallInTheEditedWorld_AndFallsWhenPlayed(string where)
    {
        var entity = Open(Character(where), referenced: where != "placed");
        var character = where == "child" ? entity.Children.Single() : entity;
        var before = Save();

        for (int frame = 0; frame < 10; frame++)
        {
            RunOneFrame();
        }

        Assert.Equal(1000f, character.RootComponent!.Position.Y);
        Assert.Equal(before.ToString(), Save().ToString());

        Play();
        for (int frame = 0; frame < 10; frame++)
        {
            RunOneFrame();
        }

        Assert.True(character.RootComponent.Position.Y < 1000f);
    }

    [Fact]
    public void AMoveAskedInTheEditedWorld_IsNotRunWhenPlayed()
    {
        var entity = Open(Character("placed"), referenced: false);
        var request = _world.RuntimeSystems.CharacterMotion.MoveTo(entity, new Vector3(50f, 1000f, 0f),
            new CharacterMoveToOptions { StoppingDistance = 0.1f }, this);

        RunOneFrame();
        var playWorld = EditorWorldPlaySnapshot.CreatePlayWorld(_world);

        Assert.Equal(0f, entity.RootComponent!.Position.X);
        Assert.True(request.IsActive);
        Assert.False(playWorld.RuntimeSystems.CharacterMotion.HasRequestsFor(this));
    }

    [Fact]
    public void ACharacterMovedInTheEditedWorld_IsPlayedFromWhereItWasPut()
    {
        var entity = Open(Character("placed"), referenced: false);
        RunOneFrame();

        entity.RootComponent!.LocalPosition = new Vector3(4f, 20f, -2f);
        RunOneFrame();

        Assert.Equal(new Vector3(4f, 20f, -2f), entity.RootComponent.Position);
        var played = new Entity();
        played.Load(Write(entity));
        Assert.Equal(new Vector3(4f, 20f, -2f), played.RootComponent!.LocalPosition);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACamera_KeepsTheViewportSizeOfItsFile_WhateverTheWindow(bool referenced)
    {
        SetWindowSize(1600, 900);
        var node = Write(new Entity { Name = "Camera", RootComponent = new PerspectiveCameraComponent() });
        node["root_component"]!["viewport"] = JObject.Parse("""{ "x": 0, "y": 0, "w": 320, "h": 180, "min_depth": 1.0, "max_depth": 1000.0 }""");
        var entity = Open(node, referenced);
        var before = Save();

        RunOneFrame();
        entity.OnScreenResized(1280, 720);
        var saved = Save();

        Assert.Equal(before.ToString(), saved.ToString());
        Assert.Equal(1280, ((CameraComponent)entity.RootComponent!).Viewport.Width);
    }

    [Fact]
    public void ACameraWithoutAViewport_SavesTheSizeItFirstGot_AndKeepsIt()
    {
        SetWindowSize(1600, 900);
        var node = Write(new Entity { Name = "Camera", RootComponent = new PerspectiveCameraComponent() });
        ((JObject)node["root_component"]!).Remove("viewport");
        var entity = Open(node, referenced: false);
        RunOneFrame();

        entity.OnScreenResized(1280, 720);
        var viewport = Save().SelectToken("$..viewport")!;

        Assert.Equal(1600, (int)viewport["w"]!);
        Assert.Equal(900, (int)viewport["h"]!);
    }

    private void SetWindowSize(int width, int height)
    {
        typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_world.Game, width);
        typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_world.Game, height);
    }

    private void Play() => _world.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorSimulation;

    private static JObject Character(string where)
    {
        var holder = new Entity { Name = "character", RootComponent = new PlayerStartComponent() };
        holder.AddComponent(new CharacterControllerComponent());
        if (where != "child")
        {
            holder.RootComponent.LocalPosition = new Vector3(0f, 1000f, 0f);
            return Write(holder);
        }

        holder.RootComponent.LocalPosition = new Vector3(0f, 1000f, 0f);
        var group = new Entity { Name = "group", RootComponent = new PlayerStartComponent() };
        group.AddChild(holder);
        return Write(group);
    }

    private void RunOneFrame() => _world.Update(1f / 60f);

    private JObject Save()
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveWorld(_world, node);
        return node;
    }

    private Entity Open(JObject entityNode, bool referenced)
    {
        var entity = new Entity();
        entity.Load(entityNode);
        EditorWorldEditingService.AddEntityReference(_world,
            new EntityReference { AssetId = referenced ? Guid.NewGuid() : Guid.Empty, Name = entity.Name, Entity = entity });
        return entity;
    }

    private static JObject Rig(RootMotionMode mode)
    {
        var entity = new Entity { Name = "Rig", RootComponent = new SkinnedMeshComponent { RootMotionMode = mode } };
        entity.AddComponent(new CharacterControllerComponent());
        entity.AddComponent(new CharacterControllerRootMotionBridgeComponent());
        return Write(entity);
    }

    private static JObject SpriteEntity(Guid spriteId)
        => Write(new Entity { Name = "Sprite", RootComponent = new StaticSpriteComponent { SpriteAssetId = spriteId } });

    private static JObject Write(Entity entity)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        return JObject.Parse(node.ToString());
    }

    private void ChangeCatalog(string change, Guid heroId)
    {
        if (change == "rename")
        {
            AssetCatalog.RenameInternal(heroId, "renamed hero", out _, out _);
        }
        else
        {
            AddSprite("hero");
        }
    }

    private SpriteData AddSprite(string name)
    {
        var id = Guid.NewGuid();
        var data = new SpriteData(id) { Name = name, SpriteSheetAssetId = _sheetId };
        _manager.Register(id, data);
        AssetCatalog.AddInternal(id, name, $"{name}-{id}.sprite");
        _catalogIds.Add(id);
        return data;
    }
}
