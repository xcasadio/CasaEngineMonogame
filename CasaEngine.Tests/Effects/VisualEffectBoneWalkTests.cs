using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>Anchors that draw their bone from a bone walk when their element is activated (ADR-0385).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private const int ChainLength = 5;

    [Fact]
    public void BoneWalkSeed_IsTheSeedOfThePlayMixedWithTheIndexOfTheWalk()
    {
        Assert.Equal(7u ^ 0x9E3779B9u, VisualEffectRuntime.GetBoneWalkSeed(7u, 0));
        Assert.Equal(7u ^ unchecked(2u * 0x9E3779B9u), VisualEffectRuntime.GetBoneWalkSeed(7u, 1));
        Assert.Equal(0x9E3779B9u, VisualEffectRuntime.GetBoneWalkSeed(0u, 0));
    }

    /// <summary>
    /// The walk law, written again here: rank = (previous + an integer drawn in [step_min, step_max]) mod n, one draw per element
    /// in the order of the activation steps then of the element indices, on a stream seeded by <see cref="VisualEffectRuntime.GetBoneWalkSeed"/>.
    /// </summary>
    [Fact]
    public void WalkLaw_DrawsOneBonePerElement_InTheOrderOfTheStepsThenOfTheIndices()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent chain = AddChain(fixture, "Chain");
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 1, stepMax: 3, initial: 2, starts: [2, 0, 1, 0, 2]);
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect);
        Assert.True(id > 0, director.LastEffectFailure);
        VisualEffectRuntime runtime = director.FindEffect(id)!;
        director.Step();
        director.Step();

        var random = new ParticleRandom(VisualEffectRuntime.GetBoneWalkSeed(effect.Seed, 0));
        long previous = 2;
        int[] order = [1, 3, 2, 0, 4];
        var expected = new int[order.Length];
        foreach (int element in order)
        {
            previous = (previous + random.NextInt(1, 3)) % ChainLength;
            expected[element] = (int)previous;
        }

        for (int element = 0; element < order.Length; element++)
        {
            Assert.True(runtime.TryGetDrawnBone(element, out string joint, out int rank));
            Assert.Equal(expected[element], rank);

            // The skin bones in palette order: rank r is the joint of palette r + 1 here, never the attach point.
            Assert.Equal($"B{rank}", joint);
            Assert.Equal(rank + 1, chain.CurrentModelPose.Skeleton.GetJoint(chain.CurrentModelPose.Skeleton.Joints.ToList().FindIndex(j => j.Name == joint)).SkinPaletteIndex);
        }
    }

    [Fact]
    public void UniformLaw_DrawsARankInTheWholeList()
    {
        var fixture = new Fixture();
        AddChain(fixture, "Chain");
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Uniform, stepMin: VisualEffectBoneWalk.DefaultStepMin, stepMax: null, initial: 0, starts: [0, 0, 0, 1, 1, 1]);
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect);
        Assert.True(id > 0, director.LastEffectFailure);
        VisualEffectRuntime runtime = director.FindEffect(id)!;
        director.Step();

        var random = new ParticleRandom(VisualEffectRuntime.GetBoneWalkSeed(effect.Seed, 0));
        for (int element = 0; element < 6; element++)
        {
            Assert.True(runtime.TryGetDrawnBone(element, out _, out int rank));
            Assert.Equal(random.NextInt(0, ChainLength - 1), rank);
        }
    }

    [Fact]
    public void NamedBones_AreTheCandidatesInTheirOrder()
    {
        var fixture = new Fixture();
        AddChain(fixture, "Chain");
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 1, stepMax: 1, initial: 0, starts: [0, 0, 0, 0]);
        effect.BoneWalks[0].Bones = ["B3", "Tip", "B0"];
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect);
        Assert.True(id > 0, director.LastEffectFailure);
        VisualEffectRuntime runtime = director.FindEffect(id)!;

        string[] expected = ["Tip", "B0", "B3", "Tip"];
        for (int element = 0; element < expected.Length; element++)
        {
            Assert.True(runtime.TryGetDrawnBone(element, out string joint, out int rank));
            Assert.Equal(expected[element], joint);
            Assert.Equal((element + 1) % 3, rank);
        }
    }

    [Fact]
    public void DrawnBone_IsReadAsAFixedBone()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent chain = AddChain(fixture, "Chain");
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 2, stepMax: 2, initial: 0, starts: [0]);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(effect) > 0, director.LastEffectFailure);

        // The chain goes up one unit per joint from the root at the origin: rank 2 is B2, at y = 3.
        Entity element = Assert.Single(fixture.Elements());
        AssertNear(new Vector3(0f, 3f, 0f), element.RootComponent!.LocalPosition);
        Assert.NotNull(chain);
    }

    /// <summary>
    /// R1: the bone of an element of step 0 is drawn before its initial placement is read. An element that keeps its first placement
    /// (it does not follow) therefore sits on the bone it drew, rank 1 from initial 0 here, never on the rank-0 bone.
    /// </summary>
    [Fact]
    public void ElementOfStep0_WithAnExtendedPlacement_IsPlacedOnTheBoneItDrew()
    {
        var fixture = new Fixture();
        AddChain(fixture, "Chain");
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 1, stepMax: 1, initial: 0, starts: [0]);
        ((VisualEffectMeshElement)effect.Elements[0]).Anchor!.InheritBoneRotation = true;
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect);
        Assert.True(id > 0, director.LastEffectFailure);
        Assert.True(director.FindEffect(id)!.TryGetDrawnBone(0, out _, out int rank));
        Assert.Equal(1, rank);

        // The chain goes up one unit per joint from the root at the origin: rank 1 is B1, at y = 2 (rank 0 would be y = 1).
        Entity element = Assert.Single(fixture.Elements());
        AssertNear(new Vector3(0f, 2f, 0f), element.RootComponent!.LocalPosition);
        director.Step();
        AssertNear(new Vector3(0f, 2f, 0f), element.RootComponent!.LocalPosition);
    }

    /// <summary>The skin list is in palette order, not in the order of the joints of the skeleton.</summary>
    [Fact]
    public void SkinRanks_FollowThePaletteOrder_NotTheOrderOfTheJoints()
    {
        var fixture = new Fixture();
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateChainMesh(skin: true, reversePalettes: true) };
        fixture.EnterRoot("Chain", mesh);
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 1, stepMax: 1, initial: 0, starts: [0, 0, 0]);
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect);
        Assert.True(id > 0, director.LastEffectFailure);
        VisualEffectRuntime runtime = director.FindEffect(id)!;

        // The palettes are 5 to 1 along the joints B0 to B4: rank r is the joint of palette r + 1, that is B(4 - r).
        string[] expected = ["B3", "B2", "B1"];
        for (int element = 0; element < expected.Length; element++)
        {
            Assert.True(runtime.TryGetDrawnBone(element, out string joint, out int rank));
            Assert.Equal(element + 1, rank);
            Assert.Equal(expected[element], joint);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ElementsOfStep0_DrawInTheOrderOfTheirIndices_WithOrWithoutAnExtendedPlacement(bool extendedFirst)
    {
        var fixture = new Fixture();
        AddChain(fixture, "Chain");
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 1, stepMax: 4, initial: 0, starts: [0, 0]);
        ((VisualEffectMeshElement)effect.Elements[extendedFirst ? 0 : 1]).Anchor!.InheritBoneRotation = true;
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect);
        Assert.True(id > 0, director.LastEffectFailure);
        VisualEffectRuntime runtime = director.FindEffect(id)!;

        var random = new ParticleRandom(VisualEffectRuntime.GetBoneWalkSeed(effect.Seed, 0));
        int first = random.NextInt(1, 4) % ChainLength;
        int second = (first + random.NextInt(1, 4)) % ChainLength;
        Assert.True(runtime.TryGetDrawnBone(0, out _, out int rank0));
        Assert.True(runtime.TryGetDrawnBone(1, out _, out int rank1));
        Assert.Equal(first, rank0);
        Assert.Equal(second, rank1);
    }

    [Fact]
    public void SameSeed_SameBones_AnotherSeed_AnotherStream_AndARestartDrawsAgain()
    {
        int[] Draws(uint? seed)
        {
            var fixture = new Fixture();
            AddChain(fixture, "Chain");
            VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 1, stepMax: 4, initial: 0, starts: [0, 0, 0, 0, 0, 0]);
            CutsceneDirector director = fixture.Director();
            var parameters = seed is { } value ? new Dictionary<string, float> { ["seed"] = value } : null;
            int id = director.PlayEffect(effect, parameters: parameters);
            Assert.True(id > 0, director.LastEffectFailure);
            int[] ranks = Ranks(director.FindEffect(id)!);

            // Played again in the same world, the effect draws again from the initial rank: the same bones.
            director.StopEffect(id);
            int again = director.PlayEffect(effect, parameters: parameters);
            Assert.True(again > 0, director.LastEffectFailure);
            Assert.Equal(ranks, Ranks(director.FindEffect(again)!));
            return ranks;
        }

        static int[] Ranks(VisualEffectRuntime runtime)
        {
            var ranks = new int[6];
            for (int element = 0; element < ranks.Length; element++)
            {
                Assert.True(runtime.TryGetDrawnBone(element, out _, out ranks[element]));
            }

            return ranks;
        }

        int[] first = Draws(null);
        Assert.Equal(first, Draws(null));
        int[] reseeded = Draws(4242u);
        var random = new ParticleRandom(VisualEffectRuntime.GetBoneWalkSeed(4242u, 0));
        long previous = 0;
        for (int element = 0; element < reseeded.Length; element++)
        {
            previous = (previous + random.NextInt(1, 4)) % ChainLength;
            Assert.Equal((int)previous, reseeded[element]);
        }

        Assert.NotEqual(first, reseeded);
    }

    [Fact]
    public void ParticlesOnADrawnBone_KeepTheSeedOfTheirElement()
    {
        Vector3[] Births(bool walk)
        {
            var fixture = new Fixture();
            AddChain(fixture, "Chain");
            VisualEffectParticlesElement element = fixture.Particles(Emitter(Rate));
            element.Anchor = walk
                ? new EffectAnchorData { Target = "Chain", BoneWalk = "walk" }
                : new EffectAnchorData { Target = "Chain", Bone = "B1" };
            VisualEffectAsset effect = Effect(2.0, element);
            effect.BoneWalks.Add(new VisualEffectBoneWalk { Name = "walk", Target = "Chain", StepMin = 1, StepMax = 1, Initial = 0 });
            CutsceneDirector director = fixture.Director();
            Assert.True(director.PlayEffect(effect) > 0, director.LastEffectFailure);
            director.Step();
            director.Step();
            ParticleEmitterRuntime emitter = GetEmitters(fixture)[0];
            var positions = new Vector3[emitter.AliveCount];
            for (int index = 0; index < positions.Length; index++)
            {
                positions[index] = emitter.Particles[emitter.AliveParticleIndices[index]].Position;
            }

            return positions;
        }

        Vector3[] fixedBone = Births(walk: false);
        Vector3[] drawnBone = Births(walk: true);
        Assert.NotEmpty(fixedBone);
        Assert.Equal(fixedBone.Length, drawnBone.Length);
        for (int index = 0; index < fixedBone.Length; index++)
        {
            AssertNear(fixedBone[index], drawnBone[index]);
        }
    }

    [Fact]
    public void BoneWalk_WithoutACandidate_IsRefusedAtStart_NamingTheElement()
    {
        var fixture = new Fixture();
        fixture.EnterRoot("Chain", new SkinnedMeshComponent { SkinnedMesh = CreateChainMesh(skin: false) });
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 1, stepMax: 1, initial: 0, starts: [0]);
        effect.Elements[0].Name = "Spark";
        CutsceneDirector director = fixture.Director();
        Assert.Equal(0, director.PlayEffect(effect));
        Assert.Contains("'Spark'", director.LastEffectFailure);
        Assert.Contains("has no skeleton bone to draw", director.LastEffectFailure);

        effect.BoneWalks[0].Bones = ["Missing"];
        Assert.Equal(0, director.PlayEffect(effect));
        Assert.Contains("joint 'Missing' was not found", director.LastEffectFailure);
    }

    /// <summary>
    /// ADR-0395: a declared attach point is not drawn. Last in the palette, it leaves the ranks of the bones before it as they are:
    /// the walk of n + 1 joints without the mark becomes the walk of the n bones.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADeclaredAttachPoint_LastInThePalette_IsNeverDrawn_AndTheRanksBeforeItStay(bool declared)
    {
        (string Joint, int Rank)[] draws = DrawTwiceAround(declared ? [ChainLength - 1] : []);

        int count = declared ? ChainLength - 1 : ChainLength;
        for (int draw = 0; draw < draws.Length; draw++)
        {
            int rank = (draw + 1) % count;
            Assert.Equal(($"B{rank}", rank), draws[draw]);
        }

        Assert.Equal(!declared, draws.Any(draw => draw.Joint == $"B{ChainLength - 1}"));
    }

    /// <summary>Declared in the middle of the palette, it shifts the ranks after it by one (ADR-0395, Consequences).</summary>
    [Fact]
    public void ADeclaredAttachPoint_InTheMiddleOfThePalette_ShiftsTheRanksAfterIt()
    {
        (string Joint, int Rank)[] draws = DrawTwiceAround([2]);

        Assert.Equal([("B1", 1), ("B3", 2), ("B4", 3), ("B0", 0), ("B1", 1)], draws[..5]);
        Assert.DoesNotContain(draws, draw => draw.Joint == "B2");
    }

    [Fact]
    public void AnExplicitList_MayNameADeclaredAttachPoint()
    {
        (string Joint, int Rank)[] draws = DrawTwiceAround([4], ["B4", "B0"]);

        Assert.Equal([("B0", 1), ("B4", 0), ("B0", 1), ("B4", 0)], draws[..4]);
    }

    [Fact]
    public void ASkinOfDeclaredAttachPointsOnly_IsRefusedAtStart()
    {
        var fixture = new Fixture();
        fixture.EnterRoot("Chain", new SkinnedMeshComponent { SkinnedMesh = CreateChainMesh(skin: true, declared: [0, 1, 2, 3, 4]) });
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 1, stepMax: 1, initial: 0, starts: [0]);
        CutsceneDirector director = fixture.Director();

        Assert.Equal(0, director.PlayEffect(effect));
        Assert.Contains("has no skeleton bone to draw", director.LastEffectFailure);
    }

    /// <summary>The key of the file, read by the glTF reader, reaches the walk: the uniform law never draws the marked joint.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMarkInTheGltf_TakesTheJointOutOfTheWalk(bool marked)
    {
        string path = marked ? CasaEngine.Tests.Animation.GltfAttachPointMarkTests.CreateProbe(("prop", true)) : CasaEngine.Tests.Animation.GltfAttachPointMarkTests.CreateProbe();
        try
        {
            var fixture = new Fixture();
            fixture.EnterRoot("Chain", CasaEngine.Tests.Cutscenes.AttachPointJointTests.CreateRig(path));
            VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Uniform, stepMin: VisualEffectBoneWalk.DefaultStepMin, stepMax: null, initial: 0, starts: new int[40]);
            CutsceneDirector director = fixture.Director();
            int id = director.PlayEffect(effect);
            Assert.True(id > 0, director.LastEffectFailure);

            string[] drawn = Drawn(director.FindEffect(id)!, 40).Select(draw => draw.Joint).Distinct().Order(StringComparer.Ordinal).ToArray();

            string[] expected = marked ? ["arm", "root"] : ["arm", "prop", "root"];
            Assert.Equal(expected, drawn);
        }
        finally
        {
            CasaEngine.Tests.Cutscenes.AttachPointJointTests.DeleteProbeDirectory(path);
        }
    }

    // A walk by steps of 1 from rank 0, twice around the chain, on a chain that declares these joints attach points.
    private static (string Joint, int Rank)[] DrawTwiceAround(int[] declared, List<string> bones = null)
    {
        var fixture = new Fixture();
        fixture.EnterRoot("Chain", new SkinnedMeshComponent { SkinnedMesh = CreateChainMesh(skin: true, declared: declared) });
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 1, stepMax: 1, initial: 0, starts: new int[ChainLength * 2]);
        effect.BoneWalks[0].Bones = bones;
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect);
        Assert.True(id > 0, director.LastEffectFailure);
        return Drawn(director.FindEffect(id)!, ChainLength * 2);
    }

    private static (string Joint, int Rank)[] Drawn(VisualEffectRuntime runtime, int count)
    {
        var draws = new (string Joint, int Rank)[count];
        for (int element = 0; element < count; element++)
        {
            Assert.True(runtime.TryGetDrawnBone(element, out string joint, out int rank));
            draws[element] = (joint, rank);
        }

        return draws;
    }

    [Fact]
    public void BoneWalks_AllocateNothingByStep_ActivationsIncluded()
    {
        var fixture = new Fixture();
        AddChain(fixture, "Chain");
        VisualEffectAsset effect = ChainEffect(fixture.ModelId, VisualEffectBoneWalkLaw.Walk, stepMin: 1, stepMax: 3, initial: 0, starts: [0, 10, 40, 120]);
        effect.DurationSeconds = 100.0;
        ((VisualEffectMeshElement)effect.Elements[1]).Anchor!.InheritBoneRotation = true;
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect);
        Assert.True(id > 0, director.LastEffectFailure);
        for (int step = 0; step < 4; step++)
        {
            director.Step();
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            director.Step();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(director.FindEffect(id)!.TryGetDrawnBone(3, out _, out _));
    }

    /// <summary>
    /// O12 on a model read by the glTF reader of the engine: palette 0 is its dummy bone, which is not a joint; the skin list has n
    /// entries, rank r is the joint of palette r + 1, and from initial 0 a step d draws rank d mod n.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(40)]
    public void SkinRanks_OfAGltfModel_AreThePalettesMinusOne(int step)
    {
        string path = Path.Combine(FindSolutionRoot(), "CasaEngine.Demos", "Content", "SkinnedMesh", "Soldier.glb");
        RiggedModel rigged = new GltfRiggedModelReader().LoadAsset(path)!;
        rigged.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        var skinned = new SkinnedMesh();
        skinned.SetRiggedModel(rigged);
        var fixture = new Fixture();
        var mesh = new SkinnedMeshComponent { SkinnedMesh = skinned };
        fixture.EnterRoot("Soldier", mesh);
        SkeletonDefinition skeleton = mesh.CurrentModelPose.Skeleton;
        int skinCount = skeleton.Joints.Count(joint => joint.SkinPaletteIndex >= 0);
        Assert.True(skinCount > 1);
        Assert.DoesNotContain(skeleton.Joints, joint => joint.SkinPaletteIndex == 0);

        VisualEffectMeshElement element = Mesh(fixture, 0.0, null);
        element.Anchor = new EffectAnchorData { Target = "Soldier", BoneWalk = "walk" };
        VisualEffectAsset effect = Effect(1.0, element);
        effect.BoneWalks.Add(new VisualEffectBoneWalk { Name = "walk", Target = "Soldier", StepMin = step, StepMax = step, Initial = 0 });
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect);
        Assert.True(id > 0, director.LastEffectFailure);

        Assert.True(director.FindEffect(id)!.TryGetDrawnBone(0, out string joint, out int rank));
        Assert.Equal(step % skinCount, rank);
        Assert.True(skeleton.TryGetJointIndex(joint, out int jointIndex));
        Assert.Equal(rank + 1, skeleton.GetJoint(jointIndex).SkinPaletteIndex);
    }

    /// <summary>
    /// The sample <c>AnchorDraws.vfx</c> on its rigged model draws the bones its README lists: the walk "sparks" goes from rank 0
    /// by steps of 1 to 16 over the 49 skin bones of <c>Soldier.glb</c>, one draw per spark element, in the order of their starts.
    /// </summary>
    [Theory]
    [InlineData(1u, 9, "mixamorig:LeftHand", 25, "mixamorig:RightForeArm", 41, "mixamorig:LeftUpLeg")]
    [InlineData(7u, 15, "mixamorig:LeftHandMiddle1", 25, "mixamorig:RightForeArm", 35, "mixamorig:RightHandMiddle3")]
    public void AnchorDrawsSample_DrawsTheBonesItsReadmeLists(uint seed, int rank1, string bone1, int rank2, string bone2, int rank3, string bone3)
    {
        string sample = Path.Combine(FindSolutionRoot(), "Projects", "SkinnedAnimationSample");
        var effect = new VisualEffectAsset();
        effect.Load(Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(sample, "Effects", "AnchorDraws.vfx"))));
        Assert.True(effect.Validate().IsValid, string.Join("; ", effect.Validate().Errors));
        effect.Seed = seed;

        var fixture = new Fixture();
        fixture.Add(new StaticModel(), "box", ((VisualEffectMeshElement)effect.Elements[0]).ModelAssetId);
        var sparks = new ParticleEffectAsset();
        sparks.Emitters.Add(Emitter(Rate));
        fixture.Add(sparks, "sparks", ((VisualEffectParticlesElement)effect.Elements[1]).ParticleAssetId);
        RiggedModel rigged = new GltfRiggedModelReader().LoadAsset(Path.Combine(sample, "Models", "Soldier.glb"))!;
        rigged.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        var skinned = new SkinnedMesh();
        skinned.SetRiggedModel(rigged);
        var mesh = new SkinnedMeshComponent { SkinnedMesh = skinned };
        Entity actor = fixture.EnterRoot("AnchorPoseRig", mesh);
        Assert.Equal(49, mesh.CurrentModelPose.Skeleton.Joints.Count(joint => joint.SkinPaletteIndex >= 0));

        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect, roles: new Dictionary<string, Entity> { ["actor"] = actor });
        Assert.True(id > 0, director.LastEffectFailure);
        VisualEffectRuntime runtime = director.FindEffect(id)!;
        for (int step = 0; step < 5; step++)
        {
            director.Step();
        }

        (int Rank, string Bone)[] expected = [(rank1, bone1), (rank2, bone2), (rank3, bone3)];
        for (int spark = 0; spark < expected.Length; spark++)
        {
            Assert.True(runtime.TryGetDrawnBone(spark + 1, out string joint, out int rank));
            Assert.Equal(expected[spark], (rank, joint));
        }
    }

    /// <summary>
    /// The sample <c>SkinWalkSparks.vfx</c> on its rig draws the bones its README lists, never the joint "prop" of the skin, a
    /// declared attach point (ADR-0395). Without the declaration both seeds draw it twice.
    /// </summary>
    [Theory]
    [InlineData(1u, true, "middle", "middle", "upper")]
    [InlineData(5u, true, "middle", "lower", "upper")]
    [InlineData(1u, false, "lower", "prop", "prop")]
    [InlineData(5u, false, "lower", "prop", "prop")]
    public void SkinWalkSample_NeverDrawsTheDeclaredAttachPoint(uint seed, bool declared, string bone1, string bone2, string bone3)
    {
        string sample = Path.Combine(FindSolutionRoot(), "Projects", "SkinnedAnimationSample");
        var effect = new VisualEffectAsset();
        effect.Load(Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(sample, "Effects", "SkinWalkSparks.vfx"))));
        effect.Seed = seed;
        var fixture = new Fixture();
        var sparks = new ParticleEffectAsset();
        sparks.Emitters.Add(Emitter(Rate));
        fixture.Add(sparks, "sparks", ((VisualEffectParticlesElement)effect.Elements[0]).ParticleAssetId);

        string gltf = File.ReadAllText(Path.Combine(sample, "Models", "SkinWalk", "skin-walk-rig.gltf"));
        string path = Path.Combine(Path.GetTempPath(), $"casa-skin-walk-{Guid.NewGuid():N}.gltf");
        RiggedModel rigged;
        try
        {
            var root = Newtonsoft.Json.Linq.JObject.Parse(gltf);
            if (!declared)
            {
                ((Newtonsoft.Json.Linq.JObject)root["nodes"]!.Single(node => (string)node["name"] == "prop")).Remove("extras");
            }

            File.WriteAllText(path, root.ToString());
            rigged = new GltfRiggedModelReader().LoadAsset(path)!;
        }
        finally
        {
            File.Delete(path);
        }

        rigged.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        var skinned = new SkinnedMesh();
        skinned.SetRiggedModel(rigged);
        Entity actor = fixture.EnterRoot("SkinWalkRig", new SkinnedMeshComponent { SkinnedMesh = skinned });

        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(effect, roles: new Dictionary<string, Entity> { ["actor"] = actor });
        Assert.True(id > 0, director.LastEffectFailure);
        for (int step = 0; step < 5; step++)
        {
            director.Step();
        }

        string[] expected = [bone1, bone2, bone3];
        for (int spark = 0; spark < expected.Length; spark++)
        {
            Assert.True(director.FindEffect(id)!.TryGetDrawnBone(spark, out string joint, out _));
            Assert.Equal(expected[spark], joint);
        }
    }

    private static string FindSolutionRoot()
    {
        DirectoryInfo directory = new(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.Editor.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("repository root not found");
    }

    /// <summary>One mesh element per start step (in steps of the fixture clock), each on the walk "walk" of the entity "Chain".</summary>
    private static VisualEffectAsset ChainEffect(Guid modelId, VisualEffectBoneWalkLaw law, int stepMin, int? stepMax, int initial, int[] starts)
    {
        var effect = new VisualEffectAsset { DurationSeconds = 3.0 };
        effect.BoneWalks.Add(new VisualEffectBoneWalk { Name = "walk", Target = "Chain", Law = law, StepMin = stepMin, StepMax = stepMax, Initial = initial });
        foreach (int start in starts)
        {
            effect.Elements.Add(new VisualEffectMeshElement
            {
                ModelAssetId = modelId,
                StartSeconds = start / (double)Rate,
                Anchor = new EffectAnchorData { Target = "Chain", BoneWalk = "walk" },
            });
        }

        return effect;
    }

    private static SkinnedMeshComponent AddChain(Fixture fixture, string name)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateChainMesh(skin: true) };
        fixture.EnterRoot(name, mesh);
        return mesh;
    }

    /// <summary>
    /// A chain of <see cref="ChainLength"/> skin bones B0 to B4, each one unit above its parent, with palettes 1 to 5 as the glTF
    /// reader gives them, listed in reverse palette order, and an attach point "Tip" (no palette) at the top. The bones of
    /// <paramref name="declared"/> are declared attach points.
    /// </summary>
    private static SkinnedMesh CreateChainMesh(bool skin, bool reversePalettes = false, int[] declared = null)
    {
        var joints = new List<SkeletonJointDefinition>();
        var names = new List<string>();
        for (int index = 0; index < ChainLength; index++)
        {
            names.Add($"B{index}");
            joints.Add(new SkeletonJointDefinition(
                $"B{index}", index - 1, new BoneTransform(Vector3.UnitY, Quaternion.Identity, Vector3.One), Matrix.Identity, skin ? (reversePalettes ? ChainLength - index : index + 1) : -1)
            {
                IsDeclaredAttachPoint = declared != null && declared.Contains(index),
            });
        }

        names.Add("Tip");
        joints.Add(new SkeletonJointDefinition("Tip", ChainLength - 1, new BoneTransform(Vector3.UnitY, Quaternion.Identity, Vector3.One), Matrix.Identity));
        var skeleton = new SkeletonDefinition(joints);

        var riggedModel = new RiggedModel();
        RiggedModel.RiggedModelNode parent = null;
        foreach (string nodeName in names)
        {
            var node = new RiggedModel.RiggedModelNode
            {
                Name = nodeName,
                IsTheRootNode = parent == null,
                IsThisARealBone = true,
                BoneShaderFinalTransformIndex = riggedModel.FlatListToAllNodes.Count,
                BindLocalTransformMg = Matrix.CreateTranslation(Vector3.UnitY),
                LocalTransformMg = Matrix.CreateTranslation(Vector3.UnitY),
                CombinedTransformMg = Matrix.Identity,
                OffsetMatrixMg = Matrix.Identity,
                Parent = parent,
                IsDeclaredAttachPoint = skeleton.GetJoint(riggedModel.FlatListToAllNodes.Count).IsDeclaredAttachPoint,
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
        riggedModel.NumberOfBonesInUse = names.Count;
        riggedModel.NumberOfNodesInUse = names.Count;
        riggedModel.OverrideRuntimeAnimationAssets(skeleton, new[] { new AnimationClip("Idle", skeleton, Array.Empty<JointAnimationTrack>(), 1f) });
        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }
}
