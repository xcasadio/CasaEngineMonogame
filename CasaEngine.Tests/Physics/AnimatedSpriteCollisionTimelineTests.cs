using CasaEngine.Core.Logging;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.Textures;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Physics;

[Collection(ProjectEnvironmentCollection.Name)]
public class AnimatedSpriteCollisionTimelineTests
{
    [Fact]
    public void CollisionBodies_ArePooledAcrossLoopCycles()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);

        var animation = new Animation2dData { AnimationType = AnimationType.Loop };
        animation.CollisionKeyframes.Add(BuildKeyframe(0f, new ColliderFixture(new Box()) { Tag = "startup" }));
        animation.CollisionKeyframes.Add(BuildKeyframe(0.5f, new ColliderFixture(new Box()) { Tag = "active" }));
        animation.Events.Add(new AnimationEventAsset(1f, "End"));

        var component = CreateAnimatedSprite(physicsWorldContext, animation, out _);

        var firstCycleBodies = new List<PhysicsBody>();
        var secondCycleBodies = new List<PhysicsBody>();

        //Two full cycles of 1s, sampled every 0.25s.
        for (int step = 0; step < 8; step++)
        {
            component.Update(0.25f);
            var bodies = step < 4 ? firstCycleBodies : secondCycleBodies;
            bodies.Add(Assert.Single(GetActiveCollisionBodies(component)));
        }

        //Both keyframes are visited in each cycle, and the second cycle reuses the very same bodies.
        Assert.Equal(2, firstCycleBodies.Distinct().Count());
        Assert.Equal(firstCycleBodies, secondCycleBodies);
        Assert.Equal(2, CountCachedBodies(component));

        component.Detach();
    }

    [Fact]
    public void AnUnknownCollisionProfile_GivesATriggerBody_AndOneWarningOverSeveralLoops()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var animation = new Animation2dData { Name = "clip-with-a-lost-profile" };
        animation.CollisionKeyframes.Add(BuildKeyframe(0f, new ColliderFixture(new Box()) { ProfileName = "RenamedAway" }));
        animation.CollisionKeyframes.Add(BuildKeyframe(0.5f, new ColliderFixture(new Box()) { ProfileName = "RenamedAway" }));
        var warnings = new WarningLogger();
        Logs.AddLogger(warnings);
        try
        {
            var component = CreateAnimatedSprite(physicsWorldContext, animation, out _);
            for (int step = 0; step < 8; step++)
            {
                component.Update(0.25f);
            }

            var body = Assert.Single(GetActiveCollisionBodies(component));
            Assert.Equal(
                GameSettings.PhysicsEngineSettings.CollisionProfiles.GetResolved(CollisionProfileIds.Trigger).GroupBit,
                body.CollisionProfile.GroupBit);
            component.Detach();
        }
        finally
        {
            Logs.RemoveLogger(warnings);
        }

        var warning = Assert.Single(warnings.Messages, message => message.Contains("RenamedAway"));
        Assert.Contains("clip-with-a-lost-profile", warning);
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Messages { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Messages.Add(msg);
        public void WriteError(string msg) { }
    }

    [Fact]
    public void CollisionSet_CreatesOneBodyPerCollisionProfile()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);

        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f,
            new ColliderFixture(new Box()) { ProfileName = CollisionProfileNames.AttackVolume, Tag = "sword" },
            new ColliderFixture(new Box()) { ProfileName = CollisionProfileNames.DamageableVolume, Tag = "head" },
            new ColliderFixture(new Box()) { ProfileName = CollisionProfileNames.AttackVolume, Tag = "shield_bash" }));

        var component = CreateAnimatedSprite(physicsWorldContext, animation, out _);

        var bodies = GetActiveCollisionBodies(component);
        Assert.Equal(2, bodies.Count);

        var profiles = GameSettings.PhysicsEngineSettings.CollisionProfiles;
        Assert.Equal(profiles.GetResolved(CollisionProfileIds.AttackVolume).GroupBit, bodies[0].CollisionProfile.GroupBit);
        Assert.Equal(profiles.GetResolved(CollisionProfileIds.DamageableVolume).GroupBit, bodies[1].CollisionProfile.GroupBit);

        //The two attack fixtures share one compound body, the damageable one stands alone.
        Assert.True(bodies[0].IsCompound);
        Assert.Equal(2, bodies[0].FixtureCount);
        Assert.Equal("sword", bodies[0].GetFixtureTag(0));
        Assert.Equal("shield_bash", bodies[0].GetFixtureTag(1));
        Assert.False(bodies[1].IsCompound);

        component.Detach();
    }

    [Fact]
    public void CollisionBodies_StayInTheLogicalSpaceUnderARenderProjection()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true, new TopDownElevationSimulationSpacePolicy());

        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f,
            new ColliderFixture(new Box()) { LocalPosition = new Vector3(0f, 0f, 1.5f), Tag = "hurt" }));

        var logicalPosition = new Vector3(10f, 4f, 2f);
        var component = CreateAnimatedSprite(physicsWorldContext, animation, out var root,
            logicalPosition: logicalPosition, underRenderProjection: true);

        var body = Assert.Single(GetActiveCollisionBodies(component));

        //The body sits on the logical pose of the entity root, fixture pose included.
        Assert.Equal(logicalPosition, body.WorldTransform.Translation);
        Assert.Equal(new Vector3(0f, 0f, 1.5f), body.GetFixtureLocalTransform(0).Translation);
        Assert.Equal(logicalPosition, root.WorldMatrixNoScale.Translation);

        //While the visual under the projection renders somewhere else entirely: (X, -(Y - Z), 0).
        Assert.Equal(new Vector3(10f, -2f, 0f), component.WorldMatrixNoScale.Translation);

        component.Detach();
    }

    [Fact]
    public void Contacts_CarryTheTagOfTheTimelineFixture()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);

        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f,
            new ColliderFixture(new Box()) { ProfileName = CollisionProfileNames.AttackVolume, Tag = "sword" }));

        var component = CreateAnimatedSprite(physicsWorldContext, animation, out _);

        var target = new CollisionComponent();
        target.PhysicsDefinition.PhysicsType = PhysicsType.Kinetic;
        target.Fixtures.Add(new ColliderFixture(new Box()) { Tag = "torso" });
        CreateEntityWithCollisionComponent(physicsWorldContext, target, new Vector3(0.5f, 0f, 0f));

        physicsWorldContext.Update(1f / 60f);

        var collision = Assert.Single(target.Collisions);
        var contactPoints = physicsWorldContext.GetContactPoints(collision);
        Assert.NotEmpty(contactPoints);

        foreach (var contactPoint in contactPoints)
        {
            Assert.Contains(contactPoint.FixtureTagA, new[] { "sword", "torso" });
            Assert.Contains(contactPoint.FixtureTagB, new[] { "sword", "torso" });
            Assert.NotEqual(contactPoint.FixtureTagA, contactPoint.FixtureTagB);
        }

        component.Detach();
        target.DisablePhysics();
    }

    [Fact]
    public void CreatePhysicsForEachFrame_False_ActivatesNoCollisionSet()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);

        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f, new ColliderFixture(new Box())));

        var component = CreateAnimatedSprite(physicsWorldContext, animation, out _, createPhysicsForEachFrame: false);

        Assert.Null(GetActiveCollisionBodiesOrNull(component));
        Assert.Equal(0, CountCachedBodies(component));

        component.Detach();
    }

    /// <summary>
    /// Regression for the ghost hitbox left behind when a weapon entity is disabled right after its
    /// "Once" swing animation reaches its last collision keyframe (e.g. MeleeWeapon.UnAttachWeapon):
    /// a disabled owner must never keep re-creating/owning active collision bodies, even though the
    /// entity keeps being ticked (IsEnabled does not gate Entity.Update).
    /// </summary>
    [Fact]
    public void DisabledOwner_KeepsNoActiveCollisionBodies_EvenWhenUpdated()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);

        var animation = new Animation2dData { AnimationType = AnimationType.Once };
        animation.CollisionKeyframes.Add(BuildKeyframe(0.2f, new ColliderFixture(new Box()) { Tag = "swing" }));

        var component = CreateAnimatedSprite(physicsWorldContext, animation, out _);

        //Play past the end of the "Once" animation: it stays parked on its last collision keyframe.
        component.Update(0.25f);
        Assert.Single(GetActiveCollisionBodies(component));

        component.Owner.IsEnabled = false;
        Assert.Null(GetActiveCollisionBodiesOrNull(component));

        var countBeforeUpdates = physicsWorldContext.CollisionObjectCount;
        for (int i = 0; i < 5; i++)
        {
            component.Update(1f / 60f);
        }

        //This is exactly the frame sequence that used to recreate the last keyframe's bodies.
        var bodiesAfterUpdatesWhileDisabled = GetActiveCollisionBodiesOrNull(component);
        Assert.True(bodiesAfterUpdatesWhileDisabled == null || bodiesAfterUpdatesWhileDisabled.Count == 0);
        Assert.Equal(countBeforeUpdates, physicsWorldContext.CollisionObjectCount);

        //Symmetric path: re-enabling brings the current keyframe's bodies back.
        component.Owner.IsEnabled = true;
        Assert.Single(GetActiveCollisionBodies(component));

        component.Detach();
    }

    [Fact]
    public void UpdateCurrentSprite_TracksTheDrawnSpriteAndDirtiesTheBoundingBox()
    {
        var firstSpriteId = Guid.NewGuid();
        var secondSpriteId = Guid.NewGuid();

        var animation = new Animation2dData();
        animation.Parts.Add(new Animation2dPartData { Id = "body", DefaultVisible = true, DefaultSpriteId = firstSpriteId });
        var spriteTrack = new Animation2dTrackData
        {
            TargetPartId = "body",
            Property = Animation2dTrackProperty.Sprite,
        };
        spriteTrack.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(0f, firstSpriteId));
        spriteTrack.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(0.5f, secondSpriteId));
        animation.Tracks.Add(spriteTrack);

        var component = new AnimatedSpriteComponent();
        component.AddAnimation(new Animation2d(animation));
        component.SetCurrentAnimation(0, true);

        Assert.Equal(firstSpriteId, GetPrivateField<Guid>(component, "_currentSpriteId"));

        GetSampler(component).Seek(0.5f);
        component.ClearBoundingBoxDirtyRecursive();

        InvokePrivate(component, "UpdateCurrentSprite");

        Assert.Equal(secondSpriteId, GetPrivateField<Guid>(component, "_currentSpriteId"));
        Assert.True(component.IsBoundingBoxDirty);
    }

    /// <summary>
    /// The editor hot-reload path still refreshes the cached sprite of an animation, and does no
    /// collision work: collision volumes come from the timeline now.
    /// </summary>
    [Fact]
    public void ReloadSpriteAsset_RefreshesTheCachedSpriteOfAnOwnedSpriteId()
    {
        var spriteAssetId = Guid.NewGuid();
        var assetContentManager = CreateAssetContentManagerWithOneTexture(out var spriteSheetAssetId);

        var component = new AnimatedSpriteComponent();
        SetPrivateField(component, "_assetContentManager", assetContentManager);
        GetPrivateField<Dictionary<Guid, SpriteData>>(component, "_spriteDataById")
            .Add(spriteAssetId, new SpriteData { SpriteSheetAssetId = spriteSheetAssetId });

        var reloadedSpriteData = new SpriteData { Name = "reloaded", SpriteSheetAssetId = spriteSheetAssetId };

        Assert.False(component.ReloadSpriteAsset(Guid.NewGuid(), reloadedSpriteData));
        Assert.True(component.ReloadSpriteAsset(spriteAssetId, reloadedSpriteData));

        Assert.Same(reloadedSpriteData, GetPrivateField<Dictionary<Guid, SpriteData>>(component, "_spriteDataById")[spriteAssetId]);
        Assert.NotNull(GetPrivateField<Dictionary<Guid, Sprite>>(component, "_spriteById")[spriteAssetId]);
    }

    // ---- ADR-0257: the timeline bodies exist while the component is active (task B5, G2) ----

    /// <summary>
    /// A real world with a real physics world, and a grandparent, a parent and a child entity whose root is an animated
    /// sprite parked on a collision keyframe (an animation that plays once, played to its end): the entities have not entered.
    /// </summary>
    private sealed class ActivityRig : IDisposable
    {
        public ActivityRig()
        {
            Physics = new PhysicsWorld(useExternalViewManagement: false);
            World = Application.EntityLeavesWorldDetachTests.CreateWorld();
            SetProperty(World, nameof(CasaEngine.Framework.Scene.World.World.PhysicsWorld), Physics);

            var animation = new Animation2dData { AnimationType = AnimationType.Once };
            animation.CollisionKeyframes.Add(BuildKeyframe(0.2f, new ColliderFixture(new Box()) { Tag = "swing" }));
            Sprite = new AnimatedSpriteComponent { CreatePhysicsForEachFrame = true };
            Sprite.AddAnimation(new Animation2d(animation));

            Child = new Entity { Name = "child", RootComponent = Sprite };
            Parent = new Entity { Name = "parent", RootComponent = new TestSceneComponent() };
            Grandparent = new Entity { Name = "grandparent", RootComponent = new TestSceneComponent() };
            Parent.AddChild(Child);
            Grandparent.AddChild(Parent);
        }

        public PhysicsWorld Physics { get; }
        public CasaEngine.Framework.Scene.World.World World { get; }
        public AnimatedSpriteComponent Sprite { get; }
        public Entity Child { get; }
        public Entity Parent { get; }
        public Entity Grandparent { get; }

        public void Enter()
        {
            CasaEngine.EditorServices.EditorWorldEditingService.AddEntityReference(World,
                new CasaEngine.Framework.Scene.Entities.EntityReference { AssetId = Guid.Empty, Entity = Grandparent });
            // The animation is played to its end: it stays parked on its last collision keyframe.
            Sprite.Update(0.25f);
        }

        public void Dispose() => Physics.Dispose();
    }

    [Fact]
    public void Entry_HasTheBodiesOfTheCurrentKeyframe_OnlyOnceTheEntityIsActive()
    {
        using var rig = new ActivityRig();
        rig.Child.IsEnabled = false;

        rig.Enter();

        // Entered disabled: the sprite samples its timeline (it is not updated, here a direct call), but holds no body.
        Assert.Null(GetActiveCollisionBodiesOrNull(rig.Sprite));
        Assert.Equal(0, rig.Physics.CollisionObjectCount);

        rig.Child.IsEnabled = true;

        Assert.Single(GetActiveCollisionBodies(rig.Sprite));
        Assert.Equal(1, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void UnderAScaledParent_TheTimelineBodiesAreWhereTheEntityIsDrawn()
    {
        using var rig = new ActivityRig();
        rig.Parent.RootComponent!.LocalScale = new Microsoft.Xna.Framework.Vector3(3f);
        rig.Sprite.LocalPosition = new Microsoft.Xna.Framework.Vector3(10f, 0f, 0f);

        rig.Enter();

        var place = GetActiveCollisionBodies(rig.Sprite)[0].WorldTransform.Translation;
        Assert.Equal(30f, place.X, 3);
    }

    [Theory]
    [InlineData("self")]
    [InlineData("parent")]
    [InlineData("grandparent")]
    public void DisablingTheEntityOrAnAncestor_DestroysTheBodies_AndEnablingRebuildsThemOnce(string whichEntity)
    {
        using var rig = new ActivityRig();
        rig.Enter();
        Assert.Single(GetActiveCollisionBodies(rig.Sprite));
        Assert.Equal(1, rig.Physics.CollisionObjectCount);
        var toggled = whichEntity switch { "self" => rig.Child, "parent" => rig.Parent, _ => rig.Grandparent };

        toggled.IsEnabled = false;

        Assert.Null(GetActiveCollisionBodiesOrNull(rig.Sprite));
        Assert.Equal(0, rig.Physics.CollisionObjectCount);

        // The direct calls of a game on a component that is not active do not bring them back.
        rig.Sprite.SeekCurrentAnimation(0.25f);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);

        toggled.IsEnabled = true;

        Assert.Single(GetActiveCollisionBodies(rig.Sprite));
        Assert.Equal(1, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void EveryExitPath_RemovesTheBodies()
    {
        // RemoveEntityImmediate.
        using (var rig = new ActivityRig())
        {
            rig.Enter();
            CasaEngine.EditorServices.EditorWorldEditingService.RemoveEntity(rig.World, rig.Grandparent);
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
            Assert.Null(GetActiveCollisionBodiesOrNull(rig.Sprite));
        }

        // ClearEntities.
        using (var rig = new ActivityRig())
        {
            rig.Enter();
            rig.World.ClearEntities(clearReferences: true);
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
        }

        // Destroy of the child entity then the world update.
        using (var rig = new ActivityRig())
        {
            rig.Enter();
            rig.Child.Destroy();
            rig.World.Update(1f / 60f);
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
        }

        // Removal of the child entity from its parent.
        using (var rig = new ActivityRig())
        {
            rig.Enter();
            rig.Parent.RemoveChild(rig.Child);
            Assert.Equal(0, rig.Physics.CollisionObjectCount);
        }
    }

    [Fact]
    public void ADisabledEntity_KeepsNoBody_WhenItsAnimationChangesOrIsSeeked()
    {
        using var rig = new ActivityRig();
        rig.Enter();
        rig.Parent.IsEnabled = false;

        rig.Sprite.SetCurrentAnimation(0, forceReset: true);
        rig.Sprite.SeekCurrentAnimation(0.25f);

        Assert.Equal(0, rig.Physics.CollisionObjectCount);

        rig.Parent.IsEnabled = true;

        Assert.Equal(1, rig.Physics.CollisionObjectCount);
    }

    // ---- ADR-0432 amendment: the bodies of a sprite that is not the root are where it is drawn ----

    [Fact]
    public void OffsetSprite_TheBodiesFollowTheSpriteAndTheRoot()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var component = CreateAnimatedSprite(physicsWorldContext, BuildOneFixtureAnimation(), out var root,
            logicalPosition: new Vector3(10f, 4f, 0f),
            configure: sprite =>
            {
                sprite.LocalPosition = new Vector3(3f, 2f, 0f);
                sprite.LocalScale = new Vector3(2f);
            });

        var body = Assert.Single(GetActiveCollisionBodies(component));
        AssertPlace(new Vector3(13f, 6f, 0f), body);
        // The scale of the sprite changes neither the place nor the size of the volumes.
        Assert.Equal(new Vector3(0f, 0f, 1.5f), body.GetFixtureLocalTransform(0).Translation);

        component.LocalPosition = new Vector3(-1f, 0f, 0f);
        root.LocalPosition = new Vector3(20f, 0f, 0f);
        component.Update(0f);

        AssertPlace(new Vector3(19f, 0f, 0f), body);
        component.Detach();
    }

    // The image of an animated sprite never turns with its component: neither do the volumes of one that is not the root.
    [Theory]
    [InlineData(0f, 31f, 0f)]
    [InlineData(MathHelper.PiOver2, 30f, 1f)]
    public void TurnedSprite_TheVolumesStayOnTheImage(float rootAngle, float centreX, float centreY)
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f,
            new ColliderFixture(new Box()) { LocalPosition = new Vector3(20f, 0f, 0f) }));

        var component = CreateAnimatedSprite(physicsWorldContext, animation, out _,
            logicalPosition: new Vector3(10f, 0f, 0f),
            configure: sprite =>
            {
                sprite.Parent!.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, rootAngle);
                sprite.LocalPosition = new Vector3(1f, 0f, 0f);
                sprite.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
            });

        AssertFixtureCentre(new Vector3(centreX, centreY, 0f), Assert.Single(GetActiveCollisionBodies(component)));
        component.Detach();
    }

    // The place and the volume offset follow the mirror of the parent, as the image does (ADR-0458).
    [Fact]
    public void OffsetSprite_UnderAMirroredParent_TheBodiesAreAtTheDrawnPlaceWithoutRotation()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var parent = new Entity { RootComponent = new TestSceneComponent { LocalScale = new Vector3(-1f, 1f, 1f) } };
        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f,
            new ColliderFixture(new Box()) { LocalPosition = new Vector3(20f, 0f, 0f) }));
        var component = CreateAnimatedSprite(physicsWorldContext, animation, out _,
            logicalPosition: new Vector3(10f, 0f, 0f),
            configure: sprite =>
            {
                sprite.LocalPosition = new Vector3(1f, 0f, 0f);
                sprite.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
            });

        parent.AddChild(component.Owner);
        component.Update(0f);

        AssertFixtureCentre(new Vector3(-31f, 0f, 0f), Assert.Single(GetActiveCollisionBodies(component)));
        component.Detach();
    }

    [Fact]
    public void OffsetSprite_AKeyframeChange_PlacesTheIncomingBodiesOnTheImage()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var animation = new Animation2dData { AnimationType = AnimationType.Loop };
        animation.CollisionKeyframes.Add(BuildKeyframe(0f,
            new ColliderFixture(new Box()) { LocalPosition = new Vector3(20f, 0f, 0f) }));
        animation.CollisionKeyframes.Add(BuildKeyframe(0.5f,
            new ColliderFixture(new Box()) { LocalPosition = new Vector3(0f, 30f, 0f) }));
        animation.Events.Add(new AnimationEventAsset(1f, "End"));
        var component = CreateAnimatedSprite(physicsWorldContext, animation, out _,
            configure: sprite =>
            {
                sprite.LocalPosition = new Vector3(1f, 2f, 0f);
                sprite.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
            });
        var first = Assert.Single(GetActiveCollisionBodies(component));
        AssertFixtureCentre(new Vector3(21f, 2f, 0f), first);

        component.Update(0.75f);
        AssertFixtureCentre(new Vector3(1f, 32f, 0f), Assert.Single(GetActiveCollisionBodies(component)));

        component.LocalPosition = new Vector3(5f, 0f, 0f);
        component.Update(0.5f);
        Assert.Same(first, Assert.Single(GetActiveCollisionBodies(component)));
        AssertFixtureCentre(new Vector3(25f, 0f, 0f), first);
        component.Detach();
    }

    [Fact]
    public void OffsetSprite_OfAChildEntity_UnderAStretchedParent_TheBodiesAreWhereItIsDrawn()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var parentRoot = new TestSceneComponent { LocalPosition = new Vector3(100f, 0f, 0f), LocalScale = new Vector3(3f, 2f, 1f) };
        var parent = new Entity { RootComponent = parentRoot };
        var component = CreateAnimatedSprite(physicsWorldContext, BuildOneFixtureAnimation(), out _,
            logicalPosition: new Vector3(10f, 0f, 0f),
            configure: sprite => sprite.LocalPosition = new Vector3(1f, 1f, 0f));

        parent.AddChild(component.Owner);
        component.Update(0f);

        AssertPlace(new Vector3(133f, 2f, 0f), Assert.Single(GetActiveCollisionBodies(component)));
        component.Detach();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OffsetSprite_UnderAProjectionOfTheSameSpace_TheBodiesAreAtTheDrawnPlaceWithoutTheSnap(bool snapToPixel)
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var component = CreateAnimatedSprite(physicsWorldContext, BuildOneFixtureAnimation(), out _,
            logicalPosition: new Vector3(10.5f, 4.25f, 0f), underRenderProjection: true, snapToPixel: snapToPixel,
            configure: sprite => sprite.LocalPosition = new Vector3(3f, 2f, 0f));

        AssertPlace(new Vector3(13.5f, 6.25f, 0f), Assert.Single(GetActiveCollisionBodies(component)));
        component.Detach();
    }

    [Fact]
    public void OffsetSprite_UnderAProjectionOfAnotherSpace_TheBodiesStayOnTheRoot()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true, new TopDownElevationSimulationSpacePolicy());
        var logicalPosition = new Vector3(10f, 4f, 2f);
        var component = CreateAnimatedSprite(physicsWorldContext, BuildOneFixtureAnimation(), out _,
            logicalPosition: logicalPosition, underRenderProjection: true,
            configure: sprite => sprite.LocalPosition = new Vector3(3f, 5f, 0f));

        AssertPlace(logicalPosition, Assert.Single(GetActiveCollisionBodies(component)));
        component.Detach();
    }

    [Fact]
    public void RootSprite_TheBodiesHaveThePhysicsMatrixOfTheRoot()
    {
        using var rig = new ActivityRig();
        rig.Parent.RootComponent!.LocalScale = new Vector3(3f, 2f, 1f);
        rig.Sprite.LocalPosition = new Vector3(10f, 1f, 0f);
        rig.Enter();

        AssertPlace(new Vector3(30f, 2f, 0f), Assert.Single(GetActiveCollisionBodies(rig.Sprite)));
    }

    [Fact]
    public void OffsetSprite_InSteadyState_AllocatesNothing()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var component = CreateAnimatedSprite(physicsWorldContext, BuildOneFixtureAnimation(), out _,
            underRenderProjection: true, snapToPixel: true,
            configure: sprite => sprite.LocalPosition = new Vector3(3f, 2f, 0f));
        for (var i = 0; i < 100; i++)
        {
            component.Update(1f / 60f);
        }

        var before = AllocationWindow.Start();
        for (var i = 0; i < 1000; i++)
        {
            component.Update(1f / 60f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        component.Detach();
    }

    // A volume off the origin and turned by 30 degrees, mirrored as the image is (ADR-0458).
    [Theory]
    [InlineData(-1f, 1f, -20f, 5f, -30f)]
    [InlineData(1f, -1f, 20f, -5f, -30f)]
    [InlineData(-2f, -3f, -20f, -5f, 30f)]
    public void AMirroredSprite_TheVolumesAreMirroredAsTheImage(float x, float y, float centreX, float centreY, float degrees)
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var component = CreateAnimatedSprite(physicsWorldContext, BuildTurnedFixtureAnimation(), out _,
            configure: sprite => sprite.Parent!.LocalScale = new Vector3(x, y, 1f));

        var body = Assert.Single(GetActiveCollisionBodies(component));

        AssertFixtureCentre(new Vector3(centreX, centreY, 0f), body);
        var right = Vector3.TransformNormal(Vector3.UnitX, body.GetFixtureLocalTransform(0) * body.WorldTransform);
        var (sin, cos) = MathF.SinCos(MathHelper.ToRadians(degrees));
        // A box is symmetric: the sign of its axis does not matter.
        Assert.Equal(1f, MathF.Abs(Vector3.Dot(Vector3.Normalize(right), new Vector3(cos, sin, 0f))), 4);
        component.Detach();
    }

    [Fact]
    public void AMirrorSetInPlay_MirrorsTheVolumes_AndSettingItBackReusesTheBodies()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var component = CreateAnimatedSprite(physicsWorldContext, BuildTurnedFixtureAnimation(), out var root);
        var first = Assert.Single(GetActiveCollisionBodies(component));

        root.LocalScale = new Vector3(-1f, 1f, 1f);
        component.Update(0f);
        var mirrored = Assert.Single(GetActiveCollisionBodies(component));
        AssertFixtureCentre(new Vector3(-20f, 5f, 0f), mirrored);
        Assert.Equal(1, physicsWorldContext.CollisionObjectCount);

        root.LocalScale = Vector3.One;
        component.Update(0f);
        Assert.Same(first, Assert.Single(GetActiveCollisionBodies(component)));
        root.LocalScale = new Vector3(-1f, 1f, 1f);
        component.Update(0f);
        Assert.Same(mirrored, Assert.Single(GetActiveCollisionBodies(component)));
        Assert.Equal(2, CountCachedBodies(component));
        component.Detach();
        Assert.Equal(0, physicsWorldContext.CollisionObjectCount);
    }

    [Theory]
    [InlineData(0f, 1f, 1f)]
    [InlineData(1f, 0f, 1f)]
    [InlineData(1f, 1f, 0f)]
    public void ASpriteOfNoSize_HasNoBodyUntilItHasASize(float x, float y, float z)
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var component = CreateAnimatedSprite(physicsWorldContext, BuildTurnedFixtureAnimation(), out var root,
            configure: sprite => sprite.Parent!.LocalScale = new Vector3(x, y, z));

        component.Update(0f);
        Assert.Equal(0, physicsWorldContext.CollisionObjectCount);

        root.LocalScale = Vector3.One;
        component.Update(0f);
        Assert.Single(GetActiveCollisionBodies(component));
        Assert.Equal(1, physicsWorldContext.CollisionObjectCount);

        // A body that exists stays when the size becomes zero.
        root.LocalScale = new Vector3(0f, 1f, 1f);
        component.Update(0f);
        Assert.Equal(1, physicsWorldContext.CollisionObjectCount);
        component.Detach();
    }

    [Fact]
    public void APausedSpriteOfNoSize_GetsItsBodyOnceItHasASize()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var component = CreateAnimatedSprite(physicsWorldContext, BuildTurnedFixtureAnimation(), out var root,
            configure: sprite =>
            {
                sprite.Parent!.LocalScale = new Vector3(0f, 1f, 1f);
                sprite.IsPlaybackPaused = true;
            });

        root.LocalScale = Vector3.One;
        component.Update(0f);

        Assert.Single(GetActiveCollisionBodies(component));
        component.Detach();
    }

    private static Animation2dData BuildTurnedFixtureAnimation()
    {
        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f, new ColliderFixture(new Box { Size = new Vector3(8f, 2f, 1f) })
        {
            LocalPosition = new Vector3(20f, 5f, 0f),
            LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.ToRadians(30f)),
        }));
        return animation;
    }

    private static Animation2dData BuildOneFixtureAnimation()
    {
        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f,
            new ColliderFixture(new Box()) { LocalPosition = new Vector3(0f, 0f, 1.5f) }));
        return animation;
    }

    private static void AssertFixtureCentre(Vector3 expected, PhysicsBody body)
    {
        var actual = Vector3.Transform(body.GetFixtureLocalTransform(0).Translation, body.WorldTransform);
        Assert.Equal(expected.X, actual.X, 3);
        Assert.Equal(expected.Y, actual.Y, 3);
        Assert.Equal(expected.Z, actual.Z, 3);
    }

    private static void AssertPlace(Vector3 expected, PhysicsBody body)
    {
        var actual = body.WorldTransform.Translation;
        Assert.Equal(expected.X, actual.X, 3);
        Assert.Equal(expected.Y, actual.Y, 3);
        Assert.Equal(expected.Z, actual.Z, 3);
    }

    private static AssetContentManager CreateAssetContentManagerWithOneTexture(out Guid spriteSheetAssetId)
    {
        var assetContentManager = new AssetContentManager();

        var texture2dAssetId = Guid.NewGuid();
        assetContentManager.Register(texture2dAssetId,
            (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D)));

        var texture = new CasaEngine.Framework.Assets.Textures.Texture();
        SetPrivateField(texture, "_texture2dAssetId", texture2dAssetId);

        spriteSheetAssetId = Guid.NewGuid();
        assetContentManager.Register(spriteSheetAssetId, texture);
        return assetContentManager;
    }

    private static Animation2dCollisionKeyframeData BuildKeyframe(float timeSeconds, params ColliderFixture[] fixtures)
    {
        var keyframe = new Animation2dCollisionKeyframeData { TimeSeconds = timeSeconds };
        keyframe.Fixtures.AddRange(fixtures);
        return keyframe;
    }

    private static AnimatedSpriteComponent CreateAnimatedSprite(
        IPhysicsWorld physicsWorldContext,
        Animation2dData animation,
        out SceneComponent root,
        Vector3 logicalPosition = default,
        bool underRenderProjection = false,
        bool createPhysicsForEachFrame = true,
        bool snapToPixel = false,
        Action<AnimatedSpriteComponent> configure = null)
    {
        var world = new CasaEngine.Framework.Scene.World.World();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
        SetProperty(world, nameof(CasaEngine.Framework.Scene.World.World.Game), game);
        SetProperty(world, nameof(CasaEngine.Framework.Scene.World.World.PhysicsWorld), physicsWorldContext);

        var entity = new Entity();
        SetProperty(entity, nameof(Entity.World), world);

        var entityRoot = new TestSceneComponent();
        entity.RootComponent = entityRoot;
        entityRoot.LocalTransform.Position = logicalPosition;

        var component = new AnimatedSpriteComponent { CreatePhysicsForEachFrame = createPhysicsForEachFrame };

        if (underRenderProjection)
        {
            var projection = new RenderProjectionComponent { SnapToPixel = snapToPixel };
            entityRoot.AddChildComponent(projection);
            projection.AddChildComponent(component);
            projection.UpdateProjection();
        }
        else
        {
            entityRoot.AddChildComponent(component);
        }

        configure?.Invoke(component);
        SetPrivateField(component, "_physicsWorldContext", physicsWorldContext);
        // The component is active in its world: the timeline bodies exist only then (ADR-0257).
        entity.CompleteEntry();
        component.AddAnimation(new Animation2d(animation));
        component.SetCurrentAnimation(0, true);

        root = entityRoot;
        return component;
    }

    private static void CreateEntityWithCollisionComponent(IPhysicsWorld physicsWorldContext, CollisionComponent component, Vector3 position)
    {
        var world = new CasaEngine.Framework.Scene.World.World();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        SetProperty(world, nameof(CasaEngine.Framework.Scene.World.World.Game), game);
        SetProperty(world, nameof(CasaEngine.Framework.Scene.World.World.PhysicsWorld), physicsWorldContext);

        var entity = new Entity();
        SetProperty(entity, nameof(Entity.World), world);

        var root = new TestSceneComponent();
        entity.RootComponent = root;
        root.LocalTransform.Position = position;
        root.AddChildComponent(component);

        ManualEntityEntry.Enter(entity, world);
    }

    private static List<PhysicsBody> GetActiveCollisionBodies(AnimatedSpriteComponent component)
    {
        var bodies = GetActiveCollisionBodiesOrNull(component);
        Assert.NotNull(bodies);
        return bodies!;
    }

    private static List<PhysicsBody> GetActiveCollisionBodiesOrNull(AnimatedSpriteComponent component)
    {
        return GetPrivateField<List<PhysicsBody>>(component, "_activeCollisionBodies");
    }

    private static int CountCachedBodies(AnimatedSpriteComponent component)
    {
        var cache = GetPrivateField<Dictionary<Animation2dCompositionSampler, List<PhysicsBody>[]>>(component, "_collisionBodiesBySampler");
        int count = 0;

        foreach (var bodiesByKeyframe in cache.Values)
        {
            foreach (var bodies in bodiesByKeyframe)
            {
                count += bodies?.Count ?? 0;
            }
        }

        return count;
    }

    private static Animation2dCompositionSampler GetSampler(AnimatedSpriteComponent component)
    {
        return GetPrivateField<Animation2dCompositionSampler>(component, "_currentCompositionSampler");
    }

    private static T GetPrivateField<T>(object target, string fieldName)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (T)field!.GetValue(target);
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(target, value);
    }

    private static void InvokePrivate(object target, string methodName)
    {
        var method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(target, null);
    }

    private static void SetProperty<TTarget, TValue>(TTarget target, string propertyName, TValue value)
    {
        var property = typeof(TTarget).GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(property);
        property!.SetValue(target, value);
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public TestSceneComponent()
        {
        }

        private TestSceneComponent(TestSceneComponent other) : base(other)
        {
        }

        public override TestSceneComponent Clone() => new(this);
    }


    [Theory]
    [InlineData("root")]
    [InlineData("child")]
    [InlineData("parentEntity")]
    public void AMirroredAnimatedSprite_HasItsVolumeOnTheSideOfItsImage(string where)
    {
        using var rig = new ActivityRig();
        using var physics = new PhysicsWorld(useExternalViewManagement: true);
        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f,
            new ColliderFixture(new Box()) { LocalPosition = new Vector3(20f, 0f, 0f) }));
        var mirror = new Vector3(-1f, 1f, 1f);
        AnimatedSpriteComponent sprite;
        if (where == "child")
        {
            sprite = CreateAnimatedSprite(physics, animation, out _, configure: s => s.LocalScale = mirror);
        }
        else
        {
            sprite = EnterAsChildEntity(rig, animation, out var parent);
            (where == "root" ? (SceneComponent)sprite : parent).LocalScale = mirror;
            sprite.Update(0f);
        }

        AssertFixtureCentre(new Vector3(-20f, 0f, 0f), Assert.Single(GetActiveCollisionBodies(sprite)));
    }

    [Theory]
    [InlineData(-1f, 1f, 0f)]
    [InlineData(1f, -1f, 0f)]
    [InlineData(-1f, 1f, 30f)]
    [InlineData(1f, -1f, 30f)]
    public void ATurnedAnimatedSpriteUnderAMirroringParent_HasItsVolumeInTheDrawnMatrix(float x, float y, float volumeDegrees)
    {
        using var rig = new ActivityRig();
        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f, new ColliderFixture(new Box { Size = new Vector3(8f, 2f, 1f) })
        {
            LocalPosition = new Vector3(20f, 5f, 0f),
            LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.ToRadians(volumeDegrees)),
        }));
        var sprite = EnterAsChildEntity(rig, animation, out var parent);
        sprite.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f);
        parent.LocalScale = new Vector3(x, y, 1f);
        sprite.Update(0f);

        var body = Assert.Single(GetActiveCollisionBodies(sprite));

        var drawn = sprite.WorldMatrixWithScale;
        AssertFixtureCentre(Vector3.Transform(new Vector3(20f, 5f, 0f), drawn), body);
        var (sin, cos) = MathF.SinCos(MathHelper.ToRadians(volumeDegrees));
        var expected = Vector3.Normalize(Vector3.TransformNormal(new Vector3(cos, sin, 0f), drawn));
        var actual = Vector3.TransformNormal(body.GetFixtureLocalTransform(0).Right, body.WorldTransform);
        Assert.Equal(1f, MathF.Abs(Vector3.Dot(expected, actual)), 4);
    }

    // Under an attachment that takes its scale or its rotation in world space, neither the matrix nor the scale carries the
    // mirror of the mesh (ADR-0547): the image of an animated sprite is not flipped, and its volume stays on the same side.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AnAnimatedSpriteUnderABoneAttachmentOfAMirroredMesh_HasItsVolumeOnTheSideOfItsImage(bool absoluteScale,
        bool absoluteRotation)
    {
        using var rig = new ActivityRig();
        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f,
            new ColliderFixture(new Box()) { LocalPosition = new Vector3(20f, 0f, 0f) }));
        var sprite = new AnimatedSpriteComponent { CreatePhysicsForEachFrame = true };
        sprite.AddAnimation(new Animation2d(animation));
        sprite.SetCurrentAnimation(0, true);
        var mesh = new SkinnedMeshComponent
        {
            SkinnedMesh = CasaEngine.Tests.Animation.BoneAttachmentTestRig.CreateSkinnedMesh(),
            LocalScale = new Vector3(-1f, 1f, 1f),
        };
        mesh.AddChildComponent(new BoneAttachmentComponent
        {
            Name = "Grip",
            BoneName = CasaEngine.Tests.Animation.BoneAttachmentTestRig.HandBone,
            AbsoluteScale = absoluteScale,
            AbsoluteRotation = absoluteRotation,
        });
        var actor = new Entity { RootComponent = mesh };
        actor.AddChild(new Entity { RootComponent = sprite, ParentAttachmentName = "Grip" });
        rig.World.AddEntity(actor);
        rig.World.Update(0f);
        rig.World.Update(0f);

        var side = MathF.Sign(sprite.Scale.X);
        AssertFixtureCentre(sprite.Position + new Vector3(20f * side, 0f, 0f), Assert.Single(GetActiveCollisionBodies(sprite)));
    }

    // The size of a bone changes the image, not the bodies (ADR-0547): a bone brought to no size, which hides what it holds,
    // leaves the volume on its side.
    [Theory]
    [InlineData(-1f, 1f)]
    [InlineData(1f, -1f)]
    public void AMirroredAnimatedSpriteHeldByABoneThatLosesItsSize_KeepsItsVolumeOnItsSide(float meshScaleX, float spriteScaleX)
    {
        using var rig = new ActivityRig();
        var animation = new Animation2dData();
        animation.CollisionKeyframes.Add(BuildKeyframe(0f,
            new ColliderFixture(new Box()) { LocalPosition = new Vector3(20f, 0f, 0f) }));
        var sprite = new AnimatedSpriteComponent
        {
            CreatePhysicsForEachFrame = true,
            LocalScale = new Vector3(spriteScaleX, 1f, 1f),
        };
        sprite.AddAnimation(new Animation2d(animation));
        sprite.SetCurrentAnimation(0, true);
        var mesh = new SkinnedMeshComponent
        {
            SkinnedMesh = CasaEngine.Tests.Animation.BoneAttachmentTestRig.CreateSkinnedMesh(Vector3.Zero),
            LocalScale = new Vector3(meshScaleX, 1f, 1f),
        };
        mesh.AddChildComponent(new BoneAttachmentComponent
        {
            Name = "Grip",
            BoneName = CasaEngine.Tests.Animation.BoneAttachmentTestRig.HandBone,
        });
        var actor = new Entity { RootComponent = mesh };
        actor.AddChild(new Entity { RootComponent = sprite, ParentAttachmentName = "Grip" });
        rig.World.AddEntity(actor);
        rig.World.Update(0f);
        rig.World.Update(0f);
        var body = Assert.Single(GetActiveCollisionBodies(sprite));

        Assert.True(mesh.PlayAnimation(CasaEngine.Tests.Animation.BoneAttachmentTestRig.ClipName, false));
        rig.World.Update(1f);
        rig.World.Update(0f);

        Assert.Equal(0f, sprite.Scale.X);
        Assert.Same(body, Assert.Single(GetActiveCollisionBodies(sprite)));
    }

    // A sprite at the root of its entity, child of another entity.
    private static AnimatedSpriteComponent EnterAsChildEntity(ActivityRig rig, Animation2dData animation, out SceneComponent root)
    {
        var sprite = new AnimatedSpriteComponent { CreatePhysicsForEachFrame = true };
        sprite.AddAnimation(new Animation2d(animation));
        sprite.SetCurrentAnimation(0, true);
        var parent = new Entity { RootComponent = new TestSceneComponent() };
        parent.AddChild(new Entity { RootComponent = sprite });
        CasaEngine.EditorServices.EditorWorldEditingService.AddEntityReference(rig.World,
            new CasaEngine.Framework.Scene.Entities.EntityReference { AssetId = Guid.Empty, Entity = parent });
        root = parent.RootComponent;
        return sprite;
    }
}
