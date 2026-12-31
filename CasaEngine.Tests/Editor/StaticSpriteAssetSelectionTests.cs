using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Physics;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Physics.Bepu;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>The image chosen for a static sprite (<c>SpriteAssetId</c>, what the inspector writes) is shown, saved and read back.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class StaticSpriteAssetSelectionTests : IDisposable
{
    private readonly AssetContentManager _manager = new();
    private readonly List<Guid> _catalogIds = new();
    private readonly PhysicsWorld _physics = new(useExternalViewManagement: false);
    private readonly World _world = Application.EntityLeavesWorldDetachTests.CreateWorld();
    private readonly Guid _sheetId = Guid.NewGuid();

    public StaticSpriteAssetSelectionTests()
    {
        var texture2dId = Guid.NewGuid();
        _manager.Register(texture2dId, (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D)));
        _manager.Register(_sheetId, new CasaEngine.Framework.Assets.Textures.Texture(texture2dId, null));
        _world.Game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
        typeof(CasaEngineGame).GetField("<AssetContentManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(_world.Game, _manager);
        typeof(World).GetProperty(nameof(World.PhysicsWorld))!.SetValue(_world, _physics);
    }

    public void Dispose()
    {
        foreach (var id in _catalogIds)
        {
            AssetCatalog.RemoveInternal(id, out _);
        }

        _physics.Dispose();
    }

    [Fact]
    public void ChoosingAnImageInAWorld_LoadsItAtOnce()
    {
        var data = AddSprite("chosen-now");
        var sprite = Enter(new StaticSpriteComponent());

        sprite.SpriteAssetId = data.Id;

        Assert.Same(data, Shown(sprite));
        Assert.Equal(1, Bodies(sprite));
    }

    [Fact]
    public void TheChosenImage_IsSaved_AndReadBack()
    {
        var data = AddSprite("chosen-saved");
        var sprite = Enter(new StaticSpriteComponent());
        sprite.SpriteAssetId = data.Id;

        var node = Save(sprite);
        var read = Enter(Load(node));

        Assert.Contains("chosen-saved", node.ToString());
        Assert.Contains("sprite_asset_id", node.ToString());
        Assert.Equal(data.Id, read.SpriteAssetId);
        Assert.Same(data, Shown(read));
    }

    [Fact]
    public void AnImageChosenOutsideAWorld_IsSaved()
    {
        var data = AddSprite("chosen-outside");
        var sprite = new StaticSpriteComponent { SpriteAssetId = data.Id };

        var read = Enter(Load(Save(sprite)));

        Assert.Same(data, Shown(read));
    }

    [Fact]
    public void GoingBack_AsUndoAndRedoDo_ShowsTheImageOfTheId()
    {
        var first = AddSprite("first");
        var second = AddSprite("second");
        var sprite = Enter(new StaticSpriteComponent());

        sprite.SpriteAssetId = first.Id;
        sprite.SpriteAssetId = second.Id;
        sprite.SpriteAssetId = first.Id;
        Assert.Same(first, Shown(sprite));

        sprite.SpriteAssetId = Guid.Empty;
        Assert.Null(Shown(sprite));
        Assert.Equal(0, Bodies(sprite));
        Assert.Contains("\"spriteDataName\": \"null\"", Save(sprite).ToString());

        sprite.SpriteAssetId = second.Id;
        Assert.Same(second, Shown(sprite));
        Assert.Equal(1, Bodies(sprite));
    }

    [Fact]
    public void AnImageWithTheNameOfAnother_IsReadBackAsTheChosenOne()
    {
        var chosen = AddSprite("homonym");
        var other = AddSprite("homonym");
        var sprite = Enter(new StaticSpriteComponent());
        sprite.SpriteAssetId = chosen.Id;

        var read = Enter(Load(Save(sprite)));

        Assert.Same(chosen, Shown(read));
        Assert.NotSame(other, Shown(read));
    }

    [Fact]
    public void AnAssetThatCannotBeLoaded_LeavesTheCurrentImage()
    {
        var data = AddSprite("kept");
        var broken = Guid.NewGuid();
        AssetCatalog.AddInternal(broken, "broken", "no-such-file.sprite");
        _catalogIds.Add(broken);
        var sprite = Enter(new StaticSpriteComponent());
        sprite.SpriteAssetId = data.Id;

        sprite.SpriteAssetId = broken;

        Assert.Equal(data.Id, sprite.SpriteAssetId);
        Assert.Same(data, Shown(sprite));
    }

    [Fact]
    public void AnOldFileWithOnlyTheName_LoadsAsBefore()
    {
        var data = AddSprite("old-world");
        var node = Save(new StaticSpriteComponent());
        node.DescendantsAndSelf().OfType<JProperty>().Single(property => property.Name == "spriteDataName").Value = "old-world";

        var read = Enter(Load(node));

        Assert.Same(data, Shown(read));
        Assert.Equal(data.Id, read.SpriteAssetId);
    }

    [Fact]
    public void ReloadingASprite_LeavesTheSpriteOfTheSameNameAlone()
    {
        var shown = AddSprite("twin");
        var other = AddSprite("twin");
        var sprite = Enter(new StaticSpriteComponent());
        sprite.SpriteAssetId = shown.Id;

        Assert.False(sprite.ReloadSpriteAsset(other.Id, other));

        Assert.Same(shown, Shown(sprite));
    }

    // A file copied before a copy got its own id (ADR-0577) holds the id of its original.
    [Fact]
    public void ReloadingASprite_LeavesACopyThatKeptItsIdInTheFileAlone()
    {
        var original = AddSprite("original");
        var copy = AddSprite("copy", contentId: original.Id);
        var sprite = Enter(new StaticSpriteComponent());
        sprite.SpriteAssetId = copy.AssetId;

        Assert.False(sprite.ReloadSpriteAsset(original.Id, original));

        Assert.Same(copy, Shown(sprite));
    }

    private SpriteData AddSprite(string name, Guid contentId)
    {
        var id = Guid.NewGuid();
        var data = new SpriteData(contentId) { Name = name, AssetId = id, SpriteSheetAssetId = _sheetId };
        data.CollisionShapes.Add(new Collision2d { Shape = new ShapeRectangle(1f, 1f), ProfileName = CollisionProfileNames.AttackVolume });
        _manager.Register(id, data);
        AssetCatalog.AddInternal(id, name, $"{name}-{id}.sprite");
        _catalogIds.Add(id);
        return data;
    }

    private SpriteData AddSprite(string name)
    {
        var id = Guid.NewGuid();
        var data = new SpriteData(id) { Name = name, SpriteSheetAssetId = _sheetId };
        data.CollisionShapes.Add(new Collision2d { Shape = new ShapeRectangle(1f, 1f), ProfileName = CollisionProfileNames.AttackVolume });
        _manager.Register(id, data);
        AssetCatalog.AddInternal(id, name, $"{name}-{id}.sprite");
        _catalogIds.Add(id);
        return data;
    }

    private StaticSpriteComponent Enter(StaticSpriteComponent sprite)
    {
        var entity = sprite.Owner ?? new Entity { Name = "Sprite", RootComponent = sprite };
        EditorWorldEditingService.AddEntityReference(_world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return sprite;
    }

    private static JObject Save(StaticSpriteComponent sprite)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(sprite.Owner ?? new Entity { Name = "Sprite", RootComponent = sprite }, node);
        return node;
    }

    private static StaticSpriteComponent Load(JObject node)
    {
        var entity = new Entity();
        entity.Load(JObject.Parse(node.ToString()));
        return (StaticSpriteComponent)entity.RootComponent!;
    }

    private static object? Shown(StaticSpriteComponent sprite) => Field(sprite, "_spriteData");

    private static int Bodies(StaticSpriteComponent sprite) => ((System.Collections.ICollection)Field(sprite, "_collisionObjects")!).Count;

    private static object? Field(StaticSpriteComponent sprite, string name)
        => typeof(StaticSpriteComponent).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sprite);
}
