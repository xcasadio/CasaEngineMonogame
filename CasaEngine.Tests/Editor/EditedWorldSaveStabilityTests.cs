using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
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

        // What the bridge asks for still drives the animation.
        var mesh = (SkinnedMeshComponent)entity.RootComponent!;
        Assert.Equal(RootMotionMode.Apply, ((IRootMotionDeltaSource)mesh).RootMotionMode);
        Assert.Equal(RootMotionMode.Observe, mesh.RootMotionMode);
    }

    [Fact]
    public void AnAuthoredRootMotionMode_IsSaved_BridgeOrNot_AndAChoiceOfTheAuthorDrivesTheScreen()
    {
        var entity = Open(Rig(RootMotionMode.Apply), referenced: false);
        var mesh = (SkinnedMeshComponent)entity.RootComponent!;

        RunOneFrame();
        Assert.Contains("\"root_motion_mode\": \"Apply\"", Save().ToString());

        mesh.RootMotionMode = RootMotionMode.Observe;

        Assert.Equal(RootMotionMode.Observe, ((IRootMotionDeltaSource)mesh).RootMotionMode);
        Assert.DoesNotContain("\"root_motion_mode\"", Save().ToString());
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
        // No gravity: a controller falls in the edited world too, which would move the entity.
        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.Gravity = 0f;
        controller.Settings = settings;
        entity.AddComponent(controller);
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
