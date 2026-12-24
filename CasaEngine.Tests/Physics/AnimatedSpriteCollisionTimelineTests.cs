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
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Physics;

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
    public void CollisionBodies_OfADirectionalAnimation_AreThoseOfTheFirstDirection_WhateverTheCamera()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var component = CreateAnimatedSprite(physicsWorldContext, new Animation2dData { Name = "plain" }, out _);
        var data = new DirectionalAnimation2dData { Name = "walk" };
        var animations = new Animation2dData[2];
        for (int index = 0; index < 2; index++)
        {
            data.Directions.Add(new DirectionalAnimation2dDirection { AngleDegrees = index * 180f });
            animations[index] = new Animation2dData { Name = "walk" + index, AnimationType = AnimationType.Loop };
            animations[index].CollisionKeyframes.Add(BuildKeyframe(0f, new ColliderFixture(new Box()) { Tag = "start" + index }));
            animations[index].CollisionKeyframes.Add(BuildKeyframe(0.5f, new ColliderFixture(new Box()) { Tag = "hit" + index }));
            animations[index].Events.Add(new AnimationEventAsset(1f, "End"));
        }

        component.AddDirectionalAnimation(new DirectionalAnimation2d(data, animations));
        component.SetCurrentAnimation("walk", true);
        var world = component.Owner.World;

        foreach (var (elapsed, tag) in new[] { (0.25f, "start0"), (0.5f, "hit0") })
        {
            component.Update(elapsed);
            foreach (float z in new[] { -50f, 50f })
            {
                var camera = new Vector3(0f, 0f, z);
                world.SetCurrentRenderFrame(new RenderFrame(Matrix.CreateLookAt(camera, Vector3.Zero, Vector3.Up),
                    Matrix.CreatePerspectiveFieldOfView(1f, 1f, 1f, 100f), camera, new Rectangle(0, 0, 8, 8)));
                bool showsTheFirst = ReferenceEquals(component.CurrentCompositionState, component.SampleDisplayedState(out _));
                world.SetCurrentRenderFrame(null);

                Assert.Equal(z < 0f, showsTheFirst);
                Assert.Equal(tag, Assert.Single(GetActiveCollisionBodies(component)).GetFixtureTag(0));
            }
        }

        component.Detach();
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

    // The place follows the mirror of the parent; the volume offset is not mirrored, as for a root sprite.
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

        AssertFixtureCentre(new Vector3(9f, 0f, 0f), Assert.Single(GetActiveCollisionBodies(component)));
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
}
