using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Spatial;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Xunit;
using NumericsVector3 = System.Numerics.Vector3;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// PlaySound on an entity (ADR-0303): the sound is played by <c>AudioService.PlaySoundAt</c> at the world position of the root
/// component of the entity when the action starts. The audio is the fake backend, no device. The listener is at the origin and
/// looks toward -Z, and the spatial asset uses the inverse clamped model with a reference distance of one, so a voice started at
/// a distance of d plays at a gain of 1 / d: the volume the backend receives tells where the voice was started. A voice started
/// without a position (<c>PlaySound</c>), or a non spatial asset (which <c>PlaySoundAt</c> plays like <c>PlaySound</c>,
/// <c>AudioService.PlayClipCore</c>), plays at full volume.
/// </summary>
public sealed class PlaySoundAtEntityCutsceneActionTests
{
    private static readonly Guid SoundAssetId = Guid.Parse("99999999-9999-9999-9999-999999999999");

    /// <summary>The first voice of a fresh fake backend: slot zero, first generation.</summary>
    private static readonly AudioVoiceHandle FirstVoice = new(0, 0);

    private long _frame;

    [Fact]
    public void WithAnEntity_TheVoiceStartsAtThePositionOfItsRoot()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor" });

        Assert.Equal(1, fixture.Backend.PlayCount);
        // A distance of four: a gain of a quarter, and nothing to the left or to the right.
        AssertVoice(fixture, 0.25f, 0f);
    }

    [Fact]
    public void TheVoiceIsPannedByTheSideOfTheEntity()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Right", new Vector3(4f, 0f, 0f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Right" });

        Assert.Equal(0.25f, fixture.Backend.GetParameters(FirstVoice).Volume, 0.01f);
        Assert.True(fixture.Backend.GetParameters(FirstVoice).Pan > 0.5f);
    }

    [Fact]
    public void TheSoundDoesNotFollowTheEntity()
    {
        var fixture = new Fixture(spatial: true);
        Entity actor = AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));
        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor" });

        actor.RootComponent!.LocalPosition = new Vector3(0f, 0f, -100f);
        for (int index = 0; index < 3; index++)
        {
            fixture.Service.Update(0.016f);
            Tick(fixture.World);
        }

        AssertVoice(fixture, 0.25f, 0f);
    }

    [Fact]
    public void WithoutAnEntity_TheSoundPlaysWithoutAPosition_AsBefore()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId });

        Assert.Equal(1, fixture.Backend.PlayCount);
        AssertVoice(fixture, 1f, 0f);
    }

    [Fact]
    public void ANonSpatialAsset_PlaysAtAnEntityLikePlaySound()
    {
        var fixture = new Fixture(spatial: false);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -40f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor" });

        Assert.Equal(1, fixture.Backend.PlayCount);
        AssertVoice(fixture, 1f, 0f);
    }

    [Fact]
    public void TheVolumeOfTheActionAndItsLifetime_AreKeptWithAnEntity()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -2f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Volume = 0.5f, Lifetime = CutsceneAudioLifetime.Game });
        Assert.Equal(0.25f, fixture.Backend.GetParameters(FirstVoice).Volume, 0.01f);

        // A voice bound to the game survives the clear of the world, as it does without an entity.
        fixture.World.Clear();
        Assert.Equal(1, fixture.Service.ActiveVoiceCount);
    }

    [Fact]
    public void AWorldBoundVoice_IsStoppedByTheClearOfItsWorld()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -2f));
        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor" });
        Assert.Equal(1, fixture.Service.ActiveVoiceCount);

        fixture.World.Clear();

        Assert.Equal(0, fixture.Service.ActiveVoiceCount);
    }

    [Fact]
    public void ARole_IsResolvedToItsEntity()
    {
        var fixture = new Fixture(spatial: true);
        Entity actor = AddActor(fixture.World, "Anything", new Vector3(0f, 0f, -2f));
        var asset = new CutsceneAsset
        {
            Name = "Role",
            Roles = { "actor" },
            RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$actor" },
        };

        fixture.World.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        Start(fixture.World);

        Assert.Equal(CutsceneRuntimeState.Completed, State(fixture.World));
        AssertVoice(fixture, 0.5f, 0f);
    }

    [Fact]
    public void AMissingEntity_FailsTheActionNamingIt_AndNothingPlays()
    {
        var fixture = new Fixture(spatial: true);

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Ghost" });
        Tick(fixture.World);

        CutsceneDebugSnapshot snapshot = fixture.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Ghost'", snapshot.ActiveActionStopReason);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void ARoleWhoseEntityLeftTheWorld_FailsTheAction()
    {
        var fixture = new Fixture(spatial: true);
        Entity actor = AddActor(fixture.World, "Actor", Vector3.Zero);
        var asset = new CutsceneAsset
        {
            Name = "Role",
            Roles = { "actor" },
            RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$actor" },
        };
        fixture.World.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });
        fixture.World.Entities.Remove(actor);

        Start(fixture.World);
        Tick(fixture.World);

        CutsceneDebugSnapshot snapshot = fixture.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'$actor'", snapshot.ActiveActionStopReason);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void AnEntityWithoutARootComponent_FailsTheAction()
    {
        var fixture = new Fixture(spatial: true);
        fixture.World.Entities.Add(new Entity { Name = "Bare" });

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Bare" });
        Tick(fixture.World);

        CutsceneDebugSnapshot snapshot = fixture.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Bare'", snapshot.ActiveActionStopReason);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void Validate_RefusesARoleTheAssetDoesNotDeclare_AndAcceptsADeclaredOne()
    {
        var declared = new CutsceneAsset
        {
            Roles = { "actor" },
            RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$actor" },
        };
        var undeclared = new CutsceneAsset
        {
            Roles = { "actor" },
            RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$other" },
        };
        var plainName = new CutsceneAsset { RootAction = new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor" } };

        Assert.True(declared.Validate().IsValid);
        Assert.True(plainName.Validate().IsValid);
        Assert.Equal("PlaySound.entity '$other' is not a declared role of the cutscene.", Assert.Single(undeclared.Validate().Messages).Message);
        Assert.Equal("$actor", CutsceneRoles.GetEntityReference(declared.RootAction!));
    }

    [Fact]
    public void AtABone_TheVoiceStartsAtTheBone_NotAtTheRoot()
    {
        var fixture = new Fixture(spatial: true);
        // The root of the entity is four meters in front of the listener; the clip moves the hand four meters to its right.
        SkinnedMeshComponent mesh = AddSkinnedActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));
        Assert.True(mesh.PlayAnimation("Reach", false));
        mesh.Update(1f);

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Bone = "Hand" });

        Assert.Equal(1, fixture.Backend.PlayCount);
        // At (4, 0, -4): a distance of 4 * sqrt(2), so a gain of 0.177 instead of the root's 0.25, and heard on the right.
        AudioVoiceParameters received = fixture.Backend.GetParameters(FirstVoice);
        Assert.Equal(0.177f, received.Volume, 0.01f);
        Assert.True(received.Pan > 0.5f);
    }

    [Fact]
    public void AtABone_TheBoneIsReadInThePoseOfTheStart_AndTheSoundDoesNotFollowWithoutFollow()
    {
        var fixture = new Fixture(spatial: true);
        SkinnedMeshComponent mesh = AddSkinnedActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));
        Assert.True(mesh.PlayAnimation("Reach", false));

        // The hand is still on the root when the action starts: the sound starts there and stays there.
        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Bone = "Hand" });
        mesh.Update(1f);
        for (int index = 0; index < 3; index++)
        {
            fixture.Service.Update(0.016f);
            Tick(fixture.World);
        }

        AssertVoice(fixture, 0.25f, 0f);
    }

    [Fact]
    public void AfterAPlayClipInTheSamePlay_TheBoneIsReadInThePoseTheClipReached()
    {
        var fixture = new Fixture(spatial: true);
        SkinnedMeshComponent mesh = AddSkinnedActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Reach", Hold = true });
        sequence.Actions.Add(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Bone = "Hand" });

        Play(fixture, sequence);
        for (int index = 0; index < 8 && fixture.Backend.PlayCount == 0; index++)
        {
            mesh.Update(0.25f);
            Tick(fixture.World);
        }

        // The clip waited for (wait "end") has posed its last key, so the sound starts at the hand, not at the root.
        Assert.Equal(1, fixture.Backend.PlayCount);
        AudioVoiceParameters received = fixture.Backend.GetParameters(FirstVoice);
        Assert.Equal(0.177f, received.Volume, 0.01f);
        Assert.True(received.Pan > 0.5f);
    }

    [Fact]
    public void ManualClock_AFollowedSound_MovesWithTheBoneStepByStep()
    {
        var fixture = new Fixture(spatial: true);
        AddSkinnedActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));
        CutsceneDirector director = fixture.World.RuntimeSystems.CreateCutsceneDirector(4);
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Reach", Hold = true });
        parallel.Actions.Add(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Bone = "Hand", Follow = true });

        director.Play(new CutsceneAsset { Name = "Follow", RootAction = parallel });
        var volumes = new List<float>();
        var pans = new List<float>();
        for (int step = 0; step < 4; step++)
        {
            director.Step();
            fixture.Service.Update(0.016f);
            volumes.Add(fixture.Backend.GetParameters(FirstVoice).Volume);
            pans.Add(fixture.Backend.GetParameters(FirstVoice).Pan);
        }

        // The clip moves the hand away to the right on each step: the voice gets quieter and more to the right with it.
        Assert.Equal(1, fixture.Backend.PlayCount);
        for (int step = 1; step < 4; step++)
        {
            Assert.True(volumes[step] < volumes[step - 1], $"step {step}: {volumes[step]} after {volumes[step - 1]}");
            Assert.True(pans[step] > pans[step - 1], $"step {step}: {pans[step]} after {pans[step - 1]}");
        }

        Assert.True(volumes[0] < 0.25f);
    }

    [Fact]
    public void AFollowedSoundWithoutABone_FollowsTheRootOfItsEntity()
    {
        var fixture = new Fixture(spatial: true);
        Entity actor = AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));

        Play(fixture, FollowThenWait(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Follow = true }));
        actor.RootComponent!.LocalPosition = new Vector3(0f, 0f, -2f);
        Tick(fixture.World);
        fixture.Service.Update(0.016f);

        AssertVoice(fixture, 0.5f, 0f);
    }

    [Fact]
    public void AFollow_StopsWhenThePlayStops_AndTheVoiceKeepsItsLastPosition()
    {
        var fixture = new Fixture(spatial: true);
        Entity actor = AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));
        Play(fixture, FollowThenWait(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Follow = true }));
        Assert.Equal(1, FollowCount(fixture.World));

        fixture.World.CutsceneDirector.Stop();
        actor.RootComponent!.LocalPosition = new Vector3(0f, 0f, -2f);
        Tick(fixture.World);
        fixture.Service.Update(0.016f);

        Assert.Equal(0, FollowCount(fixture.World));
        AssertVoice(fixture, 0.25f, 0f);
    }

    [Fact]
    public void AFollow_StopsWhenTheEntityLeavesTheWorld()
    {
        var fixture = new Fixture(spatial: true);
        Entity actor = AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));
        Play(fixture, FollowThenWait(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Follow = true }));

        fixture.World.Entities.Remove(actor);
        actor.RootComponent!.LocalPosition = new Vector3(0f, 0f, -2f);
        Tick(fixture.World);
        fixture.Service.Update(0.016f);

        Assert.Equal(0, FollowCount(fixture.World));
        Assert.Equal(CutsceneRuntimeState.Playing, State(fixture.World));
        AssertVoice(fixture, 0.25f, 0f);
    }

    [Fact]
    public void AFollow_StopsWhenItsVoiceEnds()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));
        Play(fixture, FollowThenWait(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Follow = true }));
        Assert.Equal(1, FollowCount(fixture.World));

        fixture.Service.StopVoicesOwnedBy(fixture.World);
        fixture.Service.Update(0.016f);
        Tick(fixture.World);

        Assert.Equal(0, FollowCount(fixture.World));
        Assert.Equal(CutsceneRuntimeState.Playing, State(fixture.World));
    }

    [Fact]
    public void AFollow_StopsWhenTheMeshChangesSkeleton_InsteadOfFollowingAnotherJoint()
    {
        var fixture = new Fixture(spatial: true);
        SkinnedMeshComponent mesh = AddSkinnedActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));
        Play(fixture, FollowThenWait(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Bone = "Hand", Follow = true }));
        Assert.Equal(1, FollowCount(fixture.World));

        // A new skeleton whose second joint, at the same index as "Hand", is a foot posed four meters to the left.
        mesh.SkinnedMesh = CreateSkinnedMesh("Foot", -4f);
        Assert.True(mesh.PlayAnimation("Reach", false));
        mesh.Update(1f);
        Tick(fixture.World);
        fixture.Service.Update(0.016f);

        Assert.Equal(0, FollowCount(fixture.World));
        AssertVoice(fixture, 0.25f, 0f);
    }

    /// <summary>The sound, then a long wait, so the play outlives the action and its follow can run (ADR-0317 P4).</summary>
    private static SequenceCutsceneActionData FollowThenWait(PlaySoundCutsceneActionData sound)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(sound);
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 100f });
        return sequence;
    }

    private static int FollowCount(World world)
        => world.CoroutineManager.GetActiveCoroutines().Count(info => info.Name == "Cutscene.PlaySound.Follow");

    [Fact]
    public void TheSummary_NamesTheBoneAfterTheEntity_AndTheFollow()
    {
        Assert.EndsWith("  at $actor", CutsceneActionSummary.Describe(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$actor" }));
        Assert.EndsWith("  at $actor:hand_r", CutsceneActionSummary.Describe(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$actor", Bone = "hand_r" }));
        Assert.EndsWith("  at $actor:hand_r  (follow)", CutsceneActionSummary.Describe(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "$actor", Bone = "hand_r", Follow = true }));
        Assert.EndsWith("  at Actor  (follow)", CutsceneActionSummary.Describe(new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Follow = true }));
    }

    [Fact]
    public void AMissingBone_FailsTheActionNamingIt_AndNothingPlays()
    {
        var fixture = new Fixture(spatial: true);
        AddSkinnedActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Bone = "Tail" });
        Tick(fixture.World);

        CutsceneDebugSnapshot snapshot = fixture.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal("PlaySound: bone 'Tail' was not found in the skeleton of entity 'Actor'.", snapshot.ActiveActionStopReason);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void ABoneOnAnEntityWithoutAMesh_FailsTheAction()
    {
        var fixture = new Fixture(spatial: true);
        AddActor(fixture.World, "Actor", new Vector3(0f, 0f, -4f));

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Bone = "Hand" });
        Tick(fixture.World);

        CutsceneDebugSnapshot snapshot = fixture.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal("PlaySound: entity 'Actor' has no SkinnedMeshComponent to find bone 'Hand'.", snapshot.ActiveActionStopReason);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    [Fact]
    public void ABoneOnAMeshWithoutAPose_FailsTheAction()
    {
        var fixture = new Fixture(spatial: true);
        fixture.World.Entities.Add(new Entity { Name = "Actor", RootComponent = new SkinnedMeshComponent() });

        Play(fixture, new PlaySoundCutsceneActionData { SoundAssetId = SoundAssetId, EntityName = "Actor", Bone = "Hand" });
        Tick(fixture.World);

        CutsceneDebugSnapshot snapshot = fixture.World.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Equal("PlaySound: entity 'Actor' has no animated pose to find bone 'Hand'.", snapshot.ActiveActionStopReason);
        Assert.Equal(0, fixture.Backend.PlayCount);
    }

    private void Play(Fixture fixture, CutsceneActionData action)
    {
        fixture.World.CutsceneDirector.Play(new CutsceneAsset { Name = "Sound", RootAction = action });
        Start(fixture.World);
    }

    /// <summary>The first update of a play, which lets no time pass: the coroutine starts and runs its first step.</summary>
    private void Start(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(0f, _frame));
    }

    private void Tick(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(0.25f, _frame));
    }

    private static CutsceneRuntimeState State(World world) => world.CutsceneDirector.GetDebugSnapshot().State;

    /// <summary>The volume and the pan the backend received for the voice, which fold the distance gain and the direction.</summary>
    private static void AssertVoice(Fixture fixture, float volume, float pan)
    {
        Assert.True(fixture.Backend.IsVoiceAlive(FirstVoice));
        AudioVoiceParameters received = fixture.Backend.GetParameters(FirstVoice);
        Assert.Equal(volume, received.Volume, 0.01f);
        Assert.Equal(pan, received.Pan, 0.01f);
    }

    internal static Entity AddActor(World world, string name, Vector3 position)
    {
        var root = new TestSceneComponent();
        root.LocalPosition = position;
        var entity = new Entity { Name = name, RootComponent = root };
        world.Entities.Add(entity);
        return entity;
    }

    /// <summary>
    /// An entity whose root is a CPU-only skinned mesh (as in <c>PlayClipCutsceneActionTests</c>) with two joints: "Root", and
    /// "Hand" under it, both on the root at bind. "Reach" moves the hand from the root to four meters along X in one second.
    /// </summary>
    internal static SkinnedMeshComponent AddSkinnedActor(World world, string name, Vector3 position)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        mesh.LocalPosition = position;
        world.Entities.Add(new Entity { Name = name, RootComponent = mesh });
        return mesh;
    }

    internal static SkinnedMesh CreateSkinnedMesh(string secondJoint = "Hand", float reachX = 4f, bool rotateHand = false)
    {
        var skeleton = new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
                new SkeletonJointDefinition(secondJoint, 0, BoneTransform.Identity, Matrix.Identity, 1),
            });

        // One node per joint, same names and order, as RiggedModel.OverrideRuntimeAnimationAssets requires.
        var riggedModel = new RiggedModel();
        RiggedModel.RiggedModelNode parent = null;
        foreach (string nodeName in new[] { "Root", secondJoint })
        {
            var node = new RiggedModel.RiggedModelNode
            {
                Name = nodeName,
                IsTheRootNode = parent == null,
                IsThisARealBone = true,
                BoneShaderFinalTransformIndex = riggedModel.FlatListToAllNodes.Count,
                BindLocalTransformMg = Matrix.Identity,
                LocalTransformMg = Matrix.Identity,
                CombinedTransformMg = Matrix.Identity,
                OffsetMatrixMg = Matrix.Identity,
                Parent = parent,
            };
            parent?.Children.Add(node);
            riggedModel.FlatListToAllNodes.Add(node);
            riggedModel.FlatListToBoneNodes.Add(node);
            if (parent == null)
            {
                riggedModel.RootNodeOfTree = node;
                riggedModel.FirstRealBoneInTree = node;
            }

            parent = node;
        }

        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.NumberOfBonesInUse = 2;
        riggedModel.NumberOfNodesInUse = 2;
        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                new AnimationClip(
                    "Reach",
                    skeleton,
                    new[]
                    {
                        new JointAnimationTrack(
                            1,
                            new Vector3AnimationTrack(
                                new[]
                                {
                                    new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                                    new AnimationKeyframe<Vector3>(1f, new Vector3(reachX, 0f, 0f)),
                                }),
                            rotateHand ? new QuaternionAnimationTrack(
                            [
                                new AnimationKeyframe<Quaternion>(0f, Quaternion.Identity),
                                new AnimationKeyframe<Quaternion>(1f, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2)),
                            ]) : null,
                            null),
                    },
                    1f),
            });

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }

    private sealed class FixedAssetLoader : IAssetLoader
    {
        private readonly SoundAsset _asset;

        public FixedAssetLoader(SoundAsset asset) => _asset = asset;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _asset;

        public bool IsFileSupported(string fileName) => true;
    }

    /// <summary>A world whose game gives the audio service of the fake backend and the sound asset, and a listener at the origin.</summary>
    private sealed class Fixture
    {
        private readonly object _listenerSource = new();

        public FakeAudioBackend Backend { get; } = new();

        public AudioService Service { get; }

        public World World { get; } = new();

        public Fixture(bool spatial)
        {
            var provider = new FakeAudioClipProvider();
            Service = new AudioService(Backend) { ClipProvider = provider };
            Service.SetListener(_listenerSource, AudioListenerPose.Create(NumericsVector3.Zero, new NumericsVector3(0f, 0f, -1f), NumericsVector3.UnitY));

            var asset = new SoundAsset
            {
                Name = "clip",
                AudioFileAssetId = provider.Register(new FakeAudioClip("clip")),
                SpatialMode = spatial ? AudioSpatialMode.Spatial3D : AudioSpatialMode.None,
                DistanceModel = AudioDistanceModel.InverseDistanceClamped,
                ReferenceDistance = 1f,
                MaxDistance = float.MaxValue,
                RolloffFactor = 1f,
            };

            var infos = new Dictionary<Guid, AssetInfo>
            {
                [SoundAssetId] = new AssetInfo(SoundAssetId) { Name = "sound", FileName = "sound.sound" },
            };
            var manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
            };
            manager.RegisterAssetLoader(typeof(SoundAsset), new FixedAssetLoader(asset));

            var audioComponent = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
            SetBackingField(audioComponent, nameof(AudioSystemComponent.Service), Service);

            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), manager);
            SetBackingField(game, nameof(CasaEngineGame.AudioSystemComponent), audioComponent);

            // World.Clear releases the physics context of the world through the game.
            var physicsComponent = (PhysicsSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(PhysicsSystemComponent));
            typeof(PhysicsSystemComponent)
                .GetField("_physicsWorldContexts", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(physicsComponent, new Dictionary<World, PhysicsWorld>());
            SetBackingField(game, nameof(CasaEngineGame.PhysicsSystemComponent), physicsComponent);
            SetBackingField(World, nameof(World.Game), game);
        }
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        FieldInfo? field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }
}
