using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The binding of the roles of a cutscene to entities when it is played (ADR-0302).</summary>
public sealed class CutsceneRoleBindingTests
{
    private const float Step = 0.1f;

    private long _frame;

    [Fact]
    public void TwoPlaysOfTheSameAsset_WithDifferentBindings_ActOnTheirOwnEntity()
    {
        var world = new World();
        Entity first = AddSprite(world, "First");
        Entity second = AddSprite(world, "Second");
        CutsceneAsset asset = HideAsset("$actor", "actor");

        world.CutsceneDirector.Play(asset, Bind(("actor", first)));
        Update(world);

        Assert.False(first.IsVisible);
        Assert.True(second.IsVisible);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));

        first.IsVisible = true;
        world.CutsceneDirector.Play(asset, Bind(("actor", second)));
        Update(world);

        Assert.True(first.IsVisible);
        Assert.False(second.IsVisible);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void TwoRoles_BoundToTwoEntitiesOfTheSameName_EachActOnTheirOwn()
    {
        var world = new World();
        Entity left = AddSprite(world, "Twin");
        Entity right = AddSprite(world, "Twin");
        var asset = new CutsceneAsset
        {
            Name = "Twins",
            Roles = { "left", "right" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new HideSpriteCutsceneActionData { EntityName = "$right" },
                    new TintSpriteCutsceneActionData { EntityName = "$left", Color = Color.Red, Duration = 1f },
                },
            },
        };

        world.CutsceneDirector.Play(asset, Bind(("left", left), ("right", right)));
        Update(world);

        Assert.True(left.IsVisible);
        Assert.False(right.IsVisible);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void ANameWithoutPrefix_StillFindsTheFirstEntityByName_WhateverTheBindings()
    {
        var world = new World();
        Entity first = AddSprite(world, "Twin");
        Entity second = AddSprite(world, "Twin");
        Entity bound = AddSprite(world, "Bound");
        var asset = new CutsceneAsset
        {
            Name = "ByName",
            Roles = { "actor" },
            RootAction = new HideSpriteCutsceneActionData { EntityName = "Twin" },
        };

        world.CutsceneDirector.Play(asset, Bind(("actor", bound)));
        Update(world);

        Assert.False(first.IsVisible);
        Assert.True(second.IsVisible);
        Assert.True(bound.IsVisible);
    }

    [Fact]
    public void AnUnboundRole_StartsNothing_AndTheMessageNamesTheRole()
    {
        var world = new World();
        Entity actor = AddSprite(world, "Actor");
        int started = 0;
        world.CutsceneDirector.ActionStarted += (in CutsceneActionNotification _) => started++;
        int ended = 0;
        world.CutsceneDirector.Ended += (_, _) => ended++;
        var asset = new CutsceneAsset
        {
            Name = "Pair",
            Roles = { "attacker", "target" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new HideSpriteCutsceneActionData { EntityName = "$attacker" },
                    new HideSpriteCutsceneActionData { EntityName = "$target" },
                },
            },
        };

        world.CutsceneDirector.Play(asset, Bind(("attacker", actor)));
        Update(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.False(world.CutsceneDirector.IsPlaying);
        Assert.True(actor.IsVisible);
        Assert.Equal(0, started);
        Assert.Equal(0, ended);
        CutsceneValidationMessage message = Assert.Single(snapshot.ValidationMessages);
        Assert.Equal(CutsceneValidationSeverity.Error, message.Severity);
        Assert.Contains("'target'", message.Message);
        Assert.DoesNotContain("'attacker'", message.Message);
    }

    [Fact]
    public void ARoleBoundToNull_IsUnbound_AndSoIsAnyRoleWithoutBindings()
    {
        var world = new World();
        CutsceneAsset asset = HideAsset("$actor", "actor");

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = null! });
        Assert.Equal(CutsceneRuntimeState.Invalid, State(world));

        world.CutsceneDirector.Play(asset);
        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Contains("'actor'", Assert.Single(snapshot.ValidationMessages).Message);

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>());
        Assert.Equal(CutsceneRuntimeState.Invalid, State(world));
    }

    [Fact]
    public void ACaseInsensitiveDictionary_DoesNotBindARoleOfAnotherCase_TheCheckReadsTheOrdinalCopy()
    {
        var world = new World();
        Entity entity = AddSprite(world, "First");
        CutsceneAsset asset = HideAsset("$actor", "actor");

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>(StringComparer.OrdinalIgnoreCase) { ["Actor"] = entity });

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Contains("'actor'", Assert.Single(snapshot.ValidationMessages).Message);
        Update(world);
        Assert.True(entity.IsVisible);

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>(StringComparer.OrdinalIgnoreCase) { ["actor"] = entity });
        Update(world);
        Assert.False(entity.IsVisible);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void AnUnboundRole_ReplacesAPlayInProgress_LikeAnyInvalidAsset()
    {
        var world = new World();
        Entity actor = AddSprite(world, "Actor");
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "Long", RootAction = new WaitCutsceneActionData { Seconds = 5f } });
        Update(world);
        CutsceneRuntimeState? ended = null;
        world.CutsceneDirector.Ended += (_, args) => ended = args.State;

        world.CutsceneDirector.Play(HideAsset("$actor", "actor"));

        Assert.Equal(CutsceneRuntimeState.Stopped, ended);
        Assert.Equal(CutsceneRuntimeState.Invalid, State(world));
        Assert.True(actor.IsVisible);
    }

    [Fact]
    public void ABindingOfARoleTheAssetDoesNotDeclare_IsIgnored()
    {
        var world = new World();
        Entity actor = AddSprite(world, "Actor");
        Entity other = AddSprite(world, "Other");

        world.CutsceneDirector.Play(HideAsset("$actor", "actor"), Bind(("actor", actor), ("spare", other)));
        Update(world);

        Assert.False(actor.IsVisible);
        Assert.True(other.IsVisible);
    }

    [Fact]
    public void ABoundEntityRemovedFromTheWorld_FailsTheActionLikeAnEntityNotFound()
    {
        var world = new World();
        Entity actor = AddSprite(world, "Actor");
        var asset = new CutsceneAsset
        {
            Name = "Late",
            Roles = { "actor" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new WaitCutsceneActionData { Seconds = 0.5f },
                    new HideSpriteCutsceneActionData { EntityName = "$actor" },
                },
            },
        };
        world.CutsceneDirector.Play(asset, Bind(("actor", actor)));
        Update(world);

        world.Entities.Remove(actor);
        for (int index = 0; index < 10; index++)
        {
            Update(world);
        }

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal("HideSprite: entity '$actor' was not found in the world.", snapshot.ActiveActionStopReason);
        Assert.True(actor.IsVisible);
    }

    [Fact]
    public void ARemovedEntity_IsNotReplacedByAnotherEntityOfTheSameName()
    {
        var world = new World();
        Entity actor = AddSprite(world, "Twin");
        Entity namesake = AddSprite(world, "Twin");
        var asset = new CutsceneAsset
        {
            Name = "Late",
            Roles = { "actor" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new WaitCutsceneActionData { Seconds = 0.5f },
                    new HideSpriteCutsceneActionData { EntityName = "$actor" },
                },
            },
        };
        world.CutsceneDirector.Play(asset, Bind(("actor", actor)));
        Update(world);

        world.Entities.Remove(actor);
        for (int index = 0; index < 10; index++)
        {
            Update(world);
        }

        Assert.Equal(CutsceneRuntimeState.Failed, State(world));
        Assert.True(namesake.IsVisible);
    }

    [Fact]
    public void TheBindingsAreCopied_ANewDictionaryEntryAfterPlayChangesNothing()
    {
        var world = new World();
        Entity actor = AddSprite(world, "Actor");
        Entity other = AddSprite(world, "Other");
        var roles = new Dictionary<string, Entity> { ["actor"] = actor };
        var asset = new CutsceneAsset
        {
            Name = "Late",
            Roles = { "actor" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new WaitCutsceneActionData { Seconds = 0.3f },
                    new HideSpriteCutsceneActionData { EntityName = "$actor" },
                },
            },
        };
        world.CutsceneDirector.Play(asset, roles);
        Update(world);

        roles["actor"] = other;
        for (int index = 0; index < 10; index++)
        {
            Update(world);
        }

        Assert.False(actor.IsVisible);
        Assert.True(other.IsVisible);
    }

    [Fact]
    public void TheBindings_DoNotOutliveTheirPlay()
    {
        var world = new World();
        Entity actor = AddSprite(world, "Actor");
        CutsceneDirector director = world.CutsceneDirector;
        CutsceneAsset asset = HideAsset("$actor", "actor");
        var waiting = new CutsceneAsset
        {
            Name = "Waiting",
            Roles = { "actor" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions = { new WaitCutsceneActionData { Seconds = 5f }, new HideSpriteCutsceneActionData { EntityName = "$actor" } },
            },
        };

        director.Play(asset, Bind(("actor", actor)));
        Assert.Same(actor, director.GetBoundEntity("actor"));
        Update(world);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
        Assert.Null(director.GetBoundEntity("actor"));

        director.Play(waiting, Bind(("actor", actor)));
        Update(world);
        director.Stop();
        Assert.Null(director.GetBoundEntity("actor"));

        director.Play(waiting, Bind(("actor", actor)));
        Update(world);
        director.Play(new CutsceneAsset { Name = "Plain", RootAction = new WaitCutsceneActionData { Seconds = 1f } });
        Assert.Null(director.GetBoundEntity("actor"));

        director.Play(waiting, Bind(("actor", actor)));
        director.Play(waiting, new Dictionary<string, Entity>());
        Assert.Equal(CutsceneRuntimeState.Invalid, State(world));
        Assert.Null(director.GetBoundEntity("actor"));
    }

    [Fact]
    public void AnEndedHandler_ThatPlaysTheAssetAgainWithOtherBindings_KeepsTheNewBindings()
    {
        var world = new World();
        Entity first = AddSprite(world, "First");
        Entity second = AddSprite(world, "Second");
        CutsceneAsset asset = HideAsset("$actor", "actor");
        int ended = 0;
        world.CutsceneDirector.Ended += (_, _) =>
        {
            ended++;
            if (ended == 1)
            {
                world.CutsceneDirector.Play(asset, Bind(("actor", second)));
            }
        };

        world.CutsceneDirector.Play(asset, Bind(("actor", first)));
        Update(world);
        Assert.False(first.IsVisible);
        Assert.True(second.IsVisible);
        Assert.Same(second, world.CutsceneDirector.GetBoundEntity("actor"));

        Update(world);

        Assert.False(second.IsVisible);
        Assert.Equal(2, ended);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void APlayWithoutRoles_IsTheSameWithOrWithoutAnEmptyBinding()
    {
        var world = new World();
        Entity hero = AddSprite(world, "Hero");
        var asset = new CutsceneAsset { Name = "Plain", RootAction = new HideSpriteCutsceneActionData { EntityName = "Hero" } };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>());
        Update(world);

        Assert.False(hero.IsVisible);
        Assert.Equal(CutsceneRuntimeState.Completed, State(world));
    }

    [Fact]
    public void ABoundRole_ReachesTheOtherActionsThatTargetAnEntity_AndMoveToFailsNamingTheReference()
    {
        var world = new World();
        Entity sprite = AddSprite(world, "Sprite");
        Entity plain = new() { Name = "Plain" };
        world.Entities.Add(plain);
        var asset = new CutsceneAsset
        {
            Name = "Many",
            Roles = { "sprite", "plain" },
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new ShowSpriteCutsceneActionData { EntityName = "$sprite" },
                    new MoveSpriteCutsceneActionData { EntityName = "$sprite", X = 5f, Y = 6f, Speed = 100f },
                    new TintSpriteCutsceneActionData { EntityName = "$sprite", Color = Color.Red, Duration = 1f },
                    new MoveToCutsceneActionData { EntityName = "$plain", Destination = Vector3.One },
                },
            },
        };

        world.CutsceneDirector.Play(asset, Bind(("sprite", sprite), ("plain", plain)));
        Update(world);

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'$plain'", snapshot.ActiveActionStopReason);
        Assert.Contains("CharacterControllerComponent", snapshot.ActiveActionStopReason);
        Assert.True(sprite.IsVisible);
    }

    private static CutsceneAsset HideAsset(string reference, params string[] roles)
    {
        var asset = new CutsceneAsset { Name = "Hide", RootAction = new HideSpriteCutsceneActionData { EntityName = reference } };
        asset.Roles.AddRange(roles);
        return asset;
    }

    private static Dictionary<string, Entity> Bind(params (string Role, Entity Entity)[] bindings)
    {
        var roles = new Dictionary<string, Entity>();
        foreach ((string role, Entity entity) in bindings)
        {
            roles[role] = entity;
        }

        return roles;
    }

    private static Entity AddSprite(World world, string name)
    {
        var entity = new Entity { Name = name, RootComponent = new StaticSpriteComponent() };
        world.Entities.Add(entity);
        return entity;
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    private void Update(World world)
    {
        _frame++;
        world.CoroutineManager.Update(new CoroutineUpdateContext(Step, Step, 1f, _frame));
    }
}
