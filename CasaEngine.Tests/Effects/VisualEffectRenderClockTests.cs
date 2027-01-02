using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockBaselineTests;

namespace CasaEngine.Tests.Effects;

/// <summary>
/// ADR-0378: the mesh and particles elements of an effect played by a director on a game-driven clock, anchored on a body that
/// the host draws on a render clock, are drawn at the render time of that clock: one step late, with the body.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectRenderClockTests
{
    // ---- Appearance and placement ---------------------------------------------------------------------------

    [Fact]
    public void AFixedElementOnABone_BornAtStepK_IsDrawnFromCommitKPlusOne_WithThePoseKOfTheBody()
    {
        var scene = new TrackedScene();
        VisualEffectMeshElement impact = scene.Mesh(start: 2, end: null, new EffectAnchorData { Target = "Body", Bone = "Hand", Follow = false });
        scene.Play(impact);
        Entity element = scene.Element(0);

        scene.Frame();
        scene.Frame();
        Vector3 birth = element.RootComponent!.LocalPosition;
        Vector3 bodyAtBirth = scene.Body.LocalPosition;
        Assert.True(element.IsVisible);

        // After the commit of its step, the element waits for the body, still drawn in its previous pose.
        scene.Clock.Advance(StepSeconds / 2d);
        scene.Drawn(() => Assert.False(Draw(element).IsDrawn));
        scene.Clock.Advance(StepSeconds / 2d);
        scene.Drawn(() => Assert.True(Draw(element).IsDrawn));

        // At the next commit, alpha 0: the body is drawn at its pose of step k, and the element appears with it.
        scene.Frame(advance: 0d);
        Assert.Equal(0f, scene.Clock.Alpha);
        scene.Drawn(() =>
        {
            Assert.True(Draw(element).IsDrawn);
            Assert.Equal(bodyAtBirth, scene.Body.WorldMatrixWithScale.Translation);
            Assert.Equal(birth, element.RootComponent.WorldMatrixWithScale.Translation);
        });
    }

    [Fact]
    public void AFollowingElementOnTheRoot_IsDrawnAtTheInterpolationOfTheBody()
    {
        var scene = new TrackedScene();
        scene.Play(scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" }));
        Entity element = scene.Element(0);
        Assert.Same(scene.Clock, element.RootComponent!.RenderInterpolationClock);

        for (int frame = 0; frame < 4; frame++)
        {
            scene.Frame(advance: StepSeconds / 2d);
            scene.Clock.Advance(StepSeconds / 4d);
            scene.Drawn(() => Assert.Equal(scene.Body.WorldMatrixWithScale.Translation, element.RootComponent.WorldMatrixWithScale.Translation));
            scene.Clock.Advance(StepSeconds / 4d);
        }
    }

    [Fact]
    public void AFixedElement_IsDrawnFromItsBirthPlace_WithoutGlidingFromWhereItWaited()
    {
        var scene = new TrackedScene();
        Entity element = scene.PlayOneMesh(start: 2, end: null, new EffectAnchorData { Target = "Body", Follow = false });
        scene.Frame();
        scene.Frame();
        Vector3 birth = element.RootComponent!.LocalPosition;
        Assert.NotEqual(Vector3.Zero, birth);

        // An early commit draws on from where the drawing was: the state before the birth was reset to the birth place.
        scene.Frame(advance: StepSeconds / 2d);
        scene.Drawn(() => Assert.Equal(birth, element.RootComponent.WorldMatrixWithScale.Translation));
    }

    [Fact]
    public void AnElementAnchoredOnAnEntityPlacedByABoneAttachment_IsDrawnOnTheClockOfTheAttachment()
    {
        // ADR-0547: the climb to the render clock goes through the parent space of the entity, the attachment it names, and
        // not straight to the root of the parent entity, which carries no clock here.
        var scene = new TrackedScene(attachBody: false);
        var grip = new BoneAttachmentComponent { Name = "Grip", BoneName = "Hand" };
        scene.Body.AddChildComponent(grip);
        grip.AttachRenderInterpolation(scene.Clock);
        scene.Body.Owner!.AddChild(new Entity { Name = "Held", RootComponent = new TransformComponent(), ParentAttachmentName = "Grip" });
        // A child path is read only from entities that have entered their world; the fixture lists the body without entering it.
        CasaEngine.Tests.Physics.ManualEntityEntry.Enter(scene.Body.Owner, scene.Fixture.World);
        scene.Clock.Commit();

        Entity element = scene.PlayOneMesh(start: 0, end: null, new EffectAnchorData { Target = "Body", ChildPath = "Held" });

        Assert.Same(scene.Clock, element.RootComponent!.RenderInterpolationClock);
    }

    // ---- States by step ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnElementOfOneStep_IsDrawnOneWholeInterval_ThenReleased(bool earlyCommit)
    {
        var scene = new TrackedScene();
        Entity element = scene.PlayOneMesh(start: 2, end: 3, new EffectAnchorData { Target = "Body" });
        scene.Frame();
        scene.Frame();
        scene.Drawn(() => Assert.False(Draw(element).IsDrawn));

        // Step 3 ends its logic; the commit after it draws step 2, from where the drawing is, even when it comes early.
        scene.Frame(advance: earlyCommit ? StepSeconds / 2d : StepSeconds);
        Assert.Equal(1, scene.Director.DrawnEndedElementCount);
        Assert.True(element.IsVisible);
        Assert.False(element.ToBeRemoved);
        scene.Drawn(() => Assert.True(Draw(element).IsDrawn));
        double interval = scene.Clock.IntervalSeconds;
        scene.Clock.Advance(interval * 0.99d);
        scene.Drawn(() => Assert.True(Draw(element).IsDrawn));
        scene.Clock.Advance(interval * 0.01d);
        scene.Drawn(() => Assert.False(Draw(element).IsDrawn));

        scene.Frame(advance: 0d);
        scene.Drawn(() => Assert.False(Draw(element).IsDrawn));
        Assert.False(element.ToBeRemoved);

        // Two commits after the end of its logic: released at the start of the next step.
        scene.Frame();
        Assert.True(element.ToBeRemoved);
        Assert.Equal(0, scene.Director.DrawnEndedElementCount);
    }

    [Fact]
    public void AtAlphaOne_TheLastStepIsDrawn_AndACommitAtTheSameInstantKeepsTheStateBefore()
    {
        var scene = new TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, BaselineFixture.Number(EffectTrackInterpolation.Linear, (0.0, 0f), (1.0, 1f))));
        Entity element = scene.PlayOne(mesh);

        // After the commit of step 2: step 1 until alpha reaches 1, then step 2.
        scene.Frame();
        scene.Frame();
        Assert.Equal(1f / 15f, DrawnOpacity(scene, element), 5);
        scene.Clock.Advance(StepSeconds);
        Assert.Equal(2f / 15f, DrawnOpacity(scene, element), 5);

        // Step 3 committed one step later, then step 4 at the same instant: the state before stays step 2.
        scene.Frame(advance: 0d);
        scene.Frame(advance: 0d);
        Assert.Equal(0f, scene.Clock.Alpha);
        Assert.Equal(2f / 15f, DrawnOpacity(scene, element), 5);
        scene.Clock.Advance(StepSeconds);
        Assert.Equal(4f / 15f, DrawnOpacity(scene, element), 5);

        // A disabled clock draws the last step, from the first instant.
        scene.Frame(advance: 0d);
        scene.Clock.IsEnabled = false;
        Assert.Equal(5f / 15f, DrawnOpacity(scene, element), 5);

        // Outside the scope: the logic value.
        Assert.Equal(5f / 15f, Draw(element).Resolve(new LitDiffuseMaterial()).Opacity, 5);
    }

    [Fact]
    public void TheVisibleTrack_IsDrawnByStep_AndTheEntityStaysVisibleUntilItsRelease()
    {
        var scene = new TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, BaselineFixture.Boolean((0.0, true), (2.0 / Rate, false))));
        Entity element = scene.PlayOne(mesh);

        scene.Frame();
        scene.Frame();
        Assert.True(element.IsVisible);
        scene.Drawn(() => Assert.True(Draw(element).IsDrawn));
        scene.Clock.Advance(StepSeconds);
        scene.Drawn(() => Assert.False(Draw(element).IsDrawn));
        Assert.False(Draw(element).IsDrawn);
    }

    // ---- End of a play and release ----------------------------------------------------------------------------

    [Fact]
    public void ACompletedPlay_LeavesItsLastStepDrawn_AndAStoppedPlayRemovesItAtOnce()
    {
        (TrackedScene completed, Entity completedElement) = PlayEffectInAPlay();
        CutsceneRuntimeState? ended = null;
        completed.Director.Ended += (_, args) => ended = args.State;
        for (int frame = 0; frame < 4 && ended == null; frame++)
        {
            completed.Frame();
        }

        Assert.Equal(CutsceneRuntimeState.Completed, ended);
        Assert.Equal(0, completed.Director.EffectCount);
        Assert.Equal(1, completed.Director.DrawnEndedElementCount);
        Assert.False(completedElement.ToBeRemoved);
        completed.Drawn(() => Assert.True(Draw(completedElement).IsDrawn));

        (TrackedScene stopped, Entity stoppedElement) = PlayEffectInAPlay();
        stopped.Director.Stop();
        Assert.True(stoppedElement.ToBeRemoved);
        Assert.Equal(0, stopped.Director.DrawnEndedElementCount);

        static (TrackedScene, Entity) PlayEffectInAPlay()
        {
            var scene = new TrackedScene();
            VisualEffectAsset effect = scene.Effect(scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" }));
            Guid effectId = scene.Fixture.Add(effect, "owned");
            var sequence = new SequenceCutsceneActionData();
            sequence.Actions.Add(new PlayEffectCutsceneActionData { EffectAssetId = effectId, Wait = false });
            sequence.Actions.Add(new WaitCutsceneActionData { Seconds = StepSeconds });
            scene.Director.Play(new CutsceneAsset { Name = "owner", RootAction = sequence });
            scene.Frame();
            Entity element = scene.Element(0);
            Assert.Equal(1, scene.Director.EffectCount);
            return (scene, element);
        }
    }

    [Fact]
    public void APlayStoppedAfterACompletedOne_RemovesItsOwnElements_AndLeavesTheWaitingOnesOfTheCompletedPlay()
    {
        var scene = new TrackedScene();
        Guid firstEffect = scene.Fixture.Add(scene.Effect(scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" })), "first");
        Guid secondEffect = scene.Fixture.Add(scene.Effect(scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" })), "second");
        CutsceneAsset first = PlayOf("first", firstEffect, waitSeconds: StepSeconds);
        CutsceneAsset second = PlayOf("second", secondEffect, waitSeconds: 100f);
        var ended = new List<CutsceneRuntimeState>();
        scene.Director.Ended += (_, args) =>
        {
            ended.Add(args.State);
            if (ended.Count == 1)
            {
                // The Ended handler of the completed play starts the next one.
                scene.Director.Play(second);
            }
        };

        scene.Director.Play(first);
        scene.Frame();
        Entity firstElement = scene.Element(0);
        for (int frame = 0; frame < 4 && ended.Count == 0; frame++)
        {
            scene.Frame();
        }

        Assert.Equal([CutsceneRuntimeState.Completed], ended);
        Assert.Equal(1, scene.Director.DrawnEndedElementCount);

        // The next play starts its effect at the next step, and is stopped right after it.
        scene.Frame();
        Entity secondElement = scene.Element(1);
        Assert.Equal(1, scene.Director.EffectCount);
        scene.Director.Stop();

        Assert.Equal([CutsceneRuntimeState.Completed, CutsceneRuntimeState.Stopped], ended);
        Assert.True(secondElement.ToBeRemoved);
        Assert.False(firstElement.ToBeRemoved);
        Assert.Equal(1, scene.Director.DrawnEndedElementCount);

        // The element of the completed play keeps its deferred release: two commits after the end of its logic.
        scene.Frame();
        Assert.True(firstElement.ToBeRemoved);
        Assert.Equal(0, scene.Director.DrawnEndedElementCount);

        static CutsceneAsset PlayOf(string name, Guid effectId, float waitSeconds)
        {
            var sequence = new SequenceCutsceneActionData();
            sequence.Actions.Add(new PlayEffectCutsceneActionData { EffectAssetId = effectId, Wait = false });
            sequence.Actions.Add(new WaitCutsceneActionData { Seconds = waitSeconds });
            return new CutsceneAsset { Name = name, RootAction = sequence };
        }
    }

    [Fact]
    public void StopEffectsAndStopEffect_RemoveTheWaitingElementsAtOnce()
    {
        var scene = new TrackedScene();
        Assert.True(scene.Director.PlayEffect(scene.Effect(1, scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" }))) > 0);
        int second = scene.Director.PlayEffect(scene.Effect(1, scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" })));
        Entity first = scene.Element(0);
        Entity secondElement = scene.Element(1);
        scene.Frame();
        Assert.Equal(2, scene.Director.DrawnEndedElementCount);
        Assert.Equal(0, scene.Director.EffectCount);
        Assert.False(scene.Director.IsEffectPlaying(second));

        scene.Director.StopEffect(second);
        Assert.True(secondElement.ToBeRemoved);
        Assert.False(first.ToBeRemoved);
        Assert.Equal(1, scene.Director.DrawnEndedElementCount);

        scene.Director.StopEffects();
        Assert.True(first.ToBeRemoved);
        Assert.Equal(0, scene.Director.DrawnEndedElementCount);
    }

    [Fact]
    public void AWaitingElement_IsReleasedWhenItsClockLeavesTheWorld_AndIsNotDrawnOutsideTheScope()
    {
        var scene = new TrackedScene();
        Entity element = scene.PlayOneMesh(start: 0, end: 1, new EffectAnchorData { Target = "Body" });
        scene.Frame();
        Assert.Equal(1, scene.Director.DrawnEndedElementCount);

        // Outside the scope, an element waiting after its end is hidden, as its logic is.
        Assert.False(Draw(element).IsDrawn);
        scene.Fixture.World.RuntimeSystems.ReleaseRenderInterpolationClock(scene.Clock);
        Assert.False(Draw(element).IsDrawn);
        scene.Director.Step();
        Assert.True(element.ToBeRemoved);
        Assert.Equal(0, scene.Director.DrawnEndedElementCount);
    }

    [Fact]
    public void OutsideTheScope_AnElementIsDrawnAtItsLogicState()
    {
        var scene = new TrackedScene();
        VisualEffectMeshElement hidden = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
        hidden.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, BaselineFixture.Boolean((0.0, false))));
        VisualEffectMeshElement shown = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
        scene.Play(hidden, shown);
        scene.Frame();
        scene.Frame();
        Entity hiddenElement = scene.Element(0);
        Entity shownElement = scene.Element(1);

        Assert.False(Draw(hiddenElement).IsDrawn);
        Assert.True(Draw(shownElement).IsDrawn);
        Assert.Equal(scene.Body.LocalPosition, shownElement.RootComponent!.WorldMatrixWithScale.Translation);
    }

    // ---- Particles ------------------------------------------------------------------------------------------

    [Fact]
    public void AParticlesElementHiddenByItsTrack_SubmitsNothing_InsideAndOutsideTheScope()
    {
        var scene = new TrackedScene();
        var renderer = new ParticleRendererComponent(scene.Fixture.Game);
        VisualEffectParticlesElement particles = scene.Particles(new EffectAnchorData { Target = "Body" });
        particles.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, BaselineFixture.Boolean((0.0, true), (2.0 / Rate, false))));
        Entity element = scene.PlayOne(particles);
        var component = (ParticleSystemComponent)element.RootComponent!;
        var frame = new RenderFrame(Matrix.Identity, Matrix.Identity, new Vector3(0f, 0f, 10f), new Rectangle(0, 0, 64, 64));
        scene.Fixture.World.SetCurrentRenderFrame(frame);

        scene.Frame();
        scene.Frame();
        scene.Drawn(() => component.Draw(0f));
        Assert.True(component.LastExtractedPacketCount > 0);

        scene.Clock.Advance(StepSeconds);
        scene.Drawn(() => component.Draw(0f));
        Assert.Equal(0, component.LastExtractedPacketCount);

        int pending = renderer.PendingPacketCount;
        component.Draw(0f);
        Assert.Equal(0, component.LastExtractedPacketCount);
        Assert.Equal(pending, renderer.PendingPacketCount);
    }

    // ---- Resolution of the clock ------------------------------------------------------------------------------

    [Fact]
    public void AFixedPosition_IsDrawnOnTheClockOfTheDirector_OrAtItsLogicStateWithoutOne()
    {
        var withClock = new TrackedScene(directorHasClock: true);
        Entity onDirector = withClock.PlayOneMesh(start: 0, end: null, new EffectAnchorData { Position = Vector3.One });
        Assert.Same(withClock.Clock, onDirector.RootComponent!.RenderInterpolationClock);

        var withoutClock = new TrackedScene();
        Entity atLogic = withoutClock.PlayOneMesh(start: 0, end: null, new EffectAnchorData { Position = Vector3.One });
        Assert.Null(atLogic.RootComponent!.RenderInterpolationClock);
        Assert.Null(Draw(atLogic).RenderState);
    }

    [Fact]
    public void SeveralTargets_UseTheirCommonClock_ElseTheClockOfTheDirector_WithOneWarning()
    {
        var common = new TrackedScene();
        SkinnedMeshComponent second = common.Fixture.AddBody("Second", Vector3.Zero);
        second.AttachRenderInterpolation(common.Clock);
        Entity shared = common.PlayOneMesh(start: 0, end: null, new EffectAnchorData { Targets = { "Body", "Second" } });
        Assert.Same(common.Clock, shared.RootComponent!.RenderInterpolationClock);

        var mixed = new TrackedScene();
        var directorClock = mixed.Fixture.World.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds);
        mixed.Director.RenderInterpolationClock = directorClock;
        mixed.Fixture.AddBody("Second", Vector3.Zero);
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            Entity element = mixed.PlayOneMesh(start: 0, end: null, new EffectAnchorData { Targets = { "Body", "Second" } });
            Assert.Same(directorClock, element.RootComponent!.RenderInterpolationClock);
            mixed.Frame();
            mixed.Frame();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Single(logger.Warnings, warning => warning.Contains("not drawn on the same render clock", StringComparison.Ordinal));
    }

    [Fact]
    public void AVelocityFrame_DoesNotCount_AndAClockAttachedAfterTheStartIsNotTaken()
    {
        var scene = new TrackedScene();
        VisualEffectParticlesElement particles = scene.Particles(new EffectAnchorData { Position = Vector3.Zero }, ParticleSimulationSpace.World);
        particles.VelocityFrame = new EffectVelocityFrameData { Target = "Body" };
        Entity framed = scene.PlayOne(particles);
        Assert.Null(framed.RootComponent!.RenderInterpolationClock);

        var late = new TrackedScene(attachBody: false);
        Entity element = late.PlayOneMesh(start: 2, end: null, new EffectAnchorData { Target = "Body" });
        late.Body.AttachRenderInterpolation(late.Clock);
        late.Frame();
        late.Frame();
        Assert.Null(element.RootComponent!.RenderInterpolationClock);
        Assert.True(element.IsVisible);
    }

    // ---- Logic unchanged and allocation -----------------------------------------------------------------------

    [Fact]
    public void TheLogicOfTheEffect_IsTheSameWithAndWithoutAClock()
    {
        List<string> withClock = RunLogic(attach: true);
        List<string> withoutClock = RunLogic(attach: false);
        for (int index = 0; index < withClock.Count; index++)
        {
            Assert.Equal(withoutClock[index], withClock[index]);
        }

        Assert.Equal(withoutClock.Count, withClock.Count);

        static List<string> RunLogic(bool attach)
        {
            var scene = new TrackedScene(attachBody: attach);
            VisualEffectAsset effect = scene.Fixture.Scenario();
            int id = scene.Director.PlayEffect(effect);
            Entity[] elements = scene.Fixture.Elements();
            Assert.Equal(attach, elements[0].RootComponent!.RenderInterpolationClock != null);
            var lines = new List<string>();
            for (int step = 0; step <= 12; step++)
            {
                if (step > 0)
                {
                    scene.Frame();
                }

                lines.Add($"s{step} playing={scene.Director.IsEffectPlaying(id)} count={scene.Director.EffectCount}");
                for (int index = 0; index < elements.Length; index++)
                {
                    SceneComponent root = elements[index].RootComponent!;
                    string line = $" e{index} p={Bits(root.LocalPosition)} sc={Bits(root.LocalScale)}";
                    if (root is StaticModelComponent { EffectDraw: { } draw })
                    {
                        StaticModelEffectDrawValues values = draw.LogicValues;
                        line += $" op={Bits(values.Opacity)} col={Bits(values.ColorMultiplier)} ta={Bits(values.BaseTintAmount)} bl={(int)values.BlendMode}";
                    }
                    else if (root is ParticleSystemComponent system && step < 8)
                    {
                        // While the element lives (it ends at step 8): then its entity is destroyed, or kept to draw its last step.
                        line += $" emit={system.LastEmittedCount} alive={system.RuntimeInstance!.Emitters[0].AliveCount}";
                    }

                    lines.Add(line);
                }
            }

            return lines;
        }
    }

    [Fact]
    public void AStepACommitAndADrawOfTrackedElements_AllocateNothing()
    {
        var scene = new TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, BaselineFixture.Number(EffectTrackInterpolation.Linear, (0.0, 0f), (100.0, 1f))));
        VisualEffectMeshElement brief = scene.Mesh(start: 0, end: 2, new EffectAnchorData { Target = "Body" });
        scene.Play(mesh, brief, scene.Particles(new EffectAnchorData { Target = "Body" }));
        Entity[] elements = scene.Fixture.Elements();
        var material = new LitDiffuseMaterial();
        for (int frame = 0; frame < 4; frame++)
        {
            Run();
        }

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 8; frame++)
        {
            Run();
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.True(elements[1].ToBeRemoved);

        void Run()
        {
            scene.Frame(advance: StepSeconds / 2d);
            scene.Clock.Advance(StepSeconds / 2d);
            scene.Clock.OpenRenderScope();
            try
            {
                for (int index = 0; index < elements.Length; index++)
                {
                    if (elements[index].RootComponent is StaticModelComponent model)
                    {
                        _ = model.EffectDraw!.IsDrawn;
                        _ = model.EffectDraw.Resolve(material);
                    }
                    else
                    {
                        elements[index].RootComponent!.Draw(0f);
                    }
                }
            }
            finally
            {
                scene.Clock.CloseRenderScope();
            }
        }
    }

    // ---- Helpers --------------------------------------------------------------------------------------------

    // ---- Trail (ADR-0380) ---------------------------------------------------------------------------------------

    private static readonly FieldInfo TrailRendererPackets
        = typeof(ParticleRendererComponent).GetField("_packets", BindingFlags.Instance | BindingFlags.NonPublic)!;

    // A trail on the root of the body, which MoveBody places at (1 + 0.5 k, 2, 3 - 0.25 k) at step k; the tip is 1 m along -z.
    private static VisualEffectTrailElement BodyTrail(int? end = null) => new()
    {
        EndSeconds = end / (double?)Rate,
        Anchor = new EffectAnchorData { Target = "Body" },
        Tip = new Vector3(0f, 0f, -1f),
        SegmentLifetimeSeconds = 100.0,
    };

    private static Vector3 BodyAt(int step) => new(1f + 0.5f * step, 2f, 3f - 0.25f * step);

    // The centre of the quad between the samples of the steps older and older + 1.
    private static Vector3 SegmentCenter(int older) => (BodyAt(older) + BodyAt(older + 1)) * 0.5f + new Vector3(0f, 0f, -0.5f);

    private sealed class TrailDraw
    {
        public TrailDraw(TrackedScene scene, VisualEffectTrailElement trail)
        {
            Scene = scene;
            Renderer = new ParticleRendererComponent(scene.Fixture.Game);
            Element = scene.PlayOne(trail);
            Component = (EffectTrailComponent)Element.RootComponent!;
            scene.Fixture.World.SetCurrentRenderFrame(new RenderFrame(Matrix.Identity, Matrix.Identity, new Vector3(0f, 10f, 0f), new Rectangle(0, 0, 64, 64)));
        }

        public TrackedScene Scene { get; }

        public ParticleRendererComponent Renderer { get; }

        public Entity Element { get; }

        public EffectTrailComponent Component { get; }

        public List<ParticleRenderPacket> Packets => (List<ParticleRenderPacket>)TrailRendererPackets.GetValue(Renderer)!;

        /// <summary>The centres of the quads drawn inside the render scope of the clock, the most recent first.</summary>
        public Vector3[] DrawnCenters()
        {
            Clear();
            Scene.Drawn(() => Component.Draw(0f));
            Vector3[] centers = Packets.Select(packet => packet.Position).ToArray();
            Clear();
            return centers;
        }

        public void Clear()
        {
            Packets.Clear();
            Renderer.ExplicitQuads.Clear();
        }
    }

    private static void AssertCenters(Vector3[] actual, params int[] olderSteps)
    {
        Assert.Equal(olderSteps.Length, actual.Length);
        for (int index = 0; index < olderSteps.Length; index++)
        {
            Vector3 expected = SegmentCenter(olderSteps[index]);
            Assert.True(Vector3.Distance(expected, actual[index]) <= 1e-5f, $"Segment {index}: expected {expected}, got {actual[index]}.");
        }
    }

    [Fact]
    public void ATrailOnAClock_DrawsTheStepBeforeUntilAlphaOne_ThenTheLastStep()
    {
        var scene = new TrackedScene();
        var draw = new TrailDraw(scene, BodyTrail());
        Assert.Same(scene.Clock, draw.Element.RootComponent!.RenderInterpolationClock);

        // Commit 1: the state before is the birth, not yet drawn; then the segment (0, 1).
        scene.Frame();
        AssertCenters(draw.DrawnCenters());
        scene.Clock.Advance(StepSeconds);
        AssertCenters(draw.DrawnCenters(), 0);

        // Commit k, one step after the commit k - 1: the segments up to (k - 2, k - 1), then up to (k - 1, k).
        for (int step = 2; step <= 4; step++)
        {
            scene.Frame(advance: 0d);
            AssertCenters(draw.DrawnCenters(), Enumerable.Range(0, step - 1).Reverse().ToArray());
            scene.Clock.Advance(StepSeconds);
            AssertCenters(draw.DrawnCenters(), Enumerable.Range(0, step).Reverse().ToArray());
        }

        // Outside the scope: the logic.
        draw.Clear();
        draw.Component.Draw(0f);
        Assert.Equal(4, draw.Packets.Count);
    }

    [Fact]
    public void ATrailOnAClock_DrawsItsLastStepAfterItsLogicEnds_ThenNothingAfterItsRelease()
    {
        var scene = new TrackedScene();
        var draw = new TrailDraw(scene, BodyTrail(end: 3));
        scene.Frame();
        scene.Frame();

        // The logic ends at step 3 with the samples of the steps 0 to 2: the commit 3 draws them, then nothing.
        scene.Frame();
        Assert.Equal(3, draw.Component.Samples.Logic.Count);
        AssertCenters(draw.DrawnCenters(), 1, 0);
        scene.Clock.Advance(StepSeconds);
        AssertCenters(draw.DrawnCenters());

        scene.Frame();
        Assert.False(draw.Element.ToBeRemoved);
        Assert.Equal(3, draw.Component.Samples.Logic.Count);
        scene.Frame();
        Assert.True(draw.Element.ToBeRemoved);
        Assert.Equal(0, draw.Component.Samples.Logic.Count);
    }

    [Fact]
    public void TheRootOfATrail_PlacedElsewhereInLogicOrByItsClock_DoesNotMoveTheRibbon()
    {
        var scene = new TrackedScene();
        var draw = new TrailDraw(scene, BodyTrail());
        scene.Frame();
        scene.Frame(advance: StepSeconds / 2d);
        Vector3[] before = draw.DrawnCenters();
        draw.Clear();
        draw.Component.Draw(0f);
        Vector3[] logicBefore = draw.Packets.Select(packet => packet.Position).ToArray();

        draw.Component.LocalPosition = new Vector3(100f, 0f, 0f);
        draw.Component.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, 1f);
        Assert.Equal(before, draw.DrawnCenters());
        draw.Clear();
        draw.Component.Draw(0f);
        Assert.Equal(logicBefore, draw.Packets.Select(packet => packet.Position).ToArray());
    }

    [Fact]
    public void WithoutAClock_ATrailIsDrawnAtItsLogicState()
    {
        var scene = new TrackedScene(attachBody: false);
        var draw = new TrailDraw(scene, BodyTrail());
        Assert.Null(draw.Component.EffectRenderState);
        scene.Frame();
        scene.Frame(advance: StepSeconds / 2d);

        AssertCenters(draw.DrawnCenters(), 1, 0);
    }

    [Fact]
    public void ACommitAndADrawOfATrailOnAClock_AllocateNothing()
    {
        var scene = new TrackedScene();
        var draw = new TrailDraw(scene, BodyTrail());
        for (int step = 0; step < 3; step++)
        {
            scene.Frame();
        }

        scene.Drawn(() => draw.Component.Draw(0f));
        draw.Clear();

        // Four draws of three segments stay within the sixteen packets and quads the trail reserved.
        RenderInterpolationClock clock = scene.Clock;
        EffectTrailComponent component = draw.Component;
        clock.Advance(StepSeconds);
        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 2; frame++)
        {
            clock.Commit();
            DrawInScope(clock, component);
            clock.Advance(StepSeconds);
            DrawInScope(clock, component);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(12, draw.Packets.Count);
        Assert.Equal(0, allocated);

        static void DrawInScope(RenderInterpolationClock clock, EffectTrailComponent component)
        {
            clock.OpenRenderScope();
            try
            {
                component.Draw(0f);
            }
            finally
            {
                clock.CloseRenderScope();
            }
        }
    }

    // ADR-0409: the head of a line is where what it follows is drawn, between two steps.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheHeadOfALine_IsWhereWhatItFollowsIsDrawn(bool followsAMesh)
    {
        var scene = new TrackedScene();
        var line = new VisualEffectTrailElement
        {
            Mode = VisualEffectTrailMode.Line,
            SegmentLifetimeSeconds = 100.0,
            Anchor = followsAMesh ? null : new EffectAnchorData { Target = "Body" },
            SourceElement = followsAMesh ? "Ball" : null,
        };
        Entity trail;
        Entity mesh = null;
        var renderer = new ParticleRendererComponent(scene.Fixture.Game);
        if (followsAMesh)
        {
            VisualEffectMeshElement ball = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
            ball.Name = "Ball";
            int before = scene.Fixture.Elements().Length;
            scene.Play(ball, line);
            mesh = scene.Element(before);
            trail = scene.Element(before + 1);
        }
        else
        {
            trail = scene.PlayOne(line);
        }

        var component = (EffectTrailComponent)trail.RootComponent!;
        scene.Fixture.World.SetCurrentRenderFrame(new RenderFrame(Matrix.Identity, Matrix.Identity, new Vector3(0f, 10f, 0f), new Rectangle(0, 0, 64, 64)));
        scene.Frame();
        scene.Frame();
        scene.Frame();
        scene.Clock.Advance(StepSeconds / 2d);

        Vector3 followed = default;
        scene.Drawn(() =>
        {
            followed = (followsAMesh ? mesh.RootComponent : scene.Body).WorldMatrixWithScale.Translation;
            component.Draw(0f);
        });

        Assert.NotEqual(scene.Body.LocalPosition, followed);
        Assert.Equal(1, ((List<ParticleRenderPacket>)TrailRendererPackets.GetValue(renderer)!).Count);
        ReadOnlySpan<VertexPositionColorTexture> head = renderer.ExplicitQuads.Get(0);
        Vector3 headCentre = (head[0].Position + head[3].Position) * 0.5f;
        Assert.True(Vector3.Distance(followed, headCentre) <= 1e-4f, $"Expected the head at {followed}, got {headCentre}.");
    }

    // T-1: between two steps the head has left the place of the drawn step; the line still goes through it.
    [Fact]
    public void ALine_BetweenTwoSteps_StillGoesThroughThePlaceOfTheStepItDraws()
    {
        var scene = new TrackedScene();
        var line = new VisualEffectTrailElement
        {
            Mode = VisualEffectTrailMode.Line,
            SegmentLifetimeSeconds = 100.0,
            MinVertexDistance = 0f,
            Anchor = new EffectAnchorData { Target = "Body" },
        };
        var renderer = new ParticleRendererComponent(scene.Fixture.Game);
        var component = (EffectTrailComponent)scene.PlayOne(line).RootComponent!;
        scene.Fixture.World.SetCurrentRenderFrame(new RenderFrame(Matrix.Identity, Matrix.Identity, new Vector3(0f, 10f, 0f), new Rectangle(0, 0, 64, 64)));
        scene.Frame();
        scene.Frame();
        scene.Frame();
        Vector3 ofTheStep = default;
        scene.Drawn(() => ofTheStep = scene.Body.WorldMatrixWithScale.Translation);
        scene.Clock.Advance(StepSeconds / 2d);

        scene.Drawn(() =>
        {
            Assert.NotEqual(ofTheStep, scene.Body.WorldMatrixWithScale.Translation);
            component.Draw(0f);
        });

        ReadOnlySpan<VertexPositionColorTexture> head = renderer.ExplicitQuads.Get(0);
        Vector3 second = (head[1].Position + head[2].Position) * 0.5f;
        Assert.True(Vector3.Distance(ofTheStep, second) <= 1e-4f, $"Expected the line through {ofTheStep}, got {second}.");
    }

    private static StaticModelEffectDraw Draw(Entity element) => ((StaticModelComponent)element.RootComponent!).EffectDraw!;

    private static float DrawnOpacity(TrackedScene scene, Entity element)
    {
        float opacity = 0f;
        scene.Drawn(() => opacity = Draw(element).Resolve(new LitDiffuseMaterial()).Opacity);
        return opacity;
    }

    /// <summary>
    /// A body drawn on a render clock of 15 steps per second by its host, a director on a game-driven clock of the same rate without
    /// a clock of its own (unless asked), and a frame that steps then commits, as the host does.
    /// </summary>
    internal sealed class TrackedScene
    {
        private int _step;

        public TrackedScene(bool attachBody = true, bool directorHasClock = false)
        {
            Fixture = new BaselineFixture();
            Body = Fixture.AddBody("Body", new Vector3(1f, 2f, 3f));
            Clock = Fixture.World.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds);
            Clock.AdvancesWithWorld = false;
            Director = Fixture.World.RuntimeSystems.CreateCutsceneDirector(Rate);
            if (attachBody)
            {
                Body.AttachRenderInterpolation(Clock);
            }

            if (directorHasClock)
            {
                Director.RenderInterpolationClock = Clock;
            }

            Clock.Commit();
        }

        public BaselineFixture Fixture { get; }

        public SkinnedMeshComponent Body { get; }

        public RenderInterpolationClock Clock { get; }

        public CutsceneDirector Director { get; }

        /// <summary><see cref="Frame"/>, and the bytes the step of the director and the commit allocated.</summary>
        public long FrameMeasuringTheStep()
        {
            Clock.Advance(StepSeconds);
            _step++;
            MoveBody(Body, _step);
            long start = AllocationWindow.Start();
            Director.Step();
            Clock.Commit();
            return GC.GetAllocatedBytesForCurrentThread() - start;
        }

        /// <summary>Advances the clock, moves the body, steps the director, then commits.</summary>
        public void Frame(double advance = StepSeconds)
        {
            Clock.Advance(advance);
            _step++;
            MoveBody(Body, _step);
            Director.Step();
            Clock.Commit();
        }

        public void Drawn(Action read)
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

        public VisualEffectAsset Effect(params VisualEffectElement[] elements) => Effect(1500, elements);

        public VisualEffectAsset Effect(int steps, params VisualEffectElement[] elements)
        {
            var effect = new VisualEffectAsset { Name = "tracked", DurationSeconds = steps / (double)Rate };
            effect.Elements.AddRange(elements);
            return effect;
        }

        public int Play(params VisualEffectElement[] elements)
        {
            int id = Director.PlayEffect(Effect(elements));
            Assert.True(id > 0, Director.LastEffectFailure);
            return id;
        }

        public Entity PlayOne(VisualEffectElement element)
        {
            int before = Fixture.Elements().Length;
            Play(element);
            return Fixture.Elements()[before];
        }

        public Entity PlayOneMesh(int start, int? end, EffectAnchorData anchor) => PlayOne(Mesh(start, end, anchor));

        public Entity Element(int index) => Fixture.Elements()[index];

        public VisualEffectMeshElement Mesh(int start, int? end, EffectAnchorData anchor) => new()
        {
            ModelAssetId = Fixture.ModelId,
            StartSeconds = start / (double)Rate,
            EndSeconds = end / (double?)Rate,
            Anchor = anchor,
        };

        public VisualEffectParticlesElement Particles(EffectAnchorData anchor, ParticleSimulationSpace? space = null)
        {
            var asset = new ParticleEffectAsset();
            asset.Emitters.Add(BaselineFixture.Emitter());
            if (space is { } simulationSpace)
            {
                asset.Emitters[0].Simulation.SimulationSpace = simulationSpace;
            }

            return new VisualEffectParticlesElement { ParticleAssetId = Fixture.Add(asset, "puffs"), Anchor = anchor };
        }
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private static VisualEffectTrailElement SmoothedJitteredLine() => new()
    {
        Mode = VisualEffectTrailMode.Line,
        SegmentLifetimeSeconds = 100.0,
        MinVertexDistance = 0f,
        // More than the body moves in a step.
        Jitter = 2f,
        JitterIntervalSeconds = 1f / Rate,
        Smoothing = new RibbonSmoothing { MaxSegmentLength = 100f },
        Anchor = new EffectAnchorData { Target = "Body" },
    };

    private static (TrackedScene Scene, EffectTrailComponent Component, ParticleRendererComponent Renderer) DrawnSmoothedLine()
    {
        var scene = new TrackedScene();
        var renderer = new ParticleRendererComponent(scene.Fixture.Game);
        var component = (EffectTrailComponent)scene.PlayOne(SmoothedJitteredLine()).RootComponent!;
        scene.Fixture.World.SetCurrentRenderFrame(new RenderFrame(Matrix.Identity, Matrix.Identity, new Vector3(0f, 10f, 0f), new Rectangle(0, 0, 64, 64)));
        scene.Frame();
        scene.Frame();
        scene.Frame();
        return (scene, component, renderer);
    }

    private static Vector3[] CornersOf(ParticleRendererComponent renderer)
        => Enumerable.Range(0, renderer.ExplicitQuads.Count)
            .SelectMany(quad => renderer.ExplicitQuads.Get(quad).ToArray().Select(corner => corner.Position)).ToArray();

    // T-3, between two steps: a head that has just left the place of the step opens no piece of ribbon to the side.
    [Fact]
    public void ASmoothedJitteredLine_BetweenTwoSteps_HasAHeadStretchNoLongerThanTheWayOfTheHead()
    {
        (TrackedScene scene, EffectTrailComponent component, ParticleRendererComponent renderer) = DrawnSmoothedLine();
        Vector3 ofTheStep = default;
        scene.Drawn(() => ofTheStep = scene.Body.WorldMatrixWithScale.Translation);
        scene.Clock.Advance(StepSeconds / 20d);

        Vector3 followed = default;
        scene.Drawn(() =>
        {
            followed = scene.Body.WorldMatrixWithScale.Translation;
            component.Draw(0f);
        });

        float way = Vector3.Distance(ofTheStep, followed);
        Assert.True(way > 0f);
        ReadOnlySpan<VertexPositionColorTexture> head = renderer.ExplicitQuads.Get(0);
        float stretch = Vector3.Distance((head[0].Position + head[3].Position) * 0.5f, (head[1].Position + head[2].Position) * 0.5f);
        Assert.True(stretch <= 2f * way, $"{stretch} m for a head {way} m away");
    }

    // The host pauses: no step, and the render clock does not advance.
    [Fact]
    public void ASmoothedJitteredLine_OnARenderClock_DrawsTheSameCurveWhilePaused()
    {
        (TrackedScene scene, EffectTrailComponent component, ParticleRendererComponent renderer) = DrawnSmoothedLine();
        scene.Clock.Advance(StepSeconds / 2d);
        scene.Drawn(() => component.Draw(0f));
        Vector3[] before = CornersOf(renderer);
        Assert.NotEmpty(before);

        for (int frame = 0; frame < 5; frame++)
        {
            scene.Clock.Advance(0d);
            renderer.ClearSubmissions();
            scene.Drawn(() => component.Draw(0f));
            Assert.Equal(before, CornersOf(renderer));
        }
    }

    [Fact]
    public void ASmoothedLine_WithAMovingHeadOnARenderClock_FollowsIt_AndDrawsWithoutAllocating()
    {
        (TrackedScene scene, EffectTrailComponent component, ParticleRendererComponent renderer) = DrawnSmoothedLine();
        Action draw = () => component.Draw(0f);
        long allocated = 0;
        Vector3 previous = default;
        for (int frame = 0; frame < 40; frame++)
        {
            long stepBytes = scene.FrameMeasuringTheStep();
            scene.Clock.Advance(StepSeconds / 2d);
            renderer.ClearSubmissions();
            scene.Clock.OpenRenderScope();
            long start = AllocationWindow.Start();
            draw();
            long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
            Vector3 followed = scene.Body.WorldMatrixWithScale.Translation;
            scene.Clock.CloseRenderScope();
            // The first frames warm the code up.
            allocated += frame < 20 ? 0 : stepBytes + bytes;

            Assert.NotEqual(previous, followed);
            previous = followed;
            // The head is on what it follows (ADR-0409), whatever the jitter.
            ReadOnlySpan<VertexPositionColorTexture> head = renderer.ExplicitQuads.Get(0);
            Assert.InRange(Vector3.Distance(followed, (head[0].Position + head[3].Position) * 0.5f), 0f, 1e-4f);
        }

        Assert.Equal(0, allocated);
    }
}
