using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>Anchors that inherit the rotation or offset in the axes of the target root, without a bone (ADR-0358).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static readonly Quaternion QuarterYaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RootAnchor_OffsetsInTheAxesOfTheRoot_AndTakesItsRotation(bool elapsed)
    {
        var fixture = new Fixture();
        var root = new StaticModelComponent { LocalPosition = new Vector3(1f, 2f, 3f), LocalOrientation = QuarterYaw };
        fixture.EnterRoot("Hero", root);
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData { Target = "Hero", InheritBoneRotation = true, OffsetInBoneSpace = true, Offset = new Vector3(0f, 0f, 2f) };
        CutsceneDirector director = elapsed ? fixture.World.CutsceneDirector : fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        // A quarter turn about +Y takes +Z to +X: the offset of 2 in front of the root lands 2 to its +X.
        AssertNear(new Vector3(3f, 2f, 3f), element.RootComponent!.LocalPosition);
        AssertSameRotation(QuarterYaw, element.RootComponent.LocalOrientation);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RootAnchor_FollowsTheRoot_OrKeepsWhatItReadAtTheStart(bool follow)
    {
        var fixture = new Fixture();
        var root = new StaticModelComponent();
        fixture.EnterRoot("Hero", root);
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData { Target = "Hero", InheritBoneRotation = true, OffsetInBoneSpace = true, Offset = Vector3.UnitZ, Follow = follow };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        AssertNear(Vector3.UnitZ, element.RootComponent!.LocalPosition);

        root.LocalOrientation = QuarterYaw;
        root.LocalPosition = new Vector3(0f, 5f, 0f);
        director.Step();

        AssertNear(follow ? new Vector3(1f, 5f, 0f) : Vector3.UnitZ, element.RootComponent.LocalPosition);
        AssertSameRotation(follow ? QuarterYaw : Quaternion.Identity, element.RootComponent.LocalOrientation);
    }

    [Fact]
    public void RootAnchor_ReadsTheRootOfTheChildNamedByItsPath()
    {
        var fixture = new Fixture();
        Entity parent = fixture.EnterRoot("Hero", new StaticModelComponent { LocalPosition = new Vector3(3f, 0f, 0f) });
        var child = new Entity { Name = "Head", RootComponent = new StaticModelComponent { LocalPosition = new Vector3(0f, 1f, 0f), LocalOrientation = QuarterYaw } };
        parent.AddChild(child);
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData { Target = "Hero", ChildPath = "Head", InheritBoneRotation = true, OffsetInBoneSpace = true, Offset = Vector3.UnitZ };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        AssertNear(new Vector3(4f, 1f, 0f), element.RootComponent!.LocalPosition);
        AssertSameRotation(QuarterYaw, element.RootComponent.LocalOrientation);
    }

    [Fact]
    public void RootAnchor_RemovesTheScaleOfTheRoot()
    {
        var fixture = new Fixture();
        var root = new StaticModelComponent { LocalOrientation = QuarterYaw, LocalScale = new Vector3(2f, 3f, 4f) };
        fixture.EnterRoot("Hero", root);
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData { Target = "Hero", InheritBoneRotation = true, OffsetInBoneSpace = true, Offset = Vector3.UnitZ };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        // The rigid axes only: the offset keeps its length and the element its own scale.
        AssertNear(Vector3.UnitX, element.RootComponent!.LocalPosition);
        AssertSameRotation(QuarterYaw, element.RootComponent.LocalOrientation);
        AssertNear(Vector3.One, element.RootComponent.LocalScale);
    }

    [Fact]
    public void RootAnchor_TurnsTheEmissionOfParticles()
    {
        var fixture = new Fixture();
        fixture.EnterRoot("Hero", new StaticModelComponent { LocalOrientation = QuarterYaw });
        VisualEffectParticlesElement element = fixture.Particles(DirectedEmitter());
        element.Anchor = new EffectAnchorData { Target = "Hero", InheritBoneRotation = true };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, element)) > 0, director.LastEffectFailure);

        Quaternion? emission = GetEmitters(fixture)[0].WorldEmissionRotation;
        Assert.True(emission.HasValue);
        AssertSameRotation(QuarterYaw, emission!.Value);
    }

    [Fact]
    public void RootAnchor_OnSeveralTargets_IsRefusedAtStart()
    {
        var fixture = new Fixture();
        fixture.EnterRoot("Hero", new StaticModelComponent());
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData { InheritBoneRotation = true };
        mesh.Anchor.Targets.Add("Hero");
        mesh.Anchor.Targets.Add("Hero");
        mesh.Name = "Several";
        CutsceneDirector director = fixture.Director();
        Assert.Equal(0, director.PlayEffect(Effect(2.0, mesh)));
        Assert.Contains("need a single target, with or without a bone", director.LastEffectFailure);

        // The anchor given by the play is checked when the effect starts.
        mesh.Anchor = null;
        var given = new EffectAnchorData { InheritBoneRotation = true };
        given.Targets.Add("Hero");
        Assert.Equal(0, director.PlayEffect(Effect(2.0, mesh), given));
        Assert.Contains("'Several'", director.LastEffectFailure);
        Assert.Contains("need a single target, with or without a bone", director.LastEffectFailure);
    }

    [Fact]
    public void BoneAnchor_StillReadsTheBone()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(1f, 2f, 3f));
        actor.LocalOrientation = QuarterYaw;
        var pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        SetHandPose(actor, pose, Vector3.UnitX, Vector3.UnitY);
        VisualEffectMeshElement onBone = Mesh(fixture, 0.0, null);
        onBone.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", InheritBoneRotation = true };
        VisualEffectMeshElement onRoot = Mesh(fixture, 0.0, null);
        onRoot.Anchor = new EffectAnchorData { Target = "Actor", InheritBoneRotation = true };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, onBone, onRoot)) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();

        AssertSameRotation(QuarterYaw, elements[1].RootComponent!.LocalOrientation);
        AssertNear(new Vector3(1f, 2f, 3f), elements[1].RootComponent!.LocalPosition);
        Assert.False(QuaternionsMatch(QuarterYaw, elements[0].RootComponent!.LocalOrientation));
    }
}

/// <summary>An anchor on the axes of the target root drawn at the render time of a clock (ADR-0351, ADR-0358).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectRootAnchorRenderClockTests
{
    [Fact]
    public void RootRotation_IsDrawnBySlerpBetweenTwoSteps()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body", InheritBoneRotation = true });
        Entity element = scene.PlayOne(mesh);
        Quaternion stepOne = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(10f));
        Quaternion stepTwo = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(30f));

        scene.Body.LocalOrientation = stepOne;
        scene.Frame();
        scene.Body.LocalOrientation = stepTwo;
        scene.Frame();
        Assert.True(Math.Abs(Quaternion.Dot(stepTwo, element.RootComponent!.LocalOrientation)) >= 1f - 1e-6f);

        // After the commit of step 2 the clock draws from step 1 (P) to step 2 (L): half way, the slerp of the two.
        scene.Clock.Advance(scene.Clock.IntervalSeconds / 2d);
        scene.Drawn(() =>
        {
            Quaternion drawn = Quaternion.CreateFromRotationMatrix(element.RootComponent.WorldMatrixWithScale);
            Quaternion expected = Quaternion.Slerp(stepOne, stepTwo, (float)scene.Clock.Alpha);
            Assert.True(Math.Abs(Quaternion.Dot(expected, drawn)) >= 1f - 1e-5f, $"Expected {expected}, got {drawn}.");
            Assert.False(Math.Abs(Quaternion.Dot(stepTwo, drawn)) >= 1f - 1e-6f);
        });
    }
}
