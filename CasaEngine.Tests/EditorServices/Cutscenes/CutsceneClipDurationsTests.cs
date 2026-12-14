using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// The length of a PlayClip bar (ADR-0303, P7): the preview world gives the length of the clip, the timeline divides it by the
/// speed. The skinned mesh is a CPU-only one: "Swing" lasts 1.5 s and "Long" 4 s.
/// </summary>
public sealed class CutsceneClipDurationsTests
{
    private static PlayClipCutsceneActionData Clip(string entity, string clip, float speed = 1f, PlayClipWait wait = PlayClipWait.End)
        => new() { EntityName = entity, Clip = clip, Speed = speed, Wait = wait };

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static CutsceneClipDurationLookup LookupIn(World world) => (entity, clip) => CutsceneClipDurations.Find(world, entity, clip);

    private static World WorldWithActor()
    {
        var world = new World();
        world.Entities.Add(new Entity { Name = "Actor", RootComponent = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() } });
        return world;
    }

    [Fact]
    public void TheWorldGivesTheLengthOfAClipOfAPlainEntityName()
    {
        var world = WorldWithActor();

        Assert.Equal(1.5, CutsceneClipDurations.Find(world, "Actor", "Swing"));
        Assert.Equal(4.0, CutsceneClipDurations.Find(world, "Actor", "Long"));
    }

    [Fact]
    public void TheMeshAmongTheComponents_IsFoundWhenTheRootIsNotOne()
    {
        var world = new World();
        var entity = new Entity { Name = "Actor", RootComponent = new StaticSpriteComponent() };
        entity.AddComponent(new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() });
        world.Entities.Add(entity);

        Assert.Equal(1.5, CutsceneClipDurations.Find(world, "Actor", "Swing"));
    }

    [Theory]
    [InlineData("Missing", "Swing")]
    [InlineData("Actor", "Missing")]
    [InlineData("actor", "Swing")]
    [InlineData("Actor", "swing")]
    [InlineData("$actor", "Swing")]
    [InlineData("", "Swing")]
    [InlineData("Actor", "")]
    [InlineData(null, "Swing")]
    [InlineData("Actor", null)]
    public void NoLength_WhenTheEntityOrTheClipIsMissing_OrTheEntityIsARole(string? entity, string? clip)
    {
        Assert.Null(CutsceneClipDurations.Find(WorldWithActor(), entity, clip));
    }

    [Fact]
    public void NoLength_WithoutAWorld_OrForAnEntityWithoutASkinnedMesh()
    {
        var world = new World();
        world.Entities.Add(new Entity { Name = "Rock", RootComponent = new StaticSpriteComponent() });

        Assert.Null(CutsceneClipDurations.Find(null, "Actor", "Swing"));
        Assert.Null(CutsceneClipDurations.Find(world, "Rock", "Swing"));
    }

    [Fact]
    public void APlayClipBar_IsTheClipLengthOverItsSpeed_AndTheSequenceWaitsForIt()
    {
        var swing = Clip("Actor", "Swing", speed: 2f);
        var wait = new WaitCutsceneActionData { Seconds = 1f };

        var layout = CutsceneTimelineProjection.Build(Sequence(swing, wait), null, LookupIn(WorldWithActor()));

        var bar = Assert.Single(layout.Items, item => ReferenceEquals(item.Action, swing));
        Assert.Equal(CutsceneTimelineItemShape.Bar, bar.Shape);
        Assert.Equal(0.75, bar.DurationSeconds, 6);
        Assert.False(bar.IsEstimated);
        Assert.Equal("Actor", layout.Rows[bar.RowIndex].EntityName);
        Assert.Equal(0.75, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, wait)).StartSeconds, 6);
    }

    [Fact]
    public void AFixedStart_ShortensTheBarOfAClipThatIsNotLooped_ButNotOfALoop()
    {
        var late = Clip("Actor", "Swing", speed: 2f);
        late.StartSeconds = 0.5f;
        var past = Clip("Actor", "Swing");
        past.StartSeconds = 9f;
        var loop = Clip("Actor", "Long", wait: PlayClipWait.None);
        loop.Loop = true;
        loop.StartSeconds = 1f;

        var layout = CutsceneTimelineProjection.Build(Sequence(late, past, loop), null, LookupIn(WorldWithActor()));

        Assert.Equal(0.5, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, late)).DurationSeconds, 6);
        Assert.Equal(0, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, past)).DurationSeconds, 6);
        Assert.Equal(4.0, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, loop)).DurationSeconds, 6);
    }

    [Fact]
    public void TheClipLengthWinsOverTheMeasuredDuration()
    {
        var swing = Clip("Actor", "Swing");
        var timings = new Dictionary<CutsceneActionData, double>(ReferenceEqualityComparer.Instance) { [swing] = 9.0 };

        var layout = CutsceneTimelineProjection.Build(Sequence(swing), timings, LookupIn(WorldWithActor()));

        Assert.Equal(1.5, Assert.Single(layout.Items).DurationSeconds, 6);
    }

    [Fact]
    public void WithWaitNone_TheBarShowsTheClip_ButTheSequenceDoesNotWait()
    {
        var swing = Clip("Actor", "Long", wait: PlayClipWait.None);
        var wait = new WaitCutsceneActionData { Seconds = 1f };

        var layout = CutsceneTimelineProjection.Build(Sequence(swing, wait), null, LookupIn(WorldWithActor()));

        Assert.Equal(4.0, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, swing)).DurationSeconds, 6);
        Assert.Equal(0, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, wait)).StartSeconds, 6);
    }

    [Fact]
    public void WithoutAWorld_ARoleOrAnUnknownClip_TheMeasuredDurationStands()
    {
        var plain = Clip("Actor", "Swing");
        var role = Clip("$actor", "Swing");
        var unknown = Clip("Actor", "Missing");
        var timings = new Dictionary<CutsceneActionData, double>(ReferenceEqualityComparer.Instance) { [plain] = 0.4, [role] = 0.6, [unknown] = 0.8 };
        var root = Sequence(plain, role, unknown);

        foreach (var lookup in new CutsceneClipDurationLookup?[] { null, LookupIn(WorldWithActor()) })
        {
            var layout = CutsceneTimelineProjection.Build(root, timings, lookup);

            var durations = layout.Items.Select(item => item.DurationSeconds).ToArray();
            double plainExpected = lookup == null ? 0.4 : 1.5;
            Assert.Equal([plainExpected, 0.6, 0.8], durations);
            Assert.All(layout.Items.Skip(1), item => Assert.True(item.IsMeasured));
        }
    }

    [Fact]
    public void ARoleClip_ReadsTheLengthOfTheClipOfTheBoundEntity_AndTheRoleRowNamesIt()
    {
        var world = WorldWithActor();
        world.Entities.Add(new Entity { Name = "Bindings" });
        var cutsceneId = Guid.NewGuid();
        var component = new CutsceneBindingComponent { CutsceneAssetId = cutsceneId };
        component.SetRole("self", "Actor");
        world.Entities[1].AddComponent(component);
        var binding = CutscenePreviewBindings.Resolve(world.Entities, cutsceneId);
        CutsceneClipDurationLookup lookup = (entity, clip) => CutsceneClipDurations.Find(world, binding.ResolveEntityName(entity), clip);
        var swing = Clip("$self", "Swing");
        var wait = new WaitCutsceneActionData { Seconds = 1f };

        var layout = CutsceneTimelineProjection.Build(Sequence(swing, wait), null, lookup, null, ["self", "other"], binding.EntityNames);

        var bar = Assert.Single(layout.Items, item => ReferenceEquals(item.Action, swing));
        Assert.Equal(1.5, bar.DurationSeconds, 6);
        Assert.False(bar.IsEstimated);
        Assert.Equal(1.5, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, wait)).StartSeconds, 6);
        Assert.Equal(["self \u2192 Actor", "other"], layout.Rows.Where(row => row.Kind == CutsceneTimelineRowKind.Role).Select(row => row.Label).ToArray());
    }

    [Fact]
    public void AClipThatNothingMeasured_IsAnEstimatedBar_LikeTheOtherMeasuredActions()
    {
        var layout = CutsceneTimelineProjection.Build(Sequence(Clip("$actor", "Swing")));

        var item = Assert.Single(layout.Items);
        Assert.Equal(CutsceneTimelineProjection.UnknownDurationSeconds, item.DurationSeconds);
        Assert.True(item.IsEstimated);
        Assert.True(CutsceneTimelineProjection.UsesMeasuredDuration(Clip("a", "b")));
    }

    [Fact]
    public void ASpeedThatIsNotPositive_FallsBackToTheMeasuredDuration()
    {
        var swing = Clip("Actor", "Swing", speed: 0f);

        var layout = CutsceneTimelineProjection.Build(Sequence(swing), null, LookupIn(WorldWithActor()));

        Assert.True(Assert.Single(layout.Items).IsEstimated);
    }

    [Theory]
    [InlineData(CutsceneActionTypes.FaceEntity)]
    [InlineData(CutsceneActionTypes.MoveRelative)]
    [InlineData(CutsceneActionTypes.MoveBy)]
    [InlineData(CutsceneActionTypes.RestoreTransform)]
    public void AnEntityGesture_IsABarOfItsSecondsOnTheRowOfItsEntity_AndTheSequenceWaitsForIt(string type)
    {
        var gesture = CutsceneActionCatalog.Create(type);
        CutsceneActionPropertyEditor.FindProperty(gesture, "entity")!.SetValue(gesture, "$actor");
        CutsceneActionPropertyEditor.FindProperty(gesture, "seconds")!.SetValue(gesture, 1.5f);
        var wait = new WaitCutsceneActionData { Seconds = 1f };

        var layout = CutsceneTimelineProjection.Build(Sequence(gesture, wait));

        var bar = Assert.Single(layout.Items, item => ReferenceEquals(item.Action, gesture));
        Assert.Equal(CutsceneTimelineItemShape.Bar, bar.Shape);
        Assert.Equal(1.5, bar.DurationSeconds, 6);
        Assert.Equal(CutsceneTimelineRowKind.Entity, layout.Rows[bar.RowIndex].Kind);
        Assert.Equal("$actor", layout.Rows[bar.RowIndex].EntityName);
        Assert.Equal(1.5, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, wait)).StartSeconds, 6);
        Assert.False(CutsceneTimelineProjection.UsesMeasuredDuration(gesture));
    }

    private static SkinnedMesh CreateSkinnedMesh()
    {
        var skeleton = new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
            });

        var riggedModel = new RiggedModel();
        var rootNode = new RiggedModel.RiggedModelNode
        {
            Name = "Root",
            IsTheRootNode = true,
            IsThisARealBone = true,
            BoneShaderFinalTransformIndex = 0,
            BindLocalTransformMg = Matrix.Identity,
            LocalTransformMg = Matrix.Identity,
            CombinedTransformMg = Matrix.Identity,
            OffsetMatrixMg = Matrix.Identity,
        };

        riggedModel.RootNodeOfTree = rootNode;
        riggedModel.FirstRealBoneInTree = rootNode;
        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.FlatListToAllNodes.Add(rootNode);
        riggedModel.FlatListToBoneNodes.Add(rootNode);
        riggedModel.NumberOfBonesInUse = 1;
        riggedModel.NumberOfNodesInUse = 1;
        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                CreateClip(skeleton, "Swing", 1.5f),
                CreateClip(skeleton, "Long", 4f),
            });

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }

    private static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, float duration)
    {
        return new AnimationClip(
            name,
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                            new AnimationKeyframe<Vector3>(duration, Vector3.One),
                        }),
                    null,
                    null),
            },
            duration);
    }
}
