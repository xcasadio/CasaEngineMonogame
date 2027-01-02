using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Cutscenes;
using CasaEngine.Tests.Scene;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Effects;

/// <summary>
/// The visual effects (ADR-0351) played by a cutscene director on a clock the game advances, 4 steps per second so that a step is
/// a quarter of a second: a track is read at the exact step, an element lives from its start inclusive to its end exclusive.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed partial class VisualEffectRuntimeTests
{
    private const int Rate = 4;
    private const float StepSeconds = 1f / Rate;

    // ---- Lifetime and tracks ---------------------------------------------------------------------------------

    [Fact]
    public void ATrack_IsReadAtTheExactStep_StepZeroAtPlayTime_AndTheElementEndsWithTheEffect()
    {
        var fixture = new Fixture();
        VisualEffectAsset effect = Effect(1.0, Mesh(fixture, 0.0, null, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (1.0, 1f))));
        CutsceneDirector director = fixture.Director();

        int id = director.PlayEffect(effect);
        Entity element = Assert.Single(fixture.Elements());

        // Step 0 is shown at once, before any Step().
        Assert.True(id > 0);
        Assert.True(element.IsEnabled);
        Assert.True(element.IsVisible);
        Assert.Equal(0f, Draw(element).Opacity, 4);

        var seen = new List<float>();
        for (int step = 0; step < 3; step++)
        {
            director.Step();
            seen.Add(Draw(element).Opacity);
        }

        Assert.Equal([0.25f, 0.5f, 0.75f], seen);
        Assert.True(director.IsEffectPlaying(id));

        // Step 4 is the duration: the effect lives at steps 0 to 3 only, a key at the end is never applied.
        director.Step();
        Assert.False(director.IsEffectPlaying(id));
        Assert.True(element.ToBeRemoved);
        Assert.Equal(0.75f, Draw(element).Opacity, 4);
    }

    [Fact]
    public void ElementEnd_IsExclusive_KeyAtEndNotApplied()
    {
        var fixture = new Fixture();
        VisualEffectAsset effect = Effect(2.0, Mesh(fixture, 0.0, 0.5, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (0.5, 1f))));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(effect);
        Entity element = Assert.Single(fixture.Elements());

        director.Step();
        Assert.False(element.ToBeRemoved);
        Assert.Equal(0.5f, Draw(element).Opacity, 4);

        // Step 2 is the end of the element: it is gone, and the value of the key at its end was never applied.
        director.Step();
        Assert.True(element.ToBeRemoved);
        Assert.Equal(0.5f, Draw(element).Opacity, 4);
    }

    [Fact]
    public void AnElement_IsCreatedAtPlayTime_DisabledAndHidden_AndActivatedAtItsStart()
    {
        var fixture = new Fixture();
        VisualEffectAsset effect = Effect(2.0, Mesh(fixture, 0.5, null, Number(EffectTrackInterpolation.Step, (0.0, 1f))));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(effect);
        Entity element = Assert.Single(fixture.Elements());

        Assert.False(element.IsEnabled);
        Assert.False(element.IsVisible);
        director.Step();
        Assert.False(element.IsEnabled);

        director.Step();
        Assert.True(element.IsEnabled);
        Assert.True(element.IsVisible);
        Assert.Equal(1f, Draw(element).Opacity);
    }

    [Fact]
    public void TheVisibleTrack_ShowsAndHidesAMeshElement()
    {
        var fixture = new Fixture();
        var visible = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step);
        visible.AddBooleanKey(0.0, true);
        visible.AddBooleanKey(0.5, false);
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, visible));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(2.0, mesh));
        Entity element = Assert.Single(fixture.Elements());

        director.Step();
        Assert.True(element.IsVisible);
        director.Step();
        Assert.False(element.IsVisible);
    }

    [Fact]
    public void AMeshElement_TakesItsScaleColorTintAndBlendFromItsTracks()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, Number(EffectTrackInterpolation.Step, (0.0, 2f))));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, Color(new Vector4(0.5f, 0.25f, 1f, 1f))));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintColor, Color(new Vector4(1f, 0f, 0f, 1f))));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, Number(EffectTrackInterpolation.Step, (0.0, 0.5f))));
        var blend = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
        blend.AddEnumKey(0.0, (int)RiggedMaterialBlendMode.Additive);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Blend, blend));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(1.0, mesh));
        Entity element = Assert.Single(fixture.Elements());

        StaticModelEffectDraw draw = Draw(element);
        Assert.Equal(new Vector3(2f, 2f, 2f), element.RootComponent!.LocalScale);
        Assert.Equal(new Vector3(0.5f, 0.25f, 1f), draw.ColorMultiplier);
        Assert.Equal(new Vector3(1f, 0f, 0f), draw.BaseTintColor);
        Assert.Equal(0.5f, draw.BaseTintAmount);
        Assert.Equal(RiggedMaterialBlendMode.Additive, draw.BlendMode);
    }

    [Fact]
    public void APlayParameter_ScalesATrack_AndAnUnsuppliedOneTakesItsDefault()
    {
        var fixture = new Fixture();
        var track = Number(EffectTrackInterpolation.Step, (0.0, 0.25f));
        track.ScaleByParameter = "power";
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, track));
        VisualEffectAsset effect = Effect(1.0, mesh);
        effect.Parameters.Add(new VisualEffectParameter("power", 2f));
        CutsceneDirector director = fixture.Director();

        director.PlayEffect(effect);
        director.PlayEffect(effect, null, null, new Dictionary<string, float> { ["power"] = 4f });

        List<Entity> elements = fixture.Elements();
        Assert.Equal(2, elements.Count);
        Assert.Equal(0.5f, Draw(elements[0]).Opacity, 4);
        Assert.Equal(1f, Draw(elements[1]).Opacity, 4);
    }

    // ---- The clock -------------------------------------------------------------------------------------------

    [Fact]
    public void PlayDuringStepFromEventHandler_StepZeroAfterThatStep_StepOneAfterNext()
    {
        var fixture = new Fixture();
        VisualEffectAsset effect = Effect(2.0, Mesh(fixture, 0.0, null, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (2.0, 2f))));
        CutsceneDirector director = fixture.Director();
        Entity element = null;
        var seen = new List<float>();
        director.EventRaised += (in CutsceneEventNotification _) =>
        {
            director.PlayEffect(effect);
            element = Assert.Single(fixture.Elements());
        };
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = StepSeconds });
        sequence.Actions.Add(new EventCutsceneActionData { Name = "go" });
        director.Play(new CutsceneAsset { Name = "go", RootAction = sequence });

        int stepOfTheEvent = -1;
        for (int step = 0; step < 6; step++)
        {
            director.Step();
            if (element != null)
            {
                if (stepOfTheEvent < 0)
                {
                    stepOfTheEvent = step;
                }

                seen.Add(Draw(element).Opacity);
            }
        }

        // The value is the time in seconds: step 0 (0) after the step of the event, step 1 (0.25) after the next one.
        Assert.True(stepOfTheEvent >= 0);
        Assert.Equal([0f, 0.25f, 0.5f, 0.75f], seen.Take(4).ToArray());
    }

    [Fact]
    public void AnEffectStartedBetweenSteps_ShowsStepOneAtTheNextStep()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        director.Step();
        director.PlayEffect(Effect(2.0, Mesh(fixture, 0.0, null, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (2.0, 2f)))));
        Entity element = Assert.Single(fixture.Elements());

        Assert.Equal(0f, Draw(element).Opacity, 4);
        director.Step();
        Assert.Equal(0.25f, Draw(element).Opacity, 4);
    }

    [Fact]
    public void WithoutAStepClock_TheEffectFollowsTheTimeOfTheWorld()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.World.CutsceneDirector;
        director.PlayEffect(Effect(1.0, Mesh(fixture, 0.0, null, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (1.0, 1f)))));
        Entity element = Assert.Single(fixture.Elements());

        fixture.World.RuntimeSystems.PoseCameraShots(new CasaEngine.Core.Time.FrameTime(0.5f, 0.5f, 0f, 0f, 1f, 0));
        Assert.Equal(0.5f, Draw(element).Opacity, 4);

        fixture.World.RuntimeSystems.PoseCameraShots(new CasaEngine.Core.Time.FrameTime(0.5f, 0.5f, 0f, 0f, 1f, 0));
        Assert.True(element.ToBeRemoved);
        Assert.Equal(0, director.EffectCount);
    }

    // ---- bound_meshes ----------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ChildBoundMeshes_OnlyChangeTheSelectedEntity_AndRestoreUnlessKept(bool keep, bool nested)
    {
        var fixture = new Fixture();
        var parentMesh = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() };
        Entity parent = fixture.EnterRoot("Hero", parentMesh);
        var childMesh = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() };
        var child = new Entity { Name = "Child", RootComponent = childMesh, IsVisible = false, IsEnabled = false };
        var siblingMesh = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() };
        parent.AddChild(new Entity { Name = "Sibling", RootComponent = siblingMesh });
        Entity branch = parent;
        if (nested)
        {
            branch = new Entity { Name = "Rig" };
            parent.AddChild(branch);
        }

        branch.AddChild(child);
        var descendantMesh = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() };
        child.AddChild(new Entity { Name = "Descendant", RootComponent = descendantMesh });
        var bound = new VisualEffectBoundMeshesElement
        {
            Target = nested ? "Hero" : "$hero",
            ChildPath = nested ? "Rig/Child" : "Child",
            KeepAtEnd = keep,
        };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Step, (0.0, 0.25f))));
        CutsceneDirector director = fixture.Director();

        int id = director.PlayEffect(Effect(1.0, bound), null, new Dictionary<string, Entity> { ["hero"] = parent });
        Assert.True(id > 0, director.LastEffectFailure);
        Assert.Equal(0.25f, childMesh.Opacity);
        Assert.Equal(1f, parentMesh.Opacity);
        Assert.Equal(1f, siblingMesh.Opacity);
        Assert.Equal(1f, descendantMesh.Opacity);
        Assert.DoesNotContain(child, fixture.World.Entities);
        director.StopEffect(id);
        Assert.Equal(keep ? 0.25f : 1f, childMesh.Opacity);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChildAnchor_FollowsTheResolvedChild_AndDoesNotRetargetAfterBranchRemoval(bool elapsed)
    {
        var fixture = new Fixture();
        var root = new StaticModelComponent { LocalPosition = new Vector3(3f, 0f, 0f) };
        Entity parent = fixture.EnterRoot("Hero", root);
        var rig = new Entity { Name = "Rig", RootComponent = new StaticModelComponent() };
        var child = new Entity { Name = "Child", RootComponent = new StaticModelComponent { LocalPosition = new Vector3(2f, 0f, 0f) } };
        parent.AddChild(rig);
        rig.AddChild(child);
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData { Target = "Hero", ChildPath = "Rig/Child" };
        CutsceneDirector director = elapsed ? fixture.World.CutsceneDirector : fixture.Director();
        int id = director.PlayEffect(Effect(2.0, mesh));
        Assert.True(id > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        Assert.Equal(5f, element.RootComponent.LocalPosition.X, 4);
        root.LocalPosition = new Vector3(8f, 0f, 0f);
        child.RootComponent.LocalPosition = new Vector3(4f, 0f, 0f);
        Advance();
        Assert.Equal(12f, element.RootComponent.LocalPosition.X, 4);
        rig.Destroy();
        root.LocalPosition = new Vector3(30f, 0f, 0f);
        Advance();
        Assert.Equal(12f, element.RootComponent.LocalPosition.X, 4);
        parent.RemoveChild(rig);
        var replacement = new Entity { Name = "Rig", RootComponent = new StaticModelComponent() };
        parent.AddChild(replacement);
        replacement.AddChild(new Entity { Name = "Child", RootComponent = new StaticModelComponent() });
        Advance();
        Assert.Equal(12f, element.RootComponent.LocalPosition.X, 4);

        void Advance()
        {
            if (elapsed)
            {
                director.AdvanceEffects(StepSeconds);
            }
            else
            {
                director.Step();
            }
        }
    }

    [Fact]
    public void DelayedChildAnchorWithoutFollow_SamplesAtActivation()
    {
        var fixture = new Fixture();
        Entity parent = fixture.EnterRoot("Hero", new StaticModelComponent());
        var childRoot = new StaticModelComponent { LocalPosition = Vector3.UnitX };
        parent.AddChild(new Entity { Name = "Child", RootComponent = childRoot });
        var anchor = new EffectAnchorData { Target = "Hero", ChildPath = "Child", Follow = false };
        VisualEffectMeshElement delayed = Mesh(fixture, 0.5, null);
        delayed.Anchor = null; // Exercise the anchor passed directly to PlayEffect.
        CutsceneDirector director = fixture.Director();

        Assert.True(director.PlayEffect(Effect(2.0, delayed), anchor) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        Assert.False(element.IsEnabled);
        director.Step();
        childRoot.LocalPosition = new Vector3(7f, 0f, 0f);
        director.Step();
        Assert.True(element.IsEnabled);
        Assert.Equal(7f, element.RootComponent.Position.X);
        childRoot.LocalPosition = new Vector3(9f, 0f, 0f);
        director.Step();
        Assert.Equal(7f, element.RootComponent.Position.X);
    }

    [Theory]
    [InlineData("../Child", false)]
    [InlineData("Child", true)]
    public void InvalidChildPathOnAnAnchorPassedInCode_FailsBeforeStarting(string childPath, bool fixedPosition)
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = null;
        var anchor = new EffectAnchorData { Target = "Hero", ChildPath = childPath, Position = fixedPosition ? Vector3.Zero : null };
        CutsceneDirector director = fixture.Director();

        Assert.Equal(0, director.PlayEffect(Effect(1.0, mesh), anchor));
        Assert.Contains("child_path", director.LastEffectFailure);
        Assert.Contains(childPath, director.LastEffectFailure);
        Assert.Empty(fixture.Elements());
    }

    [Fact]
    public void ChildAnchors_ReadTheLogicPose_AndTheirEffectsAreDrawnOnTheClockOfTheChild()
    {
        var fixture = new Fixture();
        var parentRoot = new StaticModelComponent();
        Entity parent = fixture.EnterRoot("Hero", parentRoot);
        var childRoot = new SkinnedMeshComponent
        {
            SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(),
            LocalPosition = new Vector3(2f, 0f, 0f),
        };
        parent.AddChild(new Entity { Name = "Child", RootComponent = childRoot });
        var clock = new RenderInterpolationClock(StepSeconds);
        parentRoot.AttachRenderInterpolation(clock);
        childRoot.AttachRenderInterpolation(clock);
        childRoot.PlayAnimation(0, false);
        childRoot.PauseAnimation();

        VisualEffectMeshElement rootAnchor = Mesh(fixture, 0.0, null);
        rootAnchor.Anchor = new EffectAnchorData { Target = "Hero", ChildPath = "Child" };
        VisualEffectMeshElement boneAnchor = Mesh(fixture, 0.0, null);
        boneAnchor.Anchor = new EffectAnchorData { Target = "Hero", ChildPath = "Child", Bone = "Hand" };
        CutsceneDirector director = fixture.Director();
        director.RenderInterpolationClock = clock;

        // Pose as PlayClip does: the logic uses the half step, the palette uses the whole key.
        childRoot.DriveAnimation(0.125f, StepSeconds);
        childRoot.SetRenderAnimationTime(0f);
        Assert.True(director.PlayEffect(Effect(2.0, rootAnchor, boneAnchor)) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();
        Assert.Equal(2, elements.Count);
        clock.Commit();
        clock.OpenRenderScope();
        try
        {
            AssertX(2f, DrawnBoneX());
        }
        finally
        {
            clock.CloseRenderScope();
        }

        clock.Advance(StepSeconds);
        parentRoot.LocalPosition = new Vector3(8f, 0f, 0f);
        childRoot.DriveAnimation(0.375f, StepSeconds);
        childRoot.SetRenderAnimationTime(0.25f);
        director.Step();
        clock.Commit();

        AssertX(10f, childRoot.Position.X);
        AssertX(11.5f, childRoot.Position.X + childRoot.CurrentModelPose.GetTransform(1).Translation.X);
        AssertEffectPositions();
        clock.Advance(StepSeconds / 2);
        Assert.Equal(0.5f, clock.Alpha);
        clock.OpenRenderScope();
        try
        {
            // ADR-0378: the elements are drawn on the clock of the child, between their logic placements of the two steps
            // (2 then 10 for the root, 2.5 then 11.5 for the bone read in the logic pose).
            AssertX(6f, childRoot.Position.X);
            AssertX(6.5f, DrawnBoneX());
            Assert.Same(clock, elements[0].RootComponent.RenderInterpolationClock);
            AssertX(6f, elements[0].RootComponent.Position.X);
            AssertX(7f, elements[1].RootComponent.Position.X);
        }
        finally
        {
            clock.CloseRenderScope();
        }

        float DrawnBoneX()
        {
            var pose = (ISkinnedMeshPoseProvider)typeof(SkinnedMeshComponent)
                .GetField("_renderPose", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(childRoot);
            return (pose.SkinningPalette[1] * childRoot.WorldMatrixWithScale).Translation.X;
        }

        void AssertEffectPositions()
        {
            AssertX(10f, elements[0].RootComponent.Position.X);
            AssertX(11.5f, elements[1].RootComponent.Position.X);
        }

        static void AssertX(float expected, float actual) => Assert.InRange(actual, expected - 1e-4f, expected + 1e-4f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChildPath_MissingOrAmbiguous_FailsEvenForDelayedElement(bool ambiguous)
    {
        var fixture = new Fixture();
        var parentMesh = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() };
        Entity parent = fixture.EnterRoot("Hero", parentMesh);
        Entity other = fixture.EnterRoot("Other", new StaticModelComponent());
        other.AddChild(new Entity { Name = "Rig", RootComponent = new StaticModelComponent() });
        if (ambiguous)
        {
            parent.AddChild(new Entity { Name = "Rig", RootComponent = new StaticModelComponent() });
            parent.AddChild(new Entity { Name = "Rig", RootComponent = new StaticModelComponent() });
        }

        VisualEffectMeshElement delayed = Mesh(fixture, 0.5, null);
        delayed.Anchor = new EffectAnchorData { Target = "Hero", ChildPath = "Rig/Child" };
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Step, (0.0, 0.25f))));
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(1.0, bound, Mesh(fixture, 0.0, null), delayed));
        Assert.Equal(0, id);
        Assert.Contains("spark", director.LastEffectFailure);
        Assert.Contains("element 2", director.LastEffectFailure);
        Assert.Contains("Hero", director.LastEffectFailure);
        Assert.Contains("Rig/Child", director.LastEffectFailure);
        Assert.Contains(ambiguous ? "ambiguous" : "not found", director.LastEffectFailure);
        Assert.Equal(0, director.EffectCount);
        Assert.Equal(1f, parentMesh.Opacity);
        Assert.All(fixture.Elements(), element => Assert.True(element.ToBeRemoved));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundMeshes_AreRestoredAtTheEnd_UnlessKeepAtEnd(bool keepAtEnd)
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        var tint = Number(EffectTrackInterpolation.Linear, (0.0, 0f), (1.0, 1f));
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero", KeepAtEnd = keepAtEnd };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, tint));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(1.0, bound));

        Assert.Equal(0f, body.BaseTintAmount, 4);
        director.Step();
        Assert.Equal(0.25f, body.BaseTintAmount, 4);
        director.Step();
        director.Step();
        Assert.Equal(0.75f, body.BaseTintAmount, 4);
        director.Step();

        Assert.Equal(keepAtEnd ? 0.75f : 0f, body.BaseTintAmount, 4);
    }

    [Fact]
    public void BoundMeshes_AnExplicitBlendTrackWinsEvenAtFullOpacity()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity,
            Number(EffectTrackInterpolation.Step, (0.0, 1f), (0.25, 0.5f))));
        var blend = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
        blend.AddEnumKey(0.0, (int)RiggedMaterialBlendMode.Additive);
        blend.AddEnumKey(0.25, (int)RiggedMaterialBlendMode.Subtractive);
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Blend, blend));
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(1.0, bound));

        Assert.Equal(1f, body.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Additive, body.BlendModeOverride);
        director.Step();
        Assert.Equal(0.5f, body.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Subtractive, body.BlendModeOverride);
        Assert.False(body.BlendOverride.UseNearestFadedSurface);
        director.StopEffect(id);
        Assert.Null(body.BlendModeOverride);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(RiggedMaterialBlendMode.Subtractive, false)]
    [InlineData(null, true)]
    public void BoundMeshes_OpacityAloneBlendsOnlyBelowFullOpacity(RiggedMaterialBlendMode? initialBlend, bool keepAtEnd)
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        body.Opacity = 0.8f;
        body.BlendModeOverride = initialBlend;
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero", KeepAtEnd = keepAtEnd };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity,
            Number(EffectTrackInterpolation.Step, (0.0, 1f), (0.25, 0.5f), (0.5, 1f), (0.75, 0.25f))));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(1.0, bound));

        Assert.Equal(1f, body.Opacity);
        Assert.Equal(initialBlend, body.BlendModeOverride);
        Assert.False(body.BlendOverride.UseNearestFadedSurface);
        director.Step();
        Assert.Equal(0.5f, body.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Alpha, body.BlendModeOverride);
        Assert.Equal(initialBlend == null, body.BlendOverride.UseNearestFadedSurface);
        director.Step();
        Assert.Equal(1f, body.Opacity);
        Assert.Equal(initialBlend, body.BlendModeOverride);
        Assert.False(body.BlendOverride.UseNearestFadedSurface);
        director.Step();
        Assert.Equal(RiggedMaterialBlendMode.Alpha, body.BlendModeOverride);
        director.Step();

        Assert.Equal(keepAtEnd ? 0.25f : 0.8f, body.Opacity);
        Assert.Equal(keepAtEnd ? RiggedMaterialBlendMode.Alpha : initialBlend, body.BlendModeOverride);
        Assert.Equal(keepAtEnd && initialBlend == null, body.BlendOverride.UseNearestFadedSurface);
    }

    [Fact]
    public void BoundMeshes_AnExplicitLayeringTrackWinsOverTheImplicitFade()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        body.BlendLayering = SkinnedBlendLayering.NearestLayer;
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Step, (0.0, 0.5f))));
        var layering = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
        layering.AddEnumKey(0.0, (int)SkinnedBlendLayering.AllLayers);
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Layering, layering));
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(1.0, bound));

        Assert.Equal(RiggedMaterialBlendMode.Alpha, body.BlendModeOverride);
        Assert.Equal(SkinnedBlendLayering.AllLayers, body.BlendLayering);
        Assert.False(body.BlendOverride.UseNearestFadedSurface);
        director.StopEffect(id);
        Assert.Null(body.BlendModeOverride);
        Assert.Equal(SkinnedBlendLayering.NearestLayer, body.BlendLayering);
    }

    [Fact]
    public void BoundMeshes_VisibleTrack_HidesTheEntity_AndTheEndGivesItBack()
    {
        var fixture = new Fixture();
        fixture.AddActor("Hero");
        Entity hero = fixture.World.Entities.Single(entity => entity.Name == "Hero");
        var visible = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step);
        visible.AddBooleanKey(0.0, true);
        visible.AddBooleanKey(0.5, false);
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, visible));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(1.0, bound));

        Assert.True(hero.IsVisible);
        director.Step();
        director.Step();
        Assert.False(hero.IsVisible);
        director.Step();
        director.Step();
        Assert.True(hero.IsVisible);
    }

    [Fact]
    public void BoundMeshes_TargetByRole_AndComponentNameFilter()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        body.Name = "body";
        var weapon = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(), Name = "weapon" };
        body.AddChildComponent(weapon);
        var bound = new VisualEffectBoundMeshesElement { Target = "$hero", ComponentNameFilter = "weapon" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Step, (0.0, 0.5f))));
        CutsceneDirector director = fixture.Director();
        Entity hero = fixture.World.Entities.Single(entity => entity.Name == "Hero");

        director.PlayEffect(Effect(1.0, bound), null, new Dictionary<string, Entity> { ["hero"] = hero });

        Assert.Equal(0.5f, weapon.Opacity, 4);
        Assert.Equal(1f, body.Opacity, 4);
    }

    [Fact]
    public void BoundMeshes_AnEntityThatDoesNotExist_StartsNothing_AndSaysWhy()
    {
        var fixture = new Fixture();
        var bound = new VisualEffectBoundMeshesElement { Target = "Nobody" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Step, (0.0, 0.5f))));
        CutsceneDirector director = fixture.Director();

        int id = director.PlayEffect(Effect(1.0, bound));

        Assert.Equal(0, id);
        Assert.Contains("Nobody", director.LastEffectFailure);
        Assert.Equal(0, director.EffectCount);
    }

    [Fact]
    public void TheColorTrack_IsRefusedOnBoundMeshes_ThereIsNoColorMultiplierOnASkinnedMesh()
    {
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, Color(new Vector4(1f, 1f, 1f, 1f))));
        VisualEffectAsset effect = new() { DurationSeconds = 1.0 };
        effect.Elements.Add(bound);

        VisualEffectValidationResult result = effect.Validate();

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Message.Contains("color"));
    }

    // ---- Anchors ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StepStartAnchorReadsAtBirthAndFollowsTheLastProducedStep(bool rigid)
    {
        var fixture = new Fixture();
        var actor = AddStepPoseActor(fixture);
        Assert.True(actor.PlayAnimation("Reach", false));
        actor.SeekAnimation(0.5f);
        AssertNear(3.3f, actor.CurrentModelPose.GetTransform(1).Translation.X);

        var producer = StartStepPoseClip(fixture);
        var effects = fixture.World.RuntimeSystems.CreateCutsceneDirector(15);
        var followed = Marker(EffectBonePoseSample.StepStart, true);
        var fixedAtBirth = Marker(EffectBonePoseSample.StepStart, false);
        var delayed = Marker(EffectBonePoseSample.StepStart, false, 2.0 / 15);
        var logical = Marker(EffectBonePoseSample.CurrentLogicalPose, false);
        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.True(effects.PlayEffect(Effect(1, followed, fixedAtBirth, delayed, logical)) > 0, effects.LastEffectFailure);
            var roots = fixture.Elements().Select(element => element.RootComponent!).ToArray();
            AssertNear(0f, roots[0].LocalPosition.X);
            AssertNear(0f, roots[1].LocalPosition.X);
            AssertNear(0.22f, roots[3].LocalPosition.X);
            Assert.Equal(1f / 30f, actor.AnimationTimeSeconds);
            Assert.False(roots[2].Owner.IsEnabled);

            effects.Step(); // The host has not produced the next sample yet.
            AssertNear(0f, roots[0].LocalPosition.X);
            producer.Step();
            actor.LocalPosition = Vector3.UnitY;
            effects.Step();
            AssertNear(new Vector3(0.44f, 1f, 0f), roots[0].LocalPosition);
            AssertNear(Vector3.Zero, roots[1].LocalPosition);
            AssertNear(roots[0].LocalPosition, roots[2].LocalPosition);
            Assert.True(roots[2].Owner.IsEnabled);
            producer.Step();
            effects.Step();
            AssertNear(0.88f, roots[0].LocalPosition.X);
            AssertNear(0.44f, roots[2].LocalPosition.X);
            AssertNear(0.22f, roots[3].LocalPosition.X);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Empty(logger.Warnings);

        VisualEffectMeshElement Marker(EffectBonePoseSample sample, bool follow, double start = 0)
        {
            var element = Mesh(fixture, start, null);
            element.Anchor = new EffectAnchorData
            {
                Target = "Actor", Bone = "Hand", BonePoseSample = sample, Follow = follow, InheritBoneRotation = rigid,
            };
            return element;
        }
    }

    [Theory]
    [InlineData("no-option")]
    [InlineData("continuous")]
    [InlineData("time")]
    [InlineData("seek")]
    [InlineData("resume")]
    [InlineData("replace")]
    [InlineData("layer")]
    [InlineData("root-motion")]
    public void StepStartWithoutAValidSampleUsesLogicalPoseAndWarnsOncePerElementAndInstance(string reason)
    {
        var fixture = new Fixture();
        var actor = AddStepPoseActor(fixture);
        if (reason == "continuous")
        {
            Assert.True(actor.PlayAnimation("Reach", false));
            actor.Update(0.1f);
        }
        else
        {
            StartStepPoseClip(fixture, reason != "no-option");
            switch (reason)
            {
                case "time": actor.CurrentAnimationState.Seek(actor.AnimationTimeSeconds + 0.01f); break;
                case "seek": actor.SeekAnimation(0.1f); break;
                case "resume": actor.ResumeAnimation(); break;
                case "replace": actor.PlayAnimation("Reach"); break;
                case "layer": actor.SetAnimationLayer(0, actor.AnimationClips[0]); break;
                case "root-motion": actor.RootMotionMode = RootMotionMode.Apply; break;
            }
        }

        var follow = Marker("Follow", EffectBonePoseSample.StepStart, rigid: false);
        var rigid = Marker("Rigid", EffectBonePoseSample.StepStart, rigid: true);
        var witness = Marker("Logical witness", EffectBonePoseSample.CurrentLogicalPose, rigid: false);
        var effect = Effect(1, follow, rigid, witness);
        var effects = fixture.Director();
        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.True(effects.PlayEffect(effect) > 0, effects.LastEffectFailure);
            var roots = fixture.Elements().Select(element => element.RootComponent!).ToArray();
            AssertNear(roots[2].LocalPosition, roots[0].LocalPosition);
            AssertNear(roots[2].LocalPosition, roots[1].LocalPosition);
            effects.Step();
            effects.Step();
            Assert.Equal(2, logger.Warnings.Count);
            Assert.True(effects.PlayEffect(effect) > 0, effects.LastEffectFailure);
            effects.Step();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Equal(4, logger.Warnings.Count);
        Assert.All(logger.Warnings, warning => Assert.Contains("Visual effect 'spark'", warning));
        Assert.Equal(2, logger.Warnings.Count(warning => warning.Contains("'Follow'")));
        Assert.Equal(2, logger.Warnings.Count(warning => warning.Contains("'Rigid'")));

        VisualEffectMeshElement Marker(string name, EffectBonePoseSample sample, bool rigid)
        {
            var element = Mesh(fixture, 0, null);
            element.Name = name;
            element.Anchor = new EffectAnchorData
            {
                Target = "Actor", Bone = "Hand", BonePoseSample = sample, InheritBoneRotation = rigid,
            };
            return element;
        }
    }

    [Fact]
    public void CodeStepStartAnchorAppliesOnlyToElementsWithoutAnExplicitAnchor()
    {
        var fixture = new Fixture();
        AddStepPoseActor(fixture);
        StartStepPoseClip(fixture);
        var inherited = Mesh(fixture, 0, null);
        inherited.Anchor = null;
        var explicitAnchor = Mesh(fixture, 0, null);
        explicitAnchor.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand" };
        var effects = fixture.World.RuntimeSystems.CreateCutsceneDirector();
        var fallback = new EffectAnchorData { Target = "Actor", Bone = "Hand", BonePoseSample = EffectBonePoseSample.StepStart };
        Assert.True(effects.PlayEffect(Effect(1, inherited, explicitAnchor), fallback) > 0, effects.LastEffectFailure);
        var elements = fixture.Elements();
        AssertNear(0f, elements[0].RootComponent!.LocalPosition.X);
        AssertNear(0.22f, elements[1].RootComponent!.LocalPosition.X);

        inherited.Name = "Binding";
        var invalid = Effect(1, inherited);
        fallback.Bone = null;
        Assert.Equal(0, effects.PlayEffect(invalid, fallback));
        Assert.Contains("'Binding'", effects.LastEffectFailure);
        Assert.Contains("named bone", effects.LastEffectFailure);
        fallback.Bone = "Hand";
        fallback.Targets.Add("Actor");
        Assert.Equal(0, effects.PlayEffect(invalid, fallback));
        Assert.Contains("single target", effects.LastEffectFailure);
        fallback.Targets.Clear();
        fallback.BonePoseSample = (EffectBonePoseSample)42;
        Assert.Equal(0, effects.PlayEffect(invalid, fallback));
        Assert.Contains("bone_pose_sample", effects.LastEffectFailure);
    }

    [Fact]
    public void ADefaultEffectAnchorDoesNotConsumeTheSampleBeforeACameraShot()
    {
        var fixture = new Fixture();
        var actor = AddStepPoseActor(fixture);
        StartStepPoseClip(fixture);
        var camera = new PerspectiveCameraComponent();
        fixture.World.Entities.Add(new Entity { Name = "Camera", RootComponent = camera });
        var director = fixture.Director();
        var marker = Mesh(fixture, 0, null);
        marker.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand" };

        var state = actor.CurrentAnimationState;
        float time = state.TimeSeconds;
        state.Seek(time + 0.01f); // A sampled-pose lookup now would discard the sample.
        Assert.True(director.PlayEffect(Effect(1, marker)) > 0, director.LastEffectFailure);
        AssertNear(0.22f, Assert.Single(fixture.Elements()).RootComponent!.LocalPosition.X);
        state.Seek(time);

        director.Play(new CutsceneAsset
        {
            Name = "Camera",
            RootAction = new CameraShotCutsceneActionData
            {
                EntityName = "Camera",
                Eye = new CameraShotPointData { Position = new Vector3(0, 0, 5) },
                Focus = new CameraShotPointData { Target = "Actor", Bone = "Hand" },
            },
        });
        director.Step();
        Assert.Equal(Vector3.Zero, camera.KeptTarget);
    }

    [Fact]
    public void StepStartParticleAnchorDoesNotChangeTheLogicalVelocityFrameOnTheSameBone()
    {
        var fixture = new Fixture();
        AddStepPoseActor(fixture, rotateHand: true);
        var producer = StartStepPoseClip(fixture);
        var effects = fixture.World.RuntimeSystems.CreateCutsceneDirector(15);
        var early = Particles(EffectBonePoseSample.StepStart);
        var logical = Particles(EffectBonePoseSample.CurrentLogicalPose);
        Assert.True(effects.PlayEffect(Effect(1, early, logical)) > 0, effects.LastEffectFailure);
        var roots = fixture.Elements().Select(element => (ParticleSystemComponent)element.RootComponent!).ToArray();
        var emitters = roots.Select(root => Assert.Single(root.RuntimeInstance!.Emitters)).ToArray();
        AssertNear(0, roots[0].LocalPosition.X);
        AssertNear(0.22f, roots[1].LocalPosition.X);
        Assert.Equal(emitters[1].WorldInitialVelocityRotation, emitters[0].WorldInitialVelocityRotation);
        Assert.NotEqual(Quaternion.Identity, emitters[0].WorldInitialVelocityRotation);
        Assert.Equal(Quaternion.Identity, emitters[0].WorldEmissionRotation);
        Assert.NotEqual(Quaternion.Identity, emitters[1].WorldEmissionRotation);

        producer.Step();
        effects.Step();
        Particle earlyBirth = LastBirth(emitters[0]);
        Particle logicalBirth = LastBirth(emitters[1]);
        AssertNear(0.22f, logicalBirth.Position.X - earlyBirth.Position.X);
        AssertNear(logicalBirth.Velocity, earlyBirth.Velocity);

        VisualEffectParticlesElement Particles(EffectBonePoseSample sample)
        {
            var emitter = DirectedEmitter();
            emitter.GetOrAddModule<RateModule>().Rate = 15;
            var element = fixture.Particles(emitter);
            element.Anchor = new EffectAnchorData
            {
                Target = "Actor", Bone = "Hand", InheritBoneRotation = true, BonePoseSample = sample,
            };
            element.VelocityFrame = new EffectVelocityFrameData { Target = "Actor", Bone = "Hand" };
            return element;
        }
    }

    private static SkinnedMeshComponent AddStepPoseActor(Fixture fixture, bool rotateHand = false)
    {
        var actor = new SkinnedMeshComponent
        {
            SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(reachX: 6.6f, rotateHand: rotateHand),
        };
        fixture.EnterRoot("Actor", actor);
        return actor;
    }

    private static CutsceneDirector StartStepPoseClip(Fixture fixture, bool sample = true)
    {
        var director = fixture.World.RuntimeSystems.CreateCutsceneDirector(15, sampleClipAnchorPoses: sample);
        director.Play(new CutsceneAsset
        {
            Name = "Reach", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Reach" },
        });
        director.Step();
        return director;
    }

    [Fact]
    public void AFollowedAnchor_MovesWithTheEntity_AReadOnceAnchorStaysWhereItWasRead()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent carrier = fixture.AddActor("Carrier");
        carrier.LocalPosition = new Vector3(1f, 0f, 0f);
        VisualEffectMeshElement followed = Mesh(fixture, 0.0, null);
        followed.Anchor = new EffectAnchorData { Target = "Carrier", Offset = new Vector3(0f, 1f, 0f) };
        VisualEffectMeshElement once = Mesh(fixture, 0.0, null);
        once.Anchor = new EffectAnchorData { Target = "Carrier", Follow = false };
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(2.0, followed, once));
        List<Entity> elements = fixture.Elements();

        carrier.LocalPosition = new Vector3(5f, 0f, 0f);
        director.Step();

        Assert.Equal(new Vector3(5f, 1f, 0f), elements[0].RootComponent!.LocalPosition);
        Assert.Equal(new Vector3(1f, 0f, 0f), elements[1].RootComponent!.LocalPosition);
    }

    [Fact]
    public void AnAnchorOnABone_IsReadWhereTheBoneIs()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(0f, 0f, -4f));
        Assert.True(actor.PlayAnimation("Reach", false));
        actor.Update(1f);
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", Follow = false };
        CutsceneDirector director = fixture.Director();

        director.PlayEffect(Effect(1.0, mesh));

        Vector3 position = Assert.Single(fixture.Elements()).RootComponent!.LocalPosition;
        Assert.Equal(4f, position.X, 3);
        Assert.Equal(-4f, position.Z, 3);
    }

    [Fact]
    public void AnAnchorOnABone_FollowsTheBoneWhenFollowed_AndStaysWhereItWasReadOtherwise()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(0f, 0f, -4f));
        Assert.True(actor.PlayAnimation("Reach", false));
        actor.Update(0.25f);
        VisualEffectMeshElement followed = Mesh(fixture, 0.0, null);
        followed.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", Follow = true };
        VisualEffectMeshElement once = Mesh(fixture, 0.0, null);
        once.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", Follow = false };
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(2.0, followed, once));
        List<Entity> elements = fixture.Elements();

        // The hand is one meter along X at the start, both elements are there.
        Assert.Equal(1f, elements[0].RootComponent!.LocalPosition.X, 3);
        Assert.Equal(1f, elements[1].RootComponent!.LocalPosition.X, 3);

        // The hand moves on to three meters before the next step: the followed element goes with it, the other one stays.
        actor.Update(0.5f);
        director.Step();

        Assert.Equal(3f, elements[0].RootComponent!.LocalPosition.X, 3);
        Assert.Equal(-4f, elements[0].RootComponent!.LocalPosition.Z, 3);
        Assert.Equal(1f, elements[1].RootComponent!.LocalPosition.X, 3);
    }

    [Fact]
    public void AProjectedBoneAnchor_RotatesWorldBirthsWithoutScaleOrBoneVelocity_AndLeavesThemDetached()
    {
        var fixture = new Fixture();
        var actor = fixture.AddActor("Actor", new Vector3(10, 20, 30));
        actor.LocalScale = new Vector3(2, 3, 4);
        var emitter = Emitter(rate: 4f);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Point;
        emitter.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(0, 0, -45);
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(MathF.Sqrt(2));
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(new Vector3(1, 2, 3));
        var element = fixture.Particles(emitter);
        element.Anchor = new EffectAnchorData
        {
            Target = "Actor", Bone = "Hand", InheritBoneRotation = true, GroundHeight = 7,
        };
        var scale = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Step);
        scale.AddVectorKey(0, new Vector3(1, 4, 9));
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, scale));
        var pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        SetHandPose(actor, pose, new Vector3(1, 2, 3), Vector3.UnitZ);
        var director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2, element)) > 0, director.LastEffectFailure);
        var component = Assert.IsType<ParticleSystemComponent>(Assert.Single(fixture.Elements()).RootComponent);
        var runtime = component.RuntimeInstance!.Emitters[0];
        Particle Born() => runtime.Particles[runtime.AliveParticleIndices.ToArray().Single(index => runtime.Particles[index].Age == 0f)];

        var firstPosition = new Vector3(12, 7, 42);
        var firstVelocity = new Vector3(-3, 2, 3);
        int firstIndex = runtime.AliveParticleIndices[0];
        AssertNear(firstPosition, Born().Position);
        AssertNear(firstVelocity, Born().InitialVelocity);
        AssertNear(firstVelocity.Length(), Born().InitialVelocity.Length());

        SetHandPose(actor, pose, new Vector3(2, 3, 4), Vector3.UnitY);
        director.Step();

        var secondPosition = new Vector3(14, 7, 46);
        var secondVelocity = new Vector3(3, 3, -2);
        Assert.Equal(2, runtime.AliveCount);
        AssertNear(secondPosition, Born().Position);
        AssertNear(secondVelocity, Born().InitialVelocity);
        AssertNear(firstVelocity.Length(), Born().InitialVelocity.Length());
        AssertNear(firstPosition + firstVelocity * StepSeconds, runtime.Particles[firstIndex].Position);
        AssertNear(firstVelocity, runtime.Particles[firstIndex].Velocity);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public void SpawnAnchorAndVelocityFrameFollowIndependently(bool followAnchor, bool followFrame, bool elapsed)
    {
        var fixture = new Fixture();
        var actor = fixture.AddActor("Actor");
        var aim = fixture.AddActor("Aim", new Vector3(10, 20, 30));
        aim.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathHelper.PiOver2);
        aim.LocalScale = new Vector3(2, 3, 4);
        var pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        SetHandPose(actor, pose, Vector3.UnitX, Vector3.UnitX);
        var element = fixture.Particles(DirectedEmitter());
        element.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", InheritBoneRotation = true, Follow = followAnchor };
        element.VelocityFrame = new EffectVelocityFrameData { Target = "Aim", Bone = elapsed ? "Root" : null, Follow = followFrame };
        var director = elapsed ? fixture.World.CutsceneDirector : fixture.Director();
        Assert.True(director.PlayEffect(Effect(2, element)) > 0, director.LastEffectFailure);
        var emitter = GetEmitters(fixture)[0];
        if (elapsed)
        {
            director.AdvanceEffects(StepSeconds);
        }

        var initialVelocity = new Vector3(-3, 0, 2);
        Assert.Equal(1, emitter.AliveCount);
        AssertNear(Vector3.UnitX + (elapsed ? initialVelocity * StepSeconds : Vector3.Zero),
            emitter.Particles[emitter.AliveParticleIndices[0]].Position);
        AssertNear(initialVelocity, emitter.Particles[emitter.AliveParticleIndices[0]].InitialVelocity);

        SetHandPose(actor, pose, Vector3.UnitX * 4f, Vector3.UnitZ);
        aim.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
        aim.LocalPosition *= 2;
        if (elapsed)
        {
            director.AdvanceEffects(StepSeconds);
        }
        else
        {
            director.Step();
        }

        Assert.Equal(2, emitter.AliveCount);
        Particle second = emitter.Particles[emitter.AliveParticleIndices[1]];
        var secondPosition = followAnchor ? Vector3.UnitX * 4f : Vector3.UnitX;
        var secondVelocity = followFrame ? new Vector3(0, 2, 3) : initialVelocity;
        AssertNear(secondPosition + (elapsed ? secondVelocity * StepSeconds : Vector3.Zero), second.Position);
        AssertNear(secondVelocity, second.InitialVelocity);
        AssertNear(second.InitialVelocity, second.Velocity);
        Particle first = emitter.Particles[emitter.AliveParticleIndices[0]];
        AssertNear(Vector3.UnitX + initialVelocity * (elapsed ? 2 * StepSeconds : StepSeconds), first.Position);
        AssertNear(initialVelocity, first.Velocity);
    }

    [Fact]
    public void CataloguedSpawnFrameSampleReplaysAllBindingsAndStopsItsSystems()
    {
        const int cadence = 15;
        const string handName = "mixamorig:LeftHand";
        string sample = Path.Combine(TestRepository.FindRoot(), "Projects", "SkinnedAnimationSample");
        JToken entries = JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")))["asset_infos"]!;
        var effect = new VisualEffectAsset();
        var sparks = new ParticleEffectAsset();
        effect.Load(ReadAsset("ParticleSpawnFrames"));
        sparks.Load(ReadAsset("SpawnFrameSpark"));

        var fixture = new Fixture();
        fixture.Add(sparks, sparks.Name, sparks.Id);
        var actorRoot = new TransformComponent();
        Entity actor = fixture.EnterRoot("Actor", actorRoot);
        var rig = new Entity { Name = "Rig", RootComponent = new TransformComponent() };
        var mesh = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(handName) };
        actor.AddChild(rig);
        rig.AddChild(new Entity { Name = "Soldier", RootComponent = mesh });
        var aimRoot = new TransformComponent { LocalPosition = new Vector3(10, 20, 30) };
        Entity aim = fixture.EnterRoot("Aim", aimRoot);
        var roles = new Dictionary<string, Entity> { ["actor"] = actor, ["aim"] = aim };
        var director = fixture.World.RuntimeSystems.CreateCutsceneDirector(cadence);
        var handPosition = new Vector3(1, 1, 0);
        var handTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
        var bodyTurn = Quaternion.CreateFromAxisAngle(Vector3.Up, -MathHelper.PiOver2);
        var pose = mesh.CurrentModelPose.Skeleton.CreateLocalBindPose();
        float[] offsets = [-0.32f, -0.16f, 0.08f, 0.24f, 0.40f];
        var initialVelocity = new Vector3(2, 0, 0);

        Assert.Equal(Play(), Play());

        (Vector3 Position, Vector3 Velocity)[] Play()
        {
            actorRoot.LocalOrientation = Quaternion.Identity;
            aimRoot.LocalOrientation = Quaternion.Identity;
            SetHand(Quaternion.Identity);
            Assert.True(director.PlayEffect(effect, roles: roles) > 0, director.LastEffectFailure);
            var entities = fixture.Elements().Where(entity => !entity.ToBeRemoved).ToArray();
            Assert.Equal(offsets.Length, entities.Length);
            var emitters = entities.Select(entity => entity.GetComponent<ParticleSystemComponent>().RuntimeInstance!.Emitters[0]).ToArray();
            var trace = new List<(Vector3 Position, Vector3 Velocity)>();

            for (int step = 0; step <= 12; step++)
            {
                if (step == 4) SetHand(handTurn);
                if (step == 10)
                {
                    actorRoot.LocalOrientation = bodyTurn;
                    aimRoot.LocalOrientation = handTurn;
                }
                if (step > 0) director.Step();
                if (step is not (0 or 6 or 12)) continue;

                for (int index = 0; index < emitters.Length; index++)
                {
                    var emitter = emitters[index];
                    var live = emitter.AliveParticleIndices.ToArray();
                    Assert.Equal(1 + step / 6, live.Length);
                    Particle newborn = emitter.GetParticle(Assert.Single(live, i => emitter.GetParticle(i).AgeSteps == 0));

                    Vector3 start = handPosition + Vector3.UnitY * offsets[index];
                    Vector3 afterHand = handPosition - Vector3.UnitX * offsets[index];
                    bool followingAnchor = index is 1 or 3 or 4;
                    Vector3 expectedPosition = !followingAnchor || step == 0 ? start
                        : step == 6 ? afterHand : new Vector3(0, afterHand.Y, afterHand.X);
                    Vector3 expectedVelocity = step != 12 || index < 2 ? initialVelocity
                        : index == 4 ? new Vector3(0, 2, 0) : new Vector3(0, 0, 2);
                    AssertNear(expectedPosition, newborn.Position);
                    AssertNear(expectedVelocity, newborn.InitialVelocity);
                    trace.Add((newborn.Position, newborn.InitialVelocity));
                    if (step == 12)
                    {
                        Particle original = emitter.GetParticle(Assert.Single(live, i => emitter.GetParticle(i).AgeSteps == 12));
                        AssertNear(start + initialVelocity * (12f / cadence), original.Position);
                        AssertNear(initialVelocity, original.Velocity);
                    }
                }
            }

            director.StopEffects();
            Assert.Equal(0, director.EffectCount);
            Assert.All(entities, entity => Assert.True(entity.ToBeRemoved));
            return trace.ToArray();
        }

        void SetHand(Quaternion rotation)
        {
            pose.SetTransform(1, new BoneTransform(handPosition, rotation, Vector3.One));
            mesh.CurrentModelPose.UpdateFromLocalPose(pose);
        }

        JObject ReadAsset(string name)
        {
            JToken info = Assert.Single(entries, entry => entry.Value<string>("name") == name);
            string path = ((string)info["file_name"]!).Replace('\\', Path.DirectorySeparatorChar);
            return JObject.Parse(File.ReadAllText(Path.Combine(sample, path)));
        }
    }

    [Fact]
    public void LosingEitherSpawnSourceKeepsItsValueWithoutFreezingTheOther()
    {
        var fixture = new Fixture();
        var actor = fixture.AddActor("Actor");
        var aim = new TransformComponent();
        fixture.EnterRoot("Aim", aim);
        var element = fixture.Particles(DirectedEmitter());
        element.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", InheritBoneRotation = true };
        element.VelocityFrame = new EffectVelocityFrameData { Target = "Aim" };
        var director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(3, element)) > 0, director.LastEffectFailure);
        var emitter = GetEmitters(fixture)[0];
        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        try
        {
            aim.LocalScale = new Vector3(-1, 1, 1);
            actor.LocalPosition = Vector3.UnitX;
            director.Step();
            actor.LocalPosition = Vector3.UnitY;
            director.Step();
            AssertNear(Vector3.UnitY, LastBirth(emitter).Position);
            AssertNear(new Vector3(2, 0, 3), LastBirth(emitter).Velocity);

            actor.LocalScale = Vector3.Zero;
            aim.LocalScale = Vector3.One;
            aim.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathHelper.PiOver2);
            director.Step();
            aim.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
            director.Step();
            AssertNear(Vector3.UnitY, LastBirth(emitter).Position);
            AssertNear(new Vector3(0, 2, 3), LastBirth(emitter).Velocity);

            actor.LocalScale = Vector3.One;
            actor.LocalPosition = Vector3.UnitZ;
            director.Step();
            AssertNear(Vector3.UnitZ, LastBirth(emitter).Position);
            AssertNear(new Vector3(0, 2, 3), LastBirth(emitter).Velocity);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Collection(logger.Warnings,
            warning => Assert.Contains("keeps its last velocity frame", warning),
            warning => Assert.Contains("keeps its last anchor placement", warning));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AVelocityFrameRequiresAValidFirstPlacementEvenWithASimpleAnchor(bool delayed)
    {
        var fixture = new Fixture();
        var anchor = new TransformComponent { LocalPosition = Vector3.UnitX };
        var aim = new TransformComponent { LocalScale = Vector3.Zero };
        fixture.EnterRoot("Anchor", anchor);
        fixture.EnterRoot("Aim", aim);
        var element = fixture.Particles(DirectedEmitter());
        element.StartSeconds = delayed ? StepSeconds : 0;
        element.Anchor = new EffectAnchorData { Target = "Anchor", Follow = false };
        element.VelocityFrame = new EffectVelocityFrameData { Target = "Aim", Follow = false };
        var director = fixture.Director();
        int id = director.PlayEffect(Effect(2, element));
        if (!delayed)
        {
            Assert.True(id <= 0);
            Assert.Contains("velocity_frame", director.LastEffectFailure);
            Assert.True(Assert.Single(fixture.Elements()).ToBeRemoved);
            return;
        }

        Assert.True(id > 0, director.LastEffectFailure);
        var spawned = Assert.Single(fixture.Elements());
        var emitter = GetEmitters(fixture)[0];
        director.Step();
        Assert.False(spawned.IsVisible);
        Assert.False(spawned.IsEnabled);
        Assert.Equal(0, emitter.AliveCount);
        anchor.LocalPosition = Vector3.UnitY;
        aim.LocalScale = Vector3.One;
        aim.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
        director.Step();
        Assert.True(spawned.IsEnabled);
        AssertNear(Vector3.UnitY, LastBirth(emitter).Position);
        AssertNear(new Vector3(0, 2, 3), LastBirth(emitter).Velocity);
    }

    [Theory]
    [InlineData("Unknown", null, ParticleSimulationSpace.World, "Unknown")]
    [InlineData("Aim", "Missing", ParticleSimulationSpace.World, "Missing")]
    [InlineData("Aim", null, ParticleSimulationSpace.Local, "uses Local")]
    public void InvalidVelocityFrameBindingsFailWithElementAndSourceContext(string target, string bone, ParticleSimulationSpace space,
        string diagnostic)
    {
        var fixture = new Fixture();
        fixture.AddActor("Aim");
        var definition = DirectedEmitter();
        definition.SimulationSpace = space;
        var element = fixture.Particles(definition);
        element.Name = "Muzzle";
        element.VelocityFrame = new EffectVelocityFrameData { Target = target, Bone = bone };
        var director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2, element)) <= 0);
        Assert.Contains("Muzzle", director.LastEffectFailure);
        Assert.Contains("velocity_frame", director.LastEffectFailure);
        Assert.Contains(diagnostic, director.LastEffectFailure);
        Assert.Empty(fixture.Elements());
    }

    [Fact]
    public void EventTargetBirthKeepsItsOwnVelocityAndTheEventPosition()
    {
        var fixture = new Fixture();
        var aim = new TransformComponent { LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2) };
        fixture.EnterRoot("Aim", aim);
        var source = DirectedEmitter();
        var target = DirectedEmitter();
        source.EmitterId = Guid.NewGuid();
        target.EmitterId = Guid.NewGuid();
        source.SubEmitters.Add(new ParticleSubEmitterRule(ParticleEventKind.Birth, target.EmitterId, 1));
        var asset = new ParticleEffectAsset();
        asset.Emitters.AddRange([source, target]);
        var element = new VisualEffectParticlesElement
        {
            ParticleAssetId = fixture.Add(asset, "source-and-trail"),
            Anchor = new EffectAnchorData { Position = new Vector3(1, 2, 3) },
            VelocityFrame = new EffectVelocityFrameData { Target = "Aim" },
        };
        var director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2, element)) > 0, director.LastEffectFailure);
        var emitters = GetEmitters(fixture);
        AssertNear(new Vector3(0, 2, 3), LastBirth(emitters[0]).InitialVelocity);
        Particle fromEvent = LastBirth(emitters[1]);
        AssertNear(new Vector3(1, 2, 3), fromEvent.Position);
        AssertNear(new Vector3(2, 0, 3), fromEvent.InitialVelocity);
    }

    [Fact]
    public void AProjectedBoneAnchor_MultipliesTurnsAndAddsInTheSelectedBasisBeforeProjection()
    {
        var fixture = new Fixture();
        var actor = fixture.AddActor("Actor", new Vector3(10, 20, 30));
        SetHandPose(actor, actor.CurrentModelPose.Skeleton.CreateLocalBindPose(), new Vector3(1, 2, 3), Vector3.UnitZ);
        var worldAxes = Mesh(fixture, 0, null);
        var boneAxes = Mesh(fixture, 0, null);
        var effect = Effect(1, worldAxes, boneAxes);
        foreach (var (name, value) in new[] { ("sx", 2f), ("sy", 3f), ("sz", 4f), ("turn", 90f), ("ax", 5f), ("ay", 7f), ("az", 11f) })
        {
            effect.Parameters.Add(new VisualEffectParameter(name, value));
        }

        foreach (var mesh in new[] { worldAxes, boneAxes })
        {
            mesh.Anchor = new EffectAnchorData
            {
                Target = "Actor", Bone = "Hand", Offset = new Vector3(1, 2, 3),
                OffsetInBoneSpace = mesh == boneAxes, GroundHeight = 8, OffsetTurnParameter = "turn",
            };
            mesh.Anchor.OffsetScaleParameters.AddRange(["sx", "sy", "sz"]);
            mesh.Anchor.OffsetAddParameters.AddRange(["ax", "ay", "az"]);
        }

        var director = fixture.Director();
        Assert.True(director.PlayEffect(effect) > 0, director.LastEffectFailure);
        var elements = fixture.Elements();

        // (2,6,12) turns to (12,6,-2), then the addition gives (17,13,9).
        // Joint +Y tilts to world -X: the bone-space result in world axes is (-13,17,9).
        AssertNear(new Vector3(28, 8, 42), elements[0].RootComponent.LocalPosition);
        AssertNear(new Vector3(-2, 8, 42), elements[1].RootComponent.LocalPosition);
        Assert.Equal(Quaternion.Identity, elements[1].RootComponent.LocalOrientation);
    }

    [Fact]
    public void InAZUpWorld_BoneOffsetsStillTurnAboutLocalY_AndGroundProjectionStillSetsWorldY()
    {
        var fixture = new Fixture();
        using var physics = new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new Identity3dZUpSimulationSpacePolicy());
        typeof(World).GetProperty(nameof(World.PhysicsWorld))!.SetValue(fixture.World, physics);
        fixture.AddActor("Actor", new Vector3(2, 3, 4));
        var boneAxes = Mesh(fixture, 0, null);
        var worldAxes = Mesh(fixture, 0, null);
        foreach (var mesh in new[] { boneAxes, worldAxes })
        {
            mesh.Anchor = new EffectAnchorData
            {
                Target = "Actor", Bone = "Hand", Offset = Vector3.UnitX, OffsetTurnParameter = "turn",
                OffsetInBoneSpace = mesh == boneAxes, GroundHeight = 7,
            };
        }

        var effect = Effect(1, boneAxes, worldAxes);
        effect.Parameters.Add(new VisualEffectParameter("turn", 90f));
        var director = fixture.Director();
        Assert.True(director.PlayEffect(effect) > 0, director.LastEffectFailure);
        var elements = fixture.Elements();
        AssertNear(new Vector3(2, 7, 3), elements[0].RootComponent.LocalPosition);
        AssertNear(new Vector3(2, 7, 4), elements[1].RootComponent.LocalPosition);
    }

    [Fact]
    public void AFollowedMesh_ComposesItsOwnRotationAndKeepsTheLastCompletePoseOnLoss()
    {
        var fixture = new Fixture();
        var actor = fixture.AddActor("Actor", new Vector3(10, 20, 30));
        var pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        SetHandPose(actor, pose, new Vector3(1, 2, 3), Vector3.UnitZ);
        var followed = Mesh(fixture, 0, null);
        var frozen = Mesh(fixture, StepSeconds, null);
        foreach (var mesh in new[] { followed, frozen })
        {
            mesh.RotationDegrees = new Vector3(90, 0, 0);
            mesh.Anchor = new EffectAnchorData
            {
                Target = "Actor", Bone = "Hand", InheritBoneRotation = true, Follow = mesh == followed, GroundHeight = 9,
            };
        }

        var director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2, followed, frozen)) > 0, director.LastEffectFailure);
        var elements = fixture.Elements();
        var live = elements[0].RootComponent;
        var once = elements[1].RootComponent;
        AssertNear(new Vector3(11, 9, 33), live.LocalPosition);
        AssertNear(Vector3.UnitY, Vector3.Transform(Vector3.UnitX, live.LocalOrientation));
        AssertNear(Vector3.UnitX, Vector3.Transform(Vector3.UnitZ, live.LocalOrientation));
        Assert.False(elements[1].IsEnabled);

        SetHandPose(actor, pose, new Vector3(2, 3, 4), Vector3.UnitY);
        director.Step();
        AssertNear(new Vector3(12, 9, 34), once.LocalPosition);
        AssertNear(Vector3.UnitY, Vector3.Transform(-Vector3.UnitZ, once.LocalOrientation));

        SetHandPose(actor, pose, new Vector3(3, 4, 5), Vector3.UnitX);
        director.Step();
        AssertNear(new Vector3(13, 9, 35), live.LocalPosition);
        AssertNear(-Vector3.UnitY, Vector3.Transform(Vector3.UnitY, live.LocalOrientation));

        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        try
        {
            actor.Owner.RootComponent = new TransformComponent();
            director.Step();
            director.Step();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        AssertNear(new Vector3(13, 9, 35), live.LocalPosition);
        AssertNear(-Vector3.UnitY, Vector3.Transform(Vector3.UnitY, live.LocalOrientation));
        AssertNear(new Vector3(12, 9, 34), once.LocalPosition);
        AssertNear(Vector3.UnitY, Vector3.Transform(-Vector3.UnitZ, once.LocalOrientation));
        Assert.Contains("'Hand' of entity 'Actor'", Assert.Single(logger.Warnings));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnUnreadableInitialPoseDoesNotEmitAtTheOrigin(bool follow)
    {
        var fixture = new Fixture();
        var actor = fixture.AddActor("Actor");
        actor.LocalScale = new Vector3(0, 1, 1);
        var element = fixture.Particles(Emitter(rate: 4));
        element.StartSeconds = StepSeconds;
        element.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", InheritBoneRotation = true, Follow = follow };
        var director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2, element)) > 0, director.LastEffectFailure);
        var spawned = Assert.Single(fixture.Elements());
        var component = Assert.IsType<ParticleSystemComponent>(spawned.RootComponent);
        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        try
        {
            director.Step();
            director.Step();
            Assert.False(spawned.IsVisible);
            Assert.Equal(0, component.RuntimeInstance!.AliveCount);

            actor.LocalScale = Vector3.One;
            actor.LocalPosition = Vector3.UnitX;
            director.Step();
            Assert.Equal(follow, spawned.IsVisible);
            Assert.Equal(follow ? 1 : 0, component.RuntimeInstance.AliveCount);
            if (follow)
            {
                AssertNear(Vector3.UnitX, spawned.RootComponent.LocalPosition);
            }
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Contains("without a valid placement", Assert.Single(logger.Warnings));
    }

    [Fact]
    public void TheAnchorOfThePlay_IsTheOneOfTheElementsThatHaveNone()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement own = Mesh(fixture, 0.0, null);
        own.Anchor = new EffectAnchorData { Position = new Vector3(9f, 0f, 0f) };
        VisualEffectMeshElement inherited = Mesh(fixture, 0.0, null);
        inherited.Anchor = null;
        CutsceneDirector director = fixture.Director();

        director.PlayEffect(Effect(1.0, own, inherited), new EffectAnchorData { Position = new Vector3(0f, 3f, 0f) });

        List<Entity> elements = fixture.Elements();
        Assert.Equal(new Vector3(9f, 0f, 0f), elements[0].RootComponent!.LocalPosition);
        Assert.Equal(new Vector3(0f, 3f, 0f), elements[1].RootComponent!.LocalPosition);
    }

    [Fact]
    public void AnElementWithoutAnAnchor_AndNoAnchorOnThePlay_FailsToStart_AndLeavesNothingInTheWorld()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement ok = Mesh(fixture, 0.0, null);
        VisualEffectMeshElement lost = Mesh(fixture, 0.0, null);
        lost.Anchor = null;
        CutsceneDirector director = fixture.Director();

        int id = director.PlayEffect(Effect(1.0, ok, lost));

        Assert.Equal(0, id);
        Assert.NotNull(director.LastEffectFailure);
        Assert.All(fixture.Elements(), element => Assert.True(element.ToBeRemoved));
    }

    // ---- Ownership -------------------------------------------------------------------------------------------

    [Fact]
    public void ThePublicMethod_AdvancesOnADirectorThatPlaysNothing_AndSurvivesANewPlayAndTheEndOfThePlay()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Mesh(fixture, 0.0, null, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (10.0, 1f)))));
        Entity element = Assert.Single(fixture.Elements());

        director.Step();
        director.Step();
        Assert.Equal(0.05f, Draw(element).Opacity, 4);

        director.Play(new CutsceneAsset { Name = "one", RootAction = new WaitCutsceneActionData { Seconds = 100f } });
        director.Step();
        Assert.Equal(0.075f, Draw(element).Opacity, 4);
        director.Play(new CutsceneAsset { Name = "two", RootAction = new WaitCutsceneActionData { Seconds = StepSeconds } });
        for (int step = 0; step < 3; step++)
        {
            director.Step();
        }

        Assert.False(director.IsPlaying);
        Assert.True(director.IsEffectPlaying(id));
        Assert.Equal(0.15f, Draw(element).Opacity, 4);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StopEffect_EndsTheEffectNow_AndRestoresTheBoundMeshesUnlessKeepAtEnd(bool keepAtEnd)
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null, Number(EffectTrackInterpolation.Step, (0.0, 1f)));
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero", KeepAtEnd = keepAtEnd };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Step, (0.0, 0.25f))));
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, mesh, bound));
        Entity element = Assert.Single(fixture.Elements());
        Assert.Equal(0.25f, body.Opacity, 4);

        director.StopEffect(id);

        Assert.False(director.IsEffectPlaying(id));
        Assert.True(element.ToBeRemoved);
        Assert.Equal(keepAtEnd ? 0.25f : 1f, body.Opacity, 4);
        director.StopEffect(id);
    }

    [Fact]
    public void AnEffectOfThePlay_EndsWithThePlay_AndStopEffectsEndsEveryEffect()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Step, (0.0, 0.25f))));
        Guid effectId = fixture.Add(Effect(20.0, bound), "owned");
        CutsceneDirector director = fixture.Director();
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayEffectCutsceneActionData { EffectAssetId = effectId, Wait = false });
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 100f });
        director.Play(new CutsceneAsset { Name = "owner", RootAction = sequence });
        int independent = director.PlayEffect(Effect(20.0, Mesh(fixture, 0.0, null)));

        director.Step();
        Assert.Equal(2, director.EffectCount);
        Assert.Equal(0.25f, body.Opacity, 4);

        director.Stop();

        Assert.Equal(1, director.EffectCount);
        Assert.True(director.IsEffectPlaying(independent));
        Assert.Equal(1f, body.Opacity, 4);

        director.StopEffects();
        Assert.Equal(0, director.EffectCount);
    }

    [Fact]
    public void TheWaitOfTheAction_EndsOnTheStepOfAWaitOfTheSameDuration()
    {
        int withEffect = StepOfTheEvent(wait: false);
        int withWait = StepOfTheEvent(wait: true);

        Assert.Equal(withWait, withEffect);
        Assert.True(withEffect > 0);
    }

    private static int StepOfTheEvent(bool wait)
    {
        var fixture = new Fixture();
        Guid effectId = fixture.Add(Effect(1.0, Mesh(fixture, 0.0, null)), "timed");
        CutsceneDirector director = fixture.Director();
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(wait
            ? new WaitCutsceneActionData { Seconds = 1f }
            : new PlayEffectCutsceneActionData { EffectAssetId = effectId, Offset = Vector3.One });
        sequence.Actions.Add(new EventCutsceneActionData { Name = "done" });
        int current = 0;
        int raisedAt = -1;
        director.EventRaised += (in CutsceneEventNotification _) => raisedAt = current;
        director.Play(new CutsceneAsset { Name = "timed", RootAction = sequence });

        for (current = 1; current < 20 && raisedAt < 0; current++)
        {
            director.Step();
        }

        return raisedAt;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEffectThatCannotStart_FailsTheActionAndThePlay(bool missingChild)
    {
        var fixture = new Fixture();
        Guid effectId = Guid.NewGuid();
        if (missingChild)
        {
            fixture.EnterRoot("Hero", new StaticModelComponent());
            VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
            mesh.Anchor = new EffectAnchorData { Target = "Hero", ChildPath = "Missing" };
            effectId = fixture.Add(Effect(1.0, mesh), "missing-child");
        }

        CutsceneDirector director = fixture.Director();
        director.Play(new CutsceneAsset { Name = "broken", RootAction = new PlayEffectCutsceneActionData { EffectAssetId = effectId } });
        CutsceneRuntimeState? ended = null;
        director.Ended += (_, args) => ended = args.State;

        director.Step();
        director.Step();

        Assert.Equal(CutsceneRuntimeState.Failed, ended);
        Assert.Empty(fixture.Elements());
    }

    [Fact]
    public void AScriptThatPlaysAnEffect_FromTheUpdateOfTheEntities_DoesNotBreakTheLoopOfTheWorld()
    {
        var fixture = new Fixture();
        VisualEffectAsset effect = Effect(1.0, Mesh(fixture, 0.0, null, Number(EffectTrackInterpolation.Step, (0.0, 0.5f))));
        CutsceneDirector director = fixture.Director();
        var caller = new Entity { Name = "Caller" };
        var script = new PlayingComponent(director, effect);
        caller.AddComponent(script);
        EditorWorldEditingService.AddEntityReference(fixture.World, new EntityReference { AssetId = Guid.Empty, Entity = caller });
        var other = new Entity { Name = "Other" };
        EditorWorldEditingService.AddEntityReference(fixture.World, new EntityReference { AssetId = Guid.Empty, Entity = other });

        fixture.World.Update(StepSeconds);

        // The entity of the element entered during the loop, at once and active; the loop went on to the entities after the caller.
        Assert.Equal(1, script.Calls);
        Entity element = Assert.Single(fixture.Elements());
        Assert.True(element.IsEnabled);
        Assert.Equal(0.5f, Draw(element).Opacity, 4);
        Assert.Equal(1, director.EffectCount);
    }

    private sealed class PlayingComponent : EntityComponent
    {
        private readonly CutsceneDirector _director;
        private readonly VisualEffectAsset _effect;

        public PlayingComponent(CutsceneDirector director, VisualEffectAsset effect)
        {
            _director = director;
            _effect = effect;
        }

        public int Calls { get; private set; }

        public override void Update(float elapsedTime)
        {
            if (Calls++ == 0)
            {
                _director.PlayEffect(_effect);
            }
        }

        public override EntityComponent Clone() => throw new NotSupportedException();
    }

    // ---- Particles -------------------------------------------------------------------------------------------

    [Fact]
    public void Particles_AreSteppedOncePerStep_BornAtEachStep_AndGoneWithTheElement()
    {
        var fixture = new Fixture();
        VisualEffectParticlesElement particles = fixture.Particles(Emitter(rate: 4f));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(1.0, particles));
        Entity element = Assert.Single(fixture.Elements());
        var component = (ParticleSystemComponent)element.RootComponent!;

        Assert.True(component.OwnerDriven);
        Assert.Equal(1, component.RuntimeInstance!.AliveCount);
        for (int step = 1; step < 4; step++)
        {
            director.Step();
            Assert.Equal(step + 1, component.RuntimeInstance.AliveCount);
        }

        director.Step();
        Assert.True(element.ToBeRemoved);
    }

    [Fact]
    public void Particles_AreGoneAfterTheirLifetimeInSteps()
    {
        var fixture = new Fixture();
        ParticleEmitterDefinition emitter = Emitter(rate: 4f);
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(0.5f, 0.5f);
        VisualEffectParticlesElement particles = fixture.Particles(emitter);
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(2.0, particles));
        var component = (ParticleSystemComponent)Assert.Single(fixture.Elements()).RootComponent!;

        var alive = new List<int> { component.RuntimeInstance!.AliveCount };
        for (int step = 1; step < 6; step++)
        {
            director.Step();
            alive.Add(component.RuntimeInstance.AliveCount);
        }

        // One birth per step, a life of two steps: the count stops growing at two.
        Assert.Equal([1, 2, 2, 2, 2, 2], alive);
    }

    [Fact]
    public void Particles_TheFlipbookFrame_IsExactAtEachStep()
    {
        var fixture = new Fixture();
        ParticleEmitterDefinition emitter = Emitter(rate: 0f);
        emitter.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 0f, CountMin = 1, CountMax = 1 });
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(2f, 2f);
        emitter.GetOrAddModule<FlipbookModule>().Columns = 5;
        emitter.GetOrAddModule<FlipbookModule>().Rows = 1;
        emitter.GetOrAddModule<FlipbookModule>().FrameCount = 5;

        // Two frames per second on a clock of four steps per second: a frame lasts two steps.
        emitter.GetOrAddModule<FlipbookModule>().FramesPerSecond = 2f;
        VisualEffectParticlesElement particles = fixture.Particles(emitter);
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(3.0, particles));
        var component = (ParticleSystemComponent)Assert.Single(fixture.Elements()).RootComponent!;
        ParticleEmitterRuntime runtime = component.RuntimeInstance!.Emitters[0];

        var frames = new List<int>();
        for (int step = 0; step < 7; step++)
        {
            if (step > 0)
            {
                director.Step();
            }

            Assert.Equal(1, runtime.AliveCount);
            frames.Add(runtime.Particles[runtime.AliveParticleIndices[0]].FlipbookFrame);
        }

        Assert.Equal([0, 0, 1, 1, 2, 2, 3], frames);
    }

    [Fact]
    public void Particles_TheSeedOfThePlay_GivesTheSameSparksForTheSameSeed()
    {
        var first = SparkPositions(seed: 7f);
        var again = SparkPositions(seed: 7f);
        var other = SparkPositions(seed: 8f);

        Assert.Equal(first, again);
        Assert.NotEqual(first, other);
    }

    private static List<Vector3> SparkPositions(float seed)
    {
        var fixture = new Fixture();
        VisualEffectParticlesElement particles = fixture.Particles(Emitter(rate: 12f));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(1.0, particles), null, null, new Dictionary<string, float> { ["seed"] = seed });
        director.Step();
        director.Step();

        var component = (ParticleSystemComponent)Assert.Single(fixture.Elements()).RootComponent!;
        var packets = new List<ParticleRenderPacket>();
        ParticleRenderPacketExtractor.Extract(component.RuntimeInstance!, Vector3.Zero, Microsoft.Xna.Framework.Color.White, packets);
        Assert.NotEmpty(packets);
        return packets.Select(packet => packet.Position).ToList();
    }

    [Fact]
    public void Particles_ANonLoopingEmitter_KeepsItsDefinition_AndTheCameraOffsetComesFromAParameter()
    {
        var fixture = new Fixture();
        ParticleEmitterDefinition emitter = Emitter(rate: 4f);
        emitter.Looping = false;
        VisualEffectParticlesElement particles = fixture.Particles(emitter);
        particles.CameraOffsetParameter = "camera";
        VisualEffectAsset effect = Effect(1.0, particles);
        effect.Parameters.Add(new VisualEffectParameter("camera", 3f));
        CutsceneDirector director = fixture.Director();

        director.PlayEffect(effect);

        var component = (ParticleSystemComponent)Assert.Single(fixture.Elements()).RootComponent!;
        Assert.False(component.RuntimeInstance!.Emitters[0].Looping);
        Assert.Equal(3f, component.RuntimeInstance.CameraOffsetOverride);
    }

    // ---- Particle parameters (ADR-0657) ----------------------------------------------------------------------

    [Fact]
    public void Particles_ParametersOfTheElement_ReachTheComponent()
    {
        var fixture = new Fixture();
        var asset = new ParticleEffectAsset();
        asset.Emitters.Add(Emitter(rate: 4f));
        asset.Parameters.Add(new ParticleParameter { Name = "density" });
        asset.Parameters.Add(new ParticleParameter { Name = "push", Type = ParticleParameterType.Vector, DefaultVector = new Vector3(1f, 2f, 3f) });
        asset.Parameters.Add(new ParticleParameter { Name = "tint", Type = ParticleParameterType.Color });
        var particles = new VisualEffectParticlesElement
        {
            ParticleAssetId = fixture.Add(asset, "sparks"),
            Anchor = new EffectAnchorData { Position = Vector3.Zero },
        };
        particles.Parameters["density"] = new VisualEffectParticleParameter { Parameter = "power" };
        particles.Parameters["push"] = new VisualEffectParticleParameter { Parameters = ["wind", "", "wind"] };
        particles.Parameters["tint"] = new VisualEffectParticleParameter { Value = [1f, 0f, 0f, 1f] };
        VisualEffectAsset effect = Effect(1.0, particles);
        effect.Parameters.Add(new VisualEffectParameter("power", 2f));
        effect.Parameters.Add(new VisualEffectParameter("wind", 5f));

        fixture.Director().PlayEffect(effect);

        var component = (ParticleSystemComponent)Assert.Single(fixture.Elements()).RootComponent!;
        Assert.True(component.TryGetParameter("density", out float density));
        Assert.Equal(2f, density);
        Assert.True(component.TryGetParameter("push", out Vector3 push));
        Assert.Equal(new Vector3(5f, 2f, 5f), push);
        Assert.True(component.TryGetParameter("tint", out Microsoft.Xna.Framework.Color tint));
        Assert.Equal(Microsoft.Xna.Framework.Color.Red, tint);
    }

    [Theory]
    [InlineData("nobody", 1)]
    [InlineData("density", 3)]
    public void Particles_AParameterThatDoesNotFit_KeepsTheEffectFromStarting(string name, int length)
    {
        var fixture = new Fixture();
        VisualEffectParticlesElement particles = fixture.Particles(Emitter(rate: 4f));
        particles.Parameters[name] = new VisualEffectParticleParameter { Value = new float[length] };
        VisualEffectAsset effect = Effect(1.0, particles);

        fixture.Director().PlayEffect(effect);

        Assert.Empty(fixture.Elements());
    }

    // ---- Allocation ------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(true, true)]
    [InlineData(true, true, true)]
    public void AdvancingTheEffects_AllocatesNothing(bool childTarget, bool rigidBone = false, bool velocityFrame = false)
    {
        var fixture = new Fixture();
        var body = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() };
        string childPath = childTarget ? "Child" : null;
        if (childTarget)
        {
            fixture.EnterRoot("Hero", new StaticModelComponent()).AddChild(new Entity { Name = childPath, RootComponent = body });
        }
        else
        {
            fixture.EnterRoot("Hero", body);
        }

        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (100.0, 1f)));
        mesh.Anchor = new EffectAnchorData
        {
            Target = "Hero", ChildPath = childPath, Bone = rigidBone ? "Hand" : null,
            InheritBoneRotation = rigidBone, OffsetInBoneSpace = rigidBone, GroundHeight = rigidBone ? 3f : null,
        };
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, Number(EffectTrackInterpolation.Linear, (0.0, 1f), (100.0, 2f))));
        var definition = Emitter(rate: 4f);
        VisualEffectParticlesElement particles = fixture.Particles(definition);
        if (rigidBone)
        {
            particles.Anchor = mesh.Anchor;
        }
        if (velocityFrame)
        {
            particles.VelocityFrame = new EffectVelocityFrameData { Target = "Hero", ChildPath = childPath };
            definition.SimulationSpace = ParticleSimulationSpace.World;
        }
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero", ChildPath = childPath };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (100.0, 1f))));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(100.0, mesh, particles, bound)) > 0, director.LastEffectFailure);
        for (int step = 0; step < 4; step++)
        {
            director.AdvanceEffects(StepSeconds);
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 8; step++)
        {
            director.AdvanceEffects(StepSeconds);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.True(body.BaseTintAmount > 0f);
    }

    // ---- Helpers ---------------------------------------------------------------------------------------------

    private static StaticModelEffectDraw Draw(Entity element) => ((StaticModelComponent)element.RootComponent!).EffectDraw!;

    private static ParticleEmitterRuntime[] GetEmitters(Fixture fixture)
        => Assert.IsType<ParticleSystemComponent>(Assert.Single(fixture.Elements()).RootComponent).RuntimeInstance!.Emitters;

    private static Particle LastBirth(ParticleEmitterRuntime emitter) => emitter.Particles[emitter.AliveParticleIndices[^1]];

    private static ParticleEmitterDefinition DirectedEmitter()
    {
        var emitter = Emitter(Rate);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Point;
        emitter.GetOrAddModule<ShapeModule>().RotationDegrees = new Vector3(0, 0, -90);
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(2);
        emitter.GetOrAddModule<AddVelocityModule>().Velocity = Vector3Range.Constant(Vector3.UnitZ * 3);
        return emitter;
    }

    private static EffectTrack Number(EffectTrackInterpolation interpolation, params (double Time, float Value)[] keys)
    {
        var track = new EffectTrack(EffectTrackKind.Number, interpolation);
        foreach ((double time, float value) in keys)
        {
            track.AddNumberKey(time, value);
        }

        return track;
    }

    private static EffectTrack Color(Vector4 value)
    {
        var track = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Step);
        track.AddKey(0.0, value);
        return track;
    }

    private static void SetHandPose(SkinnedMeshComponent actor, SkeletonPoseLocal pose, Vector3 position, Vector3 axis)
    {
        pose.SetTransform(1, new BoneTransform(position, Quaternion.CreateFromAxisAngle(axis, MathHelper.PiOver2), new Vector3(4, 2, 3)));
        actor.CurrentModelPose.UpdateFromLocalPose(pose);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) <= 1e-4f, $"Expected {expected}, got {actual}.");

    private static void AssertNear(float expected, float actual)
        => Assert.InRange(actual, expected - 1e-4f, expected + 1e-4f);

    private sealed class AnchorWarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg)
        {
            if (msg.StartsWith("Visual effect 'spark'", StringComparison.Ordinal))
            {
                Warnings.Add(msg);
            }
        }
        public void WriteError(string msg) { }
    }

    private static VisualEffectAsset Effect(double duration, params VisualEffectElement[] elements)
    {
        var effect = new VisualEffectAsset { Name = "spark", DurationSeconds = duration };
        effect.Elements.AddRange(elements);
        return effect;
    }

    private static VisualEffectMeshElement Mesh(Fixture fixture, double start, double? end, EffectTrack opacity = null)
    {
        var mesh = new VisualEffectMeshElement
        {
            StartSeconds = start,
            EndSeconds = end,
            ModelAssetId = fixture.ModelId,
            Anchor = new EffectAnchorData { Position = Vector3.Zero },
        };
        if (opacity != null)
        {
            mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacity));
        }

        return mesh;
    }

    private static ParticleEmitterDefinition Emitter(float rate)
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Duration = 10f, MaxParticles = 256 };
        emitter.GetOrAddModule<RateModule>().Rate = rate;
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Sphere;
        emitter.GetOrAddModule<ShapeModule>().Radius = 1f;
        emitter.FindModule<ParticleModule>().Lifetime = new FloatRange(50f, 50f);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
        emitter.FindModule<ParticleModule>().Size = Vector2Range.Constant(Vector2.One);
        emitter.FindModule<ParticleModule>().StartColor = ColorGradient.Constant(Microsoft.Xna.Framework.Color.White);
        return emitter;
    }

    /// <summary>A world whose game serves the assets by id, with the model that the mesh elements use.</summary>
    private sealed class Fixture
    {
        private readonly Dictionary<Guid, AssetInfo> _infos = new();
        private readonly Dictionary<Type, Dictionary<string, object>> _assets = new();

        public Fixture()
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
            Manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => _infos.GetValueOrDefault(id)),
            };
            typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.AssetContentManager)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(game, Manager);
            World = new World();
            typeof(World).GetField($"<{nameof(World.Game)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(World, game);

            ModelId = Add(new StaticModel(), "model");
        }

        public World World { get; }

        public AssetContentManager Manager { get; }

        public Guid ModelId { get; }

        public CutsceneDirector Director() => World.RuntimeSystems.CreateCutsceneDirector(Rate);

        public Guid Add<T>(T asset, string name, Guid? assetId = null)
            where T : class
        {
            Guid id = assetId ?? Guid.NewGuid();
            string fileName = $"{name}-{id:N}.asset";
            _infos[id] = new AssetInfo(id) { Name = name, FileName = fileName };
            if (!_assets.TryGetValue(typeof(T), out Dictionary<string, object> map))
            {
                map = new Dictionary<string, object>();
                _assets[typeof(T)] = map;
                Manager.RegisterAssetLoader(typeof(T), new MapLoader(map));
            }

            map[fileName] = asset;
            return id;
        }

        public VisualEffectParticlesElement Particles(ParticleEmitterDefinition emitter)
        {
            var asset = new ParticleEffectAsset();
            asset.Emitters.Add(emitter);
            return new VisualEffectParticlesElement
            {
                ParticleAssetId = Add(asset, "sparks"),
                Anchor = new EffectAnchorData { Position = Vector3.Zero },
            };
        }

        public SkinnedMeshComponent AddActor(string name, Vector3? position = null)
        {
            SkinnedMeshComponent mesh = PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(World, name, position ?? Vector3.Zero);
            return mesh;
        }

        public Entity EnterRoot(string name, SceneComponent root)
        {
            var entity = new Entity { Name = name, RootComponent = root };
            World.AddRuntimeEntityImmediate(entity);
            return entity;
        }

        /// <summary>The entities of the elements of the effects, in the order they entered the world.</summary>
        public List<Entity> Elements()
            => World.Entities.Where(entity => entity.Name != null && entity.Name.StartsWith("Effect '", StringComparison.Ordinal)).ToList();
    }

    private sealed class MapLoader : IAssetLoader
    {
        private readonly Dictionary<string, object> _map;

        public MapLoader(Dictionary<string, object> map) => _map = map;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _map[Path.GetFileName(fileName)];

        public bool IsFileSupported(string fileName) => true;
    }
}
