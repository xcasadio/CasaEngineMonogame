using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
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
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Effects;

/// <summary>
/// The visual effects (ADR-0324) played by a cutscene director on a clock the game advances, 4 steps per second so that a step is
/// a quarter of a second: a track is read at the exact step, an element lives from its start inclusive to its end exclusive.
/// </summary>
public sealed class VisualEffectRuntimeTests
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

    [Fact]
    public void AnEffectThatCannotStart_FailsTheActionAndThePlay()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        director.Play(new CutsceneAsset { Name = "broken", RootAction = new PlayEffectCutsceneActionData { EffectAssetId = Guid.NewGuid() } });
        CutsceneRuntimeState? ended = null;
        director.Ended += (_, args) => ended = args.State;

        director.Step();
        director.Step();

        Assert.Equal(CutsceneRuntimeState.Failed, ended);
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
        emitter.Initial.Lifetime = new FloatRange(0.5f, 0.5f);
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
        emitter.Emission.Bursts.Add(new ParticleBurst { Time = 0f, CountMin = 1, CountMax = 1 });
        emitter.Initial.Lifetime = new FloatRange(2f, 2f);
        emitter.Renderer.Flipbook.Columns = 5;
        emitter.Renderer.Flipbook.Rows = 1;
        emitter.Renderer.Flipbook.FrameCount = 5;

        // Two frames per second on a clock of four steps per second: a frame lasts two steps.
        emitter.Renderer.Flipbook.FramesPerSecond = 2f;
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

    // ---- Allocation ------------------------------------------------------------------------------------------

    [Fact]
    public void AdvancingTheEffects_AllocatesNothing()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent body = fixture.AddActor("Hero");
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (100.0, 1f)));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, Number(EffectTrackInterpolation.Linear, (0.0, 1f), (100.0, 2f))));
        VisualEffectParticlesElement particles = fixture.Particles(Emitter(rate: 4f));
        var bound = new VisualEffectBoundMeshesElement { Target = "Hero" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (100.0, 1f))));
        CutsceneDirector director = fixture.Director();
        director.PlayEffect(Effect(100.0, mesh, particles, bound));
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
        var emitter = new ParticleEmitterDefinition { Duration = 10f, MaxParticles = 256 };
        emitter.Emission.RateOverTime = rate;
        emitter.Shape.ShapeType = ParticleShapeType.Sphere;
        emitter.Shape.Radius = 1f;
        emitter.Initial.Lifetime = new FloatRange(50f, 50f);
        emitter.Initial.Speed = FloatRange.Constant(0f);
        emitter.Initial.Size = Vector2Range.Constant(Vector2.One);
        emitter.Initial.StartColor = ColorGradient.Constant(Microsoft.Xna.Framework.Color.White);
        emitter.Simulation.Gravity = Vector3.Zero;
        emitter.Simulation.GravityScale = 0f;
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

        public Guid Add<T>(T asset, string name)
            where T : class
        {
            Guid id = Guid.NewGuid();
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
