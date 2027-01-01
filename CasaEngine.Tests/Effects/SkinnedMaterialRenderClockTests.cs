using System.Globalization;
using System.Reflection;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Effects.SkinnedMaterialRenderClockBaselineTests;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockBaselineTests;

namespace CasaEngine.Tests.Effects;

/// <summary>
/// ADR-0378 (D12): the material values and the visibility a writer poses on a skinned body drawn on a render clock are drawn
/// with its pose, one step late, whoever writes them; the logic and the notifications do not change. The body is the one of
/// <see cref="SkinnedMaterialRenderClockBaselineTests"/>, with its child entity, on a clock the game advances.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SkinnedMaterialRenderClockTests
{
    private static readonly FieldInfo RenderPose = typeof(SkinnedMeshComponent).GetField("_renderPose", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [Fact]
    public void ValuesPosedAtAStep_AreDrawnFromTheNextCommit_WithThePoseOfThatStep()
    {
        var scene = new ClockedBody();
        scene.Play(MaterialOnly(scene.Scene.BoundEffect()));
        var logic = new List<string> { Describe(scene.InitialValues) };
        var joints = new List<Matrix> { scene.LogicJoint() };
        for (int step = 0; step <= 8; step++)
        {
            if (step > 0)
            {
                scene.Step(step);
            }
            else
            {
                scene.Commit();
            }

            logic.Add(Describe(scene.Scene.Body.LogicMaterialValues));
            joints.Add(scene.LogicJoint());

            // Alpha 0: the step before, its values with its pose.
            Assert.Equal(logic[step], scene.DrawBody());
            Assert.Equal(Bits(joints[step].Translation), Bits(scene.DrawnJoint().Translation));
            scene.HalfStep();
            Assert.Equal(logic[step], scene.DrawBody());
            scene.HalfStep();
            Assert.Equal(logic[step + 1], scene.DrawBody());
        }

        Assert.NotEqual(logic[1], logic[5]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AValueWrittenAfterTheCommit_IsDrawnWithThePoseOfItsCapture(bool synchronous)
    {
        var scene = new ClockedBody(synchronous);
        scene.Clock.Advance(StepSeconds);
        scene.Clock.Commit();
        // The update of the frame writes after the commit: a deferred capture takes it with the pose, a synchronous one does not.
        scene.Scene.Body.Opacity = 0.3f;
        scene.Clock.Advance(StepSeconds);
        Assert.Equal(synchronous ? 1f : 0.3f, scene.DrawBodyValues().Opacity);
        scene.Clock.Commit();
        scene.Clock.Advance(StepSeconds);
        Assert.Equal(0.3f, scene.DrawBodyValues().Opacity);
    }

    [Theory]
    [InlineData(false, 0f)]
    [InlineData(true, 0f)]
    [InlineData(false, 2f)]
    [InlineData(true, 2f)]
    public void AFadeOfACutscene_OnABodyWithoutAClock_IsDrawnWithItsSteps(bool synchronous, float steps)
    {
        // ADR-0463: the fade attaches the opacity and the blending alone, the values before it being those of the step before.
        var scene = new ClockedBody(synchronous);
        scene.Scene.Body.DetachRenderInterpolation();
        scene.DrawBodyValues(renderPose: false);
        scene.Director.RenderInterpolationClock = scene.Clock;
        var fade = new ParallelCutsceneActionData();
        fade.Actions.Add(new FadeEntityCutsceneActionData { EntityName = "Body", Opacity = 0.5f, Seconds = steps / Rate, Blend = RiggedMaterialBlendMode.Additive });
        fade.Actions.Add(new WaitCutsceneActionData { Seconds = 6f / Rate });
        scene.Director.Play(new CutsceneAsset { Name = "fade", RootAction = fade });

        float logic = 1f;
        for (int step = 0; step < 5; step++)
        {
            float before = logic;
            scene.Step(step + 1);
            logic = scene.Scene.Body.Opacity;
            Assert.Equal(step >= steps ? 0.5f : 1f - (0.25f * step), logic);

            SkinnedMaterialValues drawn = scene.DrawBodyValues(renderPose: false);
            Assert.Equal(before, drawn.Opacity);
            Assert.Equal(step == 0 ? null : RiggedMaterialBlendMode.Additive, drawn.BlendModeOverride);
            scene.HalfStep();

            // What the game moves, animates or tints between two steps is drawn at once.
            scene.Scene.Body.LocalPosition += new Vector3(0.5f, 0.25f, 0f);
            scene.Scene.Body.Update((float)StepSeconds / 2f);
            scene.Scene.Body.TintAmount = 0.1f * step;
            Matrix place = scene.Scene.Body.WorldMatrixWithScale;
            Assert.Equal(before, scene.DrawBodyValues(renderPose: false).Opacity);
            Assert.Equal(scene.Scene.Body.TintAmount, scene.DrawBodyValues(renderPose: false).TintAmount);
            Assert.Equal(place, scene.DrawnPlace());
            Assert.Equal(scene.LogicJoint(), scene.DrawnJoint());
            Assert.Null(scene.Scene.Body.RenderInterpolationClock);
            scene.HalfStep();
            Assert.Equal(logic, scene.DrawBodyValues(renderPose: false).Opacity);
        }

        // The steps stop with the play: what the game writes then is drawn.
        scene.Scene.Body.Opacity = 0.8f;
        Assert.Equal(0.8f, scene.DrawBodyValues(renderPose: false).Opacity);

        int attached = scene.Clock.AttachedCount;
        for (int step = 5; step < 9; step++)
        {
            scene.Step(step + 1);
        }

        Assert.Equal(attached - 1, scene.Clock.AttachedCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APlacementThatCutsTheBody_CutsItsFadeToo(bool synchronous)
    {
        // ADR-0379, ADR-0382: the body changes its clip and its place in one step, so that step is drawn whole from its start.
        var scene = new ClockedBody(synchronous);
        scene.Scene.Body.DetachRenderInterpolation();
        scene.Director.RenderInterpolationClock = scene.Clock;
        var play = new ParallelCutsceneActionData();
        play.Actions.Add(new FadeEntityCutsceneActionData { EntityName = "Body", Opacity = 0f, Seconds = 8f / Rate });
        play.Actions.Add(new MoveByCutsceneActionData { EntityName = "Body", Seconds = 2f / Rate, Offset = Vector3.UnitX });
        var at = new AtCutsceneActionData { Seconds = 4f / Rate };
        at.Actions.Add(new MoveByCutsceneActionData { EntityName = "Body", Offset = Vector3.UnitX * 10f });
        play.Actions.Add(at);
        scene.Director.Play(new CutsceneAsset { Name = "cut", RootAction = play });

        for (int step = 0; step < 7; step++)
        {
            if (step == 4)
            {
                scene.Scene.Body.PlayAnimation(0);
            }

            float before = scene.Scene.Body.Opacity;
            scene.StepWithoutMoving();
            Assert.Equal(step == 4 ? scene.Scene.Body.Opacity : before, scene.DrawBodyValues().Opacity);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGestureDuringAFade_AttachesTheBody_AndTheFadeKeepsItsSteps(bool synchronous)
    {
        var scene = new ClockedBody(synchronous);
        scene.Scene.Body.DetachRenderInterpolation();
        scene.Director.RenderInterpolationClock = scene.Clock;
        var play = new ParallelCutsceneActionData();
        play.Actions.Add(new FadeEntityCutsceneActionData { EntityName = "Body", Opacity = 0f, Seconds = 8f / Rate });
        var at = new AtCutsceneActionData { Seconds = 3f / Rate };
        at.Actions.Add(new MoveByCutsceneActionData { EntityName = "Body", Seconds = 2f / Rate, Offset = Vector3.UnitX });
        play.Actions.Add(at);
        scene.Director.Play(new CutsceneAsset { Name = "fade", RootAction = play });

        for (int step = 0; step < 8; step++)
        {
            float before = scene.Scene.Body.Opacity;
            scene.StepWithoutMoving();
            Assert.Equal(step >= 3, scene.Scene.Body.RenderInterpolationClock != null);
            Assert.Equal(before, scene.DrawBodyValues(renderPose: step >= 3).Opacity);
            scene.HalfStep();
            Assert.Equal(before, scene.DrawBodyValues(renderPose: step >= 3).Opacity);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AHeldImage_IsDrawnWithItsStep_WithAFade_AndThenResumed(bool synchronous, bool bodyWithoutAClock)
    {
        // ADR-0610: with the render pose of the body, or on its own when only the director is on a clock.
        var scene = new ClockedBody(synchronous);
        scene.AddEyes();
        if (bodyWithoutAClock)
        {
            scene.Scene.Body.DetachRenderInterpolation();
            scene.DrawImage();
        }

        scene.Director.RenderInterpolationClock = scene.Clock;
        var play = new ParallelCutsceneActionData();
        play.Actions.Add(At(2, Eyes("closed"), new FadeEntityCutsceneActionData { EntityName = "Body", Opacity = 0.5f, Blend = RiggedMaterialBlendMode.Additive }));
        play.Actions.Add(At(4, Eyes(null)));
        play.Actions.Add(new WaitCutsceneActionData { Seconds = 6f / Rate });
        scene.Director.Play(new CutsceneAsset { Name = "eyes", RootAction = play });

        var logic = new List<int> { scene.LogicImage() };
        for (int step = 0; step < 6; step++)
        {
            int before = scene.LogicImage();
            float opacityBefore = scene.Scene.Body.Opacity;
            scene.StepWithoutMoving();
            logic.Add(scene.LogicImage());

            Assert.Equal(before, scene.DrawImage());
            Assert.Equal(opacityBefore, scene.DrawBodyValues(renderPose: !bodyWithoutAClock).Opacity);
            Assert.Equal(before, scene.DrawImage(shadow: true));
            scene.HalfStep();
            Assert.Equal(before, scene.DrawImage());
            scene.HalfStep();
            Assert.Equal(logic[^1], scene.DrawImage());
        }

        Assert.Contains(4, logic);
        Assert.Equal(0, logic[^1]);

        // Once the play is over the logic is drawn, and what only the director attached leaves its clock.
        for (int step = 0; step < 4; step++)
        {
            scene.StepWithoutMoving();
        }

        scene.Scene.Body.ShowTextureFlipbookImage(0, "wide");
        Assert.Equal(bodyWithoutAClock ? 8 : 0, scene.DrawImage());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGestureAfterAHeldImage_AttachesTheBody_AndTheImageKeepsItsSteps(bool synchronous)
    {
        var scene = new ClockedBody(synchronous);
        scene.AddEyes();
        scene.Scene.Body.DetachRenderInterpolation();
        scene.Director.RenderInterpolationClock = scene.Clock;
        var play = new ParallelCutsceneActionData();
        play.Actions.Add(At(2, Eyes("closed")));
        play.Actions.Add(At(3, new MoveByCutsceneActionData { EntityName = "Body", Seconds = 2f / Rate, Offset = Vector3.UnitX }));
        play.Actions.Add(At(4, Eyes("wide")));
        play.Actions.Add(new WaitCutsceneActionData { Seconds = 6f / Rate });
        scene.Director.Play(new CutsceneAsset { Name = "eyes", RootAction = play });

        for (int step = 0; step < 6; step++)
        {
            int before = scene.LogicImage();
            scene.StepWithoutMoving();
            Assert.Equal(before, scene.DrawImage());
            scene.HalfStep();
            Assert.Equal(before, scene.DrawImage());
        }

        Assert.Equal(8, scene.LogicImage());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void APlacementThatCutsTheBody_CutsItsHeldImageToo(bool synchronous)
    {
        var scene = new ClockedBody(synchronous);
        scene.AddEyes();
        scene.Scene.Body.DetachRenderInterpolation();
        scene.Director.RenderInterpolationClock = scene.Clock;
        var play = new ParallelCutsceneActionData();
        play.Actions.Add(At(1, Eyes("wide")));
        play.Actions.Add(new MoveByCutsceneActionData { EntityName = "Body", Seconds = 2f / Rate, Offset = Vector3.UnitX });
        play.Actions.Add(At(4, Eyes("closed"), new MoveByCutsceneActionData { EntityName = "Body", Offset = Vector3.UnitX * 10f }));
        play.Actions.Add(new WaitCutsceneActionData { Seconds = 8f / Rate });
        scene.Director.Play(new CutsceneAsset { Name = "cut", RootAction = play });

        bool cut = false;
        for (int step = 0; step < 7; step++)
        {
            if (step == 4)
            {
                scene.Scene.Body.PlayAnimation(0);
            }

            int before = scene.LogicImage();
            scene.StepWithoutMoving();
            bool cutNow = step == 4;
            cut |= cutNow && before != scene.LogicImage();
            Assert.Equal(cutNow ? scene.LogicImage() : before, scene.DrawImage());
        }

        Assert.True(cut);
    }

    private static AtCutsceneActionData At(int step, params CutsceneActionData[] actions)
    {
        var at = new AtCutsceneActionData { Seconds = (float)step / Rate };
        at.Actions.AddRange(actions);
        return at;
    }

    private static SetTextureFlipbookCutsceneActionData Eyes(string image)
        => new() { EntityName = "Body", Texture = "Eyes", Image = image, Play = image == null };

    [Fact]
    public void ADissolvePosedAtAStep_IsDrawnWithThePoseOfThatStep_FromTheNextCommit()
    {
        // ADR-0386: the dissolve travels in the material values, so it is captured with the pose like the tints.
        var scene = new ClockedBody();
        scene.Clock.Advance(StepSeconds);
        scene.Scene.Body.DissolveAmount = 0.6f;
        scene.Scene.Body.DissolveEdgeColor = new Vector3(1f, 0.43f, 0.2f);
        scene.Scene.Body.DissolveEdgeWidth = 0.09f;
        scene.Scene.Body.DissolveSeed = 5u;
        scene.Clock.Commit();
        scene.HalfStep();
        Assert.Equal(SkinnedDissolve.None, scene.DrawBodyValues().Dissolve);
        scene.HalfStep();
        Assert.Equal(scene.Scene.Body.Dissolve, scene.DrawBodyValues().Dissolve);
        Assert.Equal(0.6f, scene.DrawBodyValues().Dissolve.Amount);
    }

    [Theory]
    [InlineData(0f, 0.5f)]
    [InlineData(0.5f, 0f)]
    [InlineData(0.5f, 0.25f)]
    [InlineData(0.5f, 1f)]
    public void TheTintOfTheRenderGroup_ComesAfterTheBaseTintOfTheDrawnStep(float bodyAmount, float groupAmount)
    {
        // ADR-0436 D3: the group tints what the body and its child already modulate; the base tint is the one of the drawn step.
        var scene = new ClockedBody();
        var bodyColor = new Vector3(0.2f, 0.9f, 0.4f);
        var groupColor = new Vector3(1.5f, 0f, 0.3f);
        scene.Scene.Body.Owner!.AddComponent(new RenderGroupComponent { Group = "actors" });
        RenderGroupTintHandle handle = scene.Scene.Fixture.World.RuntimeSystems.RenderGroups.AddTint("actors", groupColor, groupAmount);
        scene.Clock.Advance(StepSeconds);
        scene.Scene.Body.BaseTintColor = bodyColor;
        scene.Scene.Body.BaseTintAmount = bodyAmount;
        scene.Clock.Commit();

        scene.HalfStep();
        AssertModulation(Vector3.Lerp(Vector3.One, groupColor, groupAmount), scene.DrawBodyValues());
        scene.HalfStep();
        SkinnedMaterialValues drawn = scene.DrawBodyValues();
        AssertModulation(Vector3.Lerp(Vector3.Lerp(Vector3.One, bodyColor, bodyAmount), groupColor, groupAmount), drawn);
        Assert.Equal(1f, drawn.Opacity);

        List<SkinnedMeshRendererComponent.SkinnedMeshInfo> infos = scene.DrawInfos();
        Assert.Equal(groupAmount, infos[1].BaseTintAmount);
        scene.Recycle(infos);

        // Nothing was written on the body: without the group tint, the values are its own, bit for bit.
        scene.Scene.Fixture.World.RuntimeSystems.RenderGroups.RemoveTint(handle);
        Assert.Equal(Describe(scene.Scene.Body.LogicMaterialValues), scene.DrawBody());
        Assert.Equal(bodyColor, scene.Scene.Body.BaseTintColor);
        Assert.Equal(bodyAmount, scene.Scene.Body.BaseTintAmount);
    }

    private static void AssertModulation(Vector3 expected, SkinnedMaterialValues values)
    {
        Vector3 actual = Vector3.Lerp(Vector3.One, values.BaseTintColor, values.BaseTintAmount);
        Assert.Equal(expected.X, actual.X, 1e-5f);
        Assert.Equal(expected.Y, actual.Y, 1e-5f);
        Assert.Equal(expected.Z, actual.Z, 1e-5f);
    }

    [Fact]
    public void ABodyHiddenAtAStep_IsDrawnWithItsChildrenAndItsLight_UntilTheNextCommit_AndToldAtOnce()
    {
        var scene = new ClockedBody();
        var lamp = new InactiveComponentUpdateDrawTests.CountingLight();
        scene.Scene.Body.Owner!.AddChild(new Entity { Name = "Lamp", RootComponent = lamp });
        var probe = new VisibilityProbe();
        scene.Scene.Body.Owner.AddComponent(probe);
        Assert.True(lamp.Owner!.IsActiveInWorld);
        Assert.True(probe.IsActiveInWorld);
        scene.Clock.Advance(StepSeconds);
        scene.Clock.Commit();

        // Hidden by the logic of the next step: told at once, drawn hidden from the commit after it.
        scene.Scene.Body.Owner.IsVisible = false;
        Assert.Equal(new[] { false }, probe.Changes);
        Assert.False(scene.Scene.Child.Owner!.IsVisibleInHierarchy);
        scene.Clock.Advance(StepSeconds);
        scene.Clock.Commit();
        scene.HalfStep();
        Assert.Equal(2, scene.DrawEntity());
        Assert.Equal(1, scene.CollectLights(lamp));
        Assert.Equal(0, scene.DrawEntity(inScope: false));
        Assert.Equal(0, scene.CollectLights(lamp, inScope: false));
        scene.HalfStep();
        Assert.Equal(0, scene.DrawEntity());
        Assert.Equal(0, scene.CollectLights(lamp));

        scene.Scene.Body.Owner.IsVisible = true;
        Assert.Equal(new[] { false, true }, probe.Changes);
        Assert.Equal(0, scene.DrawEntity());
        scene.Clock.Commit();
        scene.HalfStep();
        Assert.Equal(0, scene.DrawEntity());
        scene.HalfStep();
        Assert.Equal(2, scene.DrawEntity());
        Assert.Equal(1, scene.CollectLights(lamp));
        Assert.Equal(new[] { false, true }, probe.Changes);
    }

    [Fact]
    public void AtAlphaOne_TheLastStepIsDrawn_ACommitAtTheSameInstantKeepsTheStepBefore_AndAnEarlyCommitSkipsNoStep()
    {
        var scene = new ClockedBody();
        scene.Clock.Advance(StepSeconds);
        scene.Scene.Body.Opacity = 0.8f;
        scene.Clock.Commit();
        scene.HalfStep();
        Assert.Equal(1f, scene.DrawBodyValues().Opacity);
        scene.Clock.IsEnabled = false;
        Assert.Equal(0.8f, scene.DrawBodyValues().Opacity);
        scene.Clock.IsEnabled = true;

        // Same instant: the step before stays the one to draw from.
        scene.HalfStep();
        scene.Scene.Body.Opacity = 0.6f;
        scene.Clock.Commit();
        scene.Scene.Body.Opacity = 0.4f;
        scene.Clock.Commit();
        Assert.Equal(0.8f, scene.DrawBodyValues().Opacity);
        scene.Clock.Advance(StepSeconds);
        Assert.Equal(0.4f, scene.DrawBodyValues().Opacity);

        // An early commit, half way: the state before is the last step, not the step before it; the interval is now half a step.
        scene.Clock.Commit();
        Assert.Equal(0.4f, scene.DrawBodyValues().Opacity);
        scene.HalfStep();
        scene.Scene.Body.Opacity = 0.2f;
        scene.Clock.Commit();
        Assert.Equal(0.4f, scene.DrawBodyValues().Opacity);
        scene.Clock.Advance(StepSeconds / 4d);
        Assert.Equal(0.4f, scene.DrawBodyValues().Opacity);
        scene.Clock.Advance(StepSeconds / 4d);
        Assert.Equal(0.2f, scene.DrawBodyValues().Opacity);
    }

    [Fact]
    public void OutOfTheRenderScope_OrOnceDetached_TheLogicValuesAreDrawn()
    {
        var scene = new ClockedBody();
        scene.Clock.Advance(StepSeconds);
        scene.Clock.Commit();
        scene.Scene.Body.Opacity = 0.5f;
        scene.HalfStep();
        Assert.Equal(1f, scene.DrawBodyValues().Opacity);
        Assert.Equal(0.5f, scene.DrawBodyValues(inScope: false).Opacity);

        scene.Scene.Body.DetachRenderInterpolation();
        Assert.Equal(0.5f, scene.DrawBodyValues(renderPose: false).Opacity);
        Assert.Null(RenderPose.GetValue(scene.Scene.Body));
    }

    [Fact]
    public void TheRestorationAtTheEndOfAnElement_IsDrawnAtTheNextCommit()
    {
        var scene = new ClockedBody();
        scene.Play(MaterialOnly(scene.Scene.BoundEffect()));
        scene.Commit();
        scene.DrawAndRecycle();
        for (int step = 1; step <= 7; step++)
        {
            // A drawing after each commit, as in a game: a deferred capture takes the step it follows.
            scene.Step(step);
            scene.DrawAndRecycle();
        }

        string last = Describe(scene.Scene.Body.LogicMaterialValues);
        scene.Step(8);
        Assert.Equal(Describe(scene.InitialValues), Describe(scene.Scene.Body.LogicMaterialValues));
        scene.HalfStep();
        Assert.Equal(last, scene.DrawBody());
        scene.HalfStep();
        Assert.Equal(Describe(scene.InitialValues), scene.DrawBody());
    }

    [Fact]
    public void ABoundMeshesEffectOfADirectorTheWorldAdvances_FollowsTheSameRule()
    {
        var scene = new ClockedBody();
        CutsceneDirector director = scene.Scene.Fixture.World.RuntimeSystems.CreateCutsceneDirector();
        Assert.True(director.PlayEffect(MaterialOnly(scene.Scene.BoundEffect())) > 0, director.LastEffectFailure);
        scene.Commit();
        scene.DrawAndRecycle();
        scene.Clock.Advance(StepSeconds);
        string before = Describe(scene.Scene.Body.LogicMaterialValues);
        for (int step = 1; step <= 6; step++)
        {
            director.AdvanceEffects(StepSeconds);
            scene.Clock.Commit();
            string after = Describe(scene.Scene.Body.LogicMaterialValues);
            scene.HalfStep();
            Assert.Equal(before, scene.DrawBody());
            scene.HalfStep();
            Assert.Equal(after, scene.DrawBody());
            before = after;
        }
    }

    [Fact]
    public void AFadeOnTheTimeOfTheWorld_IsDrawnAsAStaircase_OneStepLate()
    {
        var scene = new ClockedBody();
        CutsceneDirector director = scene.Scene.Fixture.World.CutsceneDirector;
        var fade = new FadeEntityCutsceneActionData { EntityName = "Body", Opacity = 0f, Seconds = 1f };
        director.Play(new CutsceneAsset { Name = "fade", RootAction = fade });
        long frame = 1;
        scene.Scene.Fixture.World.RuntimeSystems.Update(FrameTime.FromElapsedTime(0f, frame));
        const int FramesPerStep = 4;
        float frameSeconds = (float)(StepSeconds / FramesPerStep);
        var captured = new List<float> { scene.Scene.Body.Opacity };
        scene.Clock.Advance(StepSeconds);
        scene.Clock.Commit();
        Assert.Equal(1f, scene.DrawBodyValues().Opacity);
        for (int index = 1; index <= 6 * FramesPerStep; index++)
        {
            scene.Scene.Fixture.World.RuntimeSystems.Update(FrameTime.FromElapsedTime(frameSeconds, ++frame));
            scene.Clock.Advance(frameSeconds);
            if (index % FramesPerStep == 0)
            {
                scene.Clock.Commit();
                captured.Add(scene.Scene.Body.Opacity);
            }

            // Constant between two captures: the opacity of the step drawn, captured at its commit.
            int drawn = index / FramesPerStep - 1;
            Assert.Equal(drawn < 0 ? 1f : captured[drawn], scene.DrawBodyValues().Opacity);
        }

        Assert.True(captured[^1] < captured[1]);
    }

    [Fact]
    public void AChildPathTargetWhoseEntityIsNotAttached_KeepsTheLogicValues()
    {
        var scene = new ClockedBody();
        var bound = new VisualEffectBoundMeshesElement { Target = "Body", ChildPath = "Child" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, BaselineFixture.Number(EffectTrackInterpolation.Linear, (0.0, 0.9f), (7.0 / Rate, 0.2f))));
        var effect = new VisualEffectAsset { Name = "child", DurationSeconds = 8.0 / Rate };
        effect.Elements.Add(bound);
        scene.Play(effect);
        scene.Commit();
        for (int step = 1; step <= 4; step++)
        {
            scene.Step(step);
            scene.HalfStep();
            List<SkinnedMeshRendererComponent.SkinnedMeshInfo> infos = scene.DrawInfos();
            Assert.Equal(2, infos.Count);
            Assert.Equal(Bits(scene.Scene.Child.Opacity), Bits(infos[1].Opacity));
            scene.Recycle(infos);
            scene.HalfStep();
        }

        Assert.Null(scene.Scene.Child.Owner!.RootComponent!.RenderInterpolationClock);
        Assert.Null(RenderPose.GetValue(scene.Scene.Child));
    }

    [Fact]
    public void ACopyOfTheComponent_CopiesTheLogicValues_NotTheStatesOfItsSteps()
    {
        var scene = new ClockedBody();
        scene.Scene.Body.Opacity = 0.7f;
        scene.Scene.Body.BaseTintAmount = 0.4f;
        var copy = new SkinnedMeshComponent(scene.Scene.Body);

        Assert.NotNull(RenderPose.GetValue(scene.Scene.Body));
        Assert.Null(RenderPose.GetValue(copy));
        Assert.Equal(scene.Scene.Body.LogicMaterialValues, copy.LogicMaterialValues);
    }

    [Fact]
    public void AStepACommitAndADrawOfAnAttachedBody_AllocateNothing()
    {
        var scene = new ClockedBody();
        VisualEffectAsset effect = MaterialOnly(scene.Scene.BoundEffect());
        effect.DurationSeconds = 100.0 / Rate;
        scene.Play(effect);
        scene.Commit();
        for (int step = 1; step <= 4; step++)
        {
            Run(step);
        }

        long before = AllocationWindow.Start();
        for (int step = 5; step <= 12; step++)
        {
            Run(step);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);

        void Run(int step)
        {
            scene.Step(step, animate: false);
            scene.HalfStep();
            scene.DrawAndRecycle();
            scene.HalfStep();
            scene.DrawAndRecycle();
        }
    }

    private static VisualEffectAsset MaterialOnly(VisualEffectAsset effect)
    {
        ((VisualEffectBoundMeshesElement)effect.Elements[0]).Tracks.RemoveAll(track => track.Property == VisualEffectProperty.Visible);
        return effect;
    }

    private static string Describe(SkinnedMaterialValues values)
        => string.Create(CultureInfo.InvariantCulture,
            $"tc={Bits(values.TintColor)} ta={Bits(values.TintAmount)} b={values.BlendModeOverride?.ToString() ?? "-"} nf={values.UseNearestFadedSurface && values.Opacity > 0f} o={Bits(values.Opacity)} btc={Bits(values.BaseTintColor)} bta={Bits(values.BaseTintAmount)} l={values.BlendLayering} da={Bits(values.Dissolve.Amount)} dc={Bits(values.Dissolve.EdgeColor)} dw={Bits(values.Dissolve.EdgeWidth)} dn={Bits(values.Dissolve.NoiseCells)} ds={values.Dissolve.Seed}");

    /// <summary>The body of the baseline on a clock the game advances, with a director the game steps.</summary>
    private sealed class ClockedBody
    {
        private static readonly FieldInfo MeshInfos = typeof(SkinnedMeshRendererComponent).GetField("_meshInfos", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private readonly List<SkinnedMeshRendererComponent.SkinnedMeshInfo> _queue;
        private readonly Action _drawEntity;

        public ClockedBody(bool synchronous = false)
        {
            Scene = new MaterialScene();
            Clock = Scene.Fixture.World.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds, synchronous);
            Clock.AdvancesWithWorld = false;
            Scene.Body.AttachRenderInterpolation(Clock);
            Director = Scene.Fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
            _queue = (List<SkinnedMeshRendererComponent.SkinnedMeshInfo>)MeshInfos.GetValue(Scene.Renderer)!;
            _drawEntity = DrawEntityOnce;
            InitialValues = Scene.Body.LogicMaterialValues;
            Clock.Commit();
            // The first drawing builds the deferred render pose.
            DrawAndRecycle();
        }

        public MaterialScene Scene { get; }

        public RenderInterpolationClock Clock { get; }

        public CutsceneDirector Director { get; }

        public SkinnedMaterialValues InitialValues { get; }

        public void Play(VisualEffectAsset effect) => Assert.True(Director.PlayEffect(effect) > 0, Director.LastEffectFailure);

        /// <summary>Commits the step the drawing reached, a whole step after the commit before.</summary>
        public void Commit()
        {
            Clock.Advance(StepSeconds);
            Clock.Commit();
        }

        /// <summary>Moves the body, plays its animation for a step, steps the director, then commits.</summary>
        public void Step(int step, bool animate = true)
        {
            if (Clock.Alpha < 1f)
            {
                Clock.Advance(StepSeconds * (1d - Clock.Alpha));
            }

            MoveBody(Scene.Body, step);
            if (animate)
            {
                Scene.Body.Update((float)StepSeconds);
            }

            Director.Step();
            Clock.Commit();
        }

        public void HalfStep() => Clock.Advance(StepSeconds / 2d);

        /// <summary>As <see cref="Step"/>, for a body only the director moves.</summary>
        public void StepWithoutMoving()
        {
            Clock.Advance(StepSeconds * (1d - Clock.Alpha));
            Scene.Body.Update((float)StepSeconds);
            Director.Step();
            Clock.Commit();
        }

        public Matrix DrawnPlace()
        {
            Matrix place = default;
            Drawn(() => place = Scene.Body.WorldMatrixWithScale);
            return place;
        }

        public Matrix LogicJoint()
        {
            Assert.True(Scene.Body.TryGetDrawnJoint(1, out Matrix joint));
            return joint;
        }

        public Matrix DrawnJoint()
        {
            Matrix joint = default;
            Drawn(() => Assert.True(Scene.Body.TryGetDrawnJoint(1, out joint)));
            return joint;
        }

        /// <summary>Draws the body alone in the render scope and describes what the renderer received.</summary>
        public string DrawBody() => Describe(DrawBodyValues());

        public SkinnedMaterialValues DrawBodyValues(bool inScope = true, bool renderPose = true)
        {
            _queue.Clear();
            if (inScope)
            {
                Drawn(() => Scene.Body.Draw(0f));
            }
            else
            {
                Scene.Body.Draw(0f);
            }

            SkinnedMeshRendererComponent.SkinnedMeshInfo info = Assert.Single(_queue);
            Assert.Equal(renderPose, info.PoseProvider is SkinnedMeshRenderPose);
            var values = new SkinnedMaterialValues(info.TintColor, info.TintAmount, info.BlendModeOverride, info.UseNearestFadedSurface,
                info.Opacity, info.BaseTintColor, info.BaseTintAmount, info.BlendLayering, info.Dissolve);
            Recycle(new List<SkinnedMeshRendererComponent.SkinnedMeshInfo>(_queue));
            return values;
        }

        /// <summary>Gives the body a mesh and a flipbook of it with two images and no sequence, and lets a step capture them.</summary>
        public void AddEyes()
        {
            Scene.Body.SkinnedMesh!.RiggedModel!.Meshes = new[] { new RiggedModel.RiggedModelMesh { TextureName = "Eyes" } };
            Scene.Body.SetTextureFlipbooks(new[]
            {
                new SkinnedMeshTextureFlipbook(
                    "Eyes",
                    new Rectangle(0, 0, 4, 4),
                    Array.Empty<TextureFlipbookFrame>(),
                    images: new TextureFlipbookImage[] { new("closed", new Point(4, 0)), new("wide", new Point(8, 0)) }),
            });
            Commit();
            DrawImage();
            Commit();
        }

        /// <summary>The column of the image the logic holds, 0 without one.</summary>
        public int LogicImage() => Scene.Body.GetTextureFlipbookImage(0) switch { "closed" => 4, "wide" => 8, _ => 0 };

        /// <summary>Submits the body in the render scope and gives the column of the image the renderer would draw.</summary>
        public int DrawImage(bool shadow = false)
        {
            _queue.Clear();
            Drawn(() =>
            {
                if (shadow)
                {
                    Scene.Body.SubmitShadowCasters();
                }
                else
                {
                    Scene.Body.Draw(0f);
                }
            });
            Recycle(new List<SkinnedMeshRendererComponent.SkinnedMeshInfo>(_queue));
            return Scene.Body.TryGetTextureFlipbookRegion(Scene.Body.SkinnedMesh!.RiggedModel!.Meshes[0], out _, out Point origin) ? origin.X : 0;
        }

        /// <summary>Draws the entity of the body (its child follows) and returns how many meshes the renderer received.</summary>
        public int DrawEntity(bool inScope = true)
        {
            List<SkinnedMeshRendererComponent.SkinnedMeshInfo> infos = DrawInfos(inScope);
            Recycle(infos);
            return infos.Count;
        }

        public List<SkinnedMeshRendererComponent.SkinnedMeshInfo> DrawInfos(bool inScope = true)
        {
            _queue.Clear();
            if (inScope)
            {
                Drawn(_drawEntity);
            }
            else
            {
                _drawEntity();
            }

            return new List<SkinnedMeshRendererComponent.SkinnedMeshInfo>(_queue);
        }

        public void Recycle(List<SkinnedMeshRendererComponent.SkinnedMeshInfo> infos)
        {
            _queue.Clear();
            for (int index = 0; index < infos.Count; index++)
            {
                Scene.Renderer.RecycleSubmission(infos[index]);
            }
        }

        /// <summary>Draws the entity in the render scope and gives the submissions back, without allocating.</summary>
        public void DrawAndRecycle()
        {
            Clock.OpenRenderScope();
            try
            {
                _drawEntity();
            }
            finally
            {
                Clock.CloseRenderScope();
            }

            for (int index = 0; index < _queue.Count; index++)
            {
                Scene.Renderer.RecycleSubmission(_queue[index]);
            }

            _queue.Clear();
        }

        public int CollectLights(InactiveComponentUpdateDrawTests.CountingLight light, bool inScope = true)
        {
            int before = light.Appends;
            if (inScope)
            {
                Drawn(() => WorldLightCollector.Collect(Scene.Fixture.World, new LightingContext(), default(ResolvedEnvironmentSettings)));
            }
            else
            {
                WorldLightCollector.Collect(Scene.Fixture.World, new LightingContext(), default(ResolvedEnvironmentSettings));
            }

            return light.Appends - before;
        }

        private void DrawEntityOnce() => Scene.Body.Owner!.Draw(0f);

        private void Drawn(Action read)
        {
            Clock.OpenRenderScope();
            try
            {
                read();
            }
            finally
            {
                Clock.CloseRenderScope();
            }
        }
    }

    private sealed class VisibilityProbe : EntityComponent
    {
        public List<bool> Changes { get; } = new();

        protected override void OnVisibilityChanged(bool isVisibleInHierarchy) => Changes.Add(isVisibleInHierarchy);

        public override EntityComponent Clone() => new VisibilityProbe();
    }
}
