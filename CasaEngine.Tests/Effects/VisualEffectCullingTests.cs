using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The place an element of an effect has in the spatial index, which decides the views that draw it.</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static readonly Vector3 Far = new(500f, 0f, 500f);

    // From ten metres, looking away from the origin of the world.
    private static RenderFrame ViewOf(Vector3 point) => ViewFrom(point - new Vector3(10f, 0f, 0f), point, Vector3.Up);

    private static bool IsDrawn(Fixture fixture, DrawProbe probe, in RenderFrame frame)
    {
        int before = probe.DrawCount;
        fixture.World.Draw(frame);
        return probe.DrawCount != before;
    }

    private static VisualEffectMeshElement QuadAt(Fixture fixture, Vector3 position)
    {
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.ModelAssetId = fixture.Add(MorphModels.Create(), "quad");
        mesh.Anchor = new EffectAnchorData { Position = position };
        return mesh;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMeshFarFromTheOrigin_IsDrawnByTheViewThatSeesIt_AndByNoOther(bool gameDriven)
    {
        var fixture = new Fixture();
        CutsceneDirector director = gameDriven ? fixture.Director() : fixture.World.RuntimeSystems.CutsceneDirector;
        Assert.True(director.PlayEffect(Effect(10.0, QuadAt(fixture, Far))) > 0, director.LastEffectFailure);
        var probe = new DrawProbe();
        Assert.Single(fixture.Elements()).RootComponent!.AddChildComponent(probe);

        for (int step = 0; step < 3; step++)
        {
            // From its first picture on.
            Assert.True(IsDrawn(fixture, probe, ViewOf(Far)), $"not drawn at the step {step}");
            Assert.False(IsDrawn(fixture, probe, ViewFrom(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up)), $"drawn at the origin at the step {step}");
            fixture.World.Update(1f / Rate);
            if (gameDriven)
            {
                director.Step();
            }
        }
    }

    // True when the spatial index has the entity at this point, half a metre around.
    private static bool IsFoundAt(Framework.Scene.World.World world, Entity entity, Vector3 point)
    {
        var found = new List<Entity>();
        world.QueryEntities(new BoundingBox(point - new Vector3(0.5f), point + new Vector3(0.5f)), found);
        return found.Contains(entity);
    }

    [Theory]
    [InlineData("mesh")]
    [InlineData("particles")]
    [InlineData("trail")]
    public void AnElementThatFollows_IsFoundWhereItIs_AtTheStepThatMovesIt(string kind)
    {
        var fixture = new Fixture();
        Entity actor = fixture.EnterRoot("Actor", new TransformComponent { LocalPosition = Far });
        VisualEffectElement element = FollowingElement(fixture, kind);

        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, element)) > 0, director.LastEffectFailure);
        Entity entity = Assert.Single(fixture.Elements());
        if (kind != "trail")
        {
            // A trail has no segment before its second sample.
            Assert.True(IsFoundAt(fixture.World, entity, Far));
            Assert.False(IsFoundAt(fixture.World, entity, Vector3.Zero));
        }

        Vector3 before = Far;
        for (int step = 1; step <= 4; step++)
        {
            Vector3 now = Far + new Vector3(0f, 0f, 40f * step);
            fixture.World.Update(1f / Rate);
            actor.RootComponent!.LocalPosition = now;
            director.Step();
            Assert.True(IsFoundAt(fixture.World, entity, now), $"late at the step {step}");
            if (kind == "mesh")
            {
                Assert.False(IsFoundAt(fixture.World, entity, before), $"left behind at the step {step}");
            }

            before = now;
        }
    }

    private static VisualEffectElement FollowingElement(Fixture fixture, string kind)
    {
        var anchor = new EffectAnchorData { Target = "Actor", Follow = true };
        switch (kind)
        {
            case "mesh":
                VisualEffectMeshElement mesh = QuadAt(fixture, Vector3.Zero);
                mesh.Anchor = anchor;
                return mesh;
            case "particles":
                VisualEffectParticlesElement particles = fixture.Particles(new ParticleEmitterDefinition { Modules = { new RateModule() } });
                particles.Anchor = anchor;
                return particles;
            default:
                return new VisualEffectTrailElement { Anchor = anchor, Tip = Vector3.Up, SegmentLifetimeSeconds = 2f, MaxSamples = 16 };
        }
    }

    [Fact]
    public void AnElementOnAPath_IsFoundAlongIt()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = QuadAt(fixture, Far);
        mesh.EndSeconds = 2.0;
        mesh.EndAnchor = new EffectAnchorData { Position = Far + new Vector3(0f, 0f, 80f) };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        Entity entity = Assert.Single(fixture.Elements());

        for (int step = 0; step < 8; step++)
        {
            Vector3 place = entity.RootComponent!.Position;
            Assert.Equal(500f + (10f * step), place.Z, 3);
            Assert.True(IsFoundAt(fixture.World, entity, place), $"step {step}");
            Assert.False(IsFoundAt(fixture.World, entity, place + new Vector3(0f, 0f, 5f)), $"step {step}");
            director.Step();
        }
    }

    [Fact]
    public void AMorph_IsFoundOverAllTheShapesOfItsClip()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = QuadAt(fixture, Far);
        mesh.Morph = new VisualEffectMeshMorph { Clip = MorphModels.Slide };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        Entity entity = Assert.Single(fixture.Elements());

        // The quad slides over thirty metres, from the first picture on.
        Assert.True(IsFoundAt(fixture.World, entity, Far));
        Assert.True(IsFoundAt(fixture.World, entity, Far + new Vector3(30f, 0f, 0f)));
        Assert.False(IsFoundAt(fixture.World, entity, Far + new Vector3(33f, 0f, 0f)));
        Assert.False(IsFoundAt(fixture.World, entity, Vector3.Zero));
    }

    [Fact]
    public void AMeshThatFacesTheCamera_IsFoundInEveryOrientation()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, FacingMesh(fixture, CameraFacingMode.CameraPlane, Far))) > 0, director.LastEffectFailure);
        Entity entity = Assert.Single(fixture.Elements());

        // The quad has no depth of its own, a view that looks along X gives it one.
        Assert.True(IsFoundAt(fixture.World, entity, Far + new Vector3(0f, 0f, 1.4f)));
        Assert.True(IsFoundAt(fixture.World, entity, Far + new Vector3(1.4f, 0f, 0f)));
        Assert.False(IsFoundAt(fixture.World, entity, Far + new Vector3(0f, 0f, 3f)));
    }

    [Fact]
    public void AMeshOfTheBackground_IsDrawnWhereTheOriginIsNotSeen()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = QuadAt(fixture, Far);
        mesh.RenderLayer = MeshRenderLayer.Background;
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        var probe = new DrawProbe();
        Assert.Single(fixture.Elements()).RootComponent!.AddChildComponent(probe);

        Assert.True(IsDrawn(fixture, probe, ViewOf(Far)));
        Assert.False(IsDrawn(fixture, probe, ViewFrom(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up)));
    }

    // The camera looks along -Z and the sun shines the same way: what stands behind the camera is asked for its casters. The material of an
    // effect refuses the shadow afterwards, but the question must be asked where the element is.
    [Fact]
    public void AMovingMeshBehindTheCamera_IsAShadowCandidateWhereItIs()
    {
        var fixture = new Fixture();
        Vector3 behind = Far + new Vector3(0f, 5f, 20f);
        Entity actor = fixture.EnterRoot("Actor", new TransformComponent { LocalPosition = behind });
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, FollowingElement(fixture, "mesh"))) > 0, director.LastEffectFailure);
        var probe = new DrawProbe();
        Assert.Single(fixture.Elements()).RootComponent!.AddChildComponent(probe);

        for (int step = 1; step <= 3; step++)
        {
            fixture.World.Update(1f / Rate);
            Vector3 move = new(200f * step, 0f, 0f);
            actor.RootComponent!.LocalPosition = behind + move;
            director.Step();

            Assert.Equal((0, 1), DrawnAndCast(Far + move));
            Assert.Equal((0, 0), DrawnAndCast(Far + move - new Vector3(200f, 0f, 0f)));
            Assert.Equal((0, 0), DrawnAndCast(Vector3.Zero));
        }

        (int Drawn, int Cast) DrawnAndCast(Vector3 eye)
        {
            var lighting = new LightingContext();
            lighting.AddDirectionalLight(new DirectionalLight(new Vector3(0f, -1f, -1f), Vector3.One, Vector3.One, 1f, true));
            var frame = new RenderFrame(
                Matrix.CreateLookAt(eye, eye - Vector3.UnitZ, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, 1f, 1f, 100f),
                eye,
                new Rectangle(0, 0, 64, 64),
                default,
                lighting,
                new ShadowSettings { Enabled = true, MaxDistance = 50f, LightDistance = 80f, ViewWidth = 100f, ViewHeight = 100f });
            (int drawn, int cast) = (probe.DrawCount, probe.CasterCount);
            fixture.World.Draw(frame);
            return (probe.DrawCount - drawn, probe.CasterCount - cast);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void AMeshAnchoredToAChildEntity_IsWhereTheChildIsDrawn_WhenOnlyTheParentMovesTurnsAndScales(bool gameDriven, bool inheritRotation)
    {
        var fixture = new Fixture();
        var parentRoot = new TransformComponent { LocalPosition = Far };
        var parent = new Entity { Name = "Parent", RootComponent = parentRoot };
        var childRoot = new TransformComponent { LocalPosition = new Vector3(10f, 0f, 0f) };
        parent.AddChild(new Entity { Name = "Child", RootComponent = childRoot });
        fixture.World.AddRuntimeEntityImmediate(parent);
        CutsceneDirector director = gameDriven ? fixture.Director() : fixture.World.RuntimeSystems.CutsceneDirector;
        VisualEffectMeshElement mesh = QuadAt(fixture, Vector3.Zero);
        mesh.Anchor = new EffectAnchorData { Target = "Parent", ChildPath = "Child", InheritBoneRotation = inheritRotation, Follow = true };
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        Entity entity = Assert.Single(fixture.Elements());
        var probe = new DrawProbe();
        entity.RootComponent!.AddChildComponent(probe);
        Check(Far + new Vector3(10f, 0f, 0f));

        // Only the parent changes: the local transform of the child stays the same.
        parentRoot.LocalPosition = Far + new Vector3(0f, 0f, 300f);
        Step(Far + new Vector3(10f, 0f, 300f));
        parentRoot.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        Step(Far + new Vector3(0f, 0f, 290f));
        parentRoot.LocalScale = new Vector3(4f);
        Step(Far + new Vector3(0f, 0f, 260f));

        // The three at once, with a scale of its own for each axis.
        parentRoot.LocalPosition = Far;
        parentRoot.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.Pi);
        parentRoot.LocalScale = new Vector3(2f, 3f, 5f);
        childRoot.LocalPosition = new Vector3(10f, 1f, 2f);
        Step(Far + new Vector3(-20f, 3f, -10f));

        void Step(Vector3 expected)
        {
            fixture.World.Update(1f / Rate);
            if (gameDriven)
            {
                director.Step();
            }

            Check(expected);
        }

        void Check(Vector3 expected)
        {
            AssertNear(expected, childRoot.WorldMatrixWithScale.Translation, 1e-3f);
            AssertNear(expected, entity.RootComponent!.WorldMatrixWithScale.Translation, 1e-3f);
            Assert.True(IsFoundAt(fixture.World, entity, expected));
            Assert.True(IsDrawn(fixture, probe, ViewOf(expected)));
            Assert.False(IsFoundAt(fixture.World, entity, Vector3.Zero));
            Assert.False(IsDrawn(fixture, probe, ViewFrom(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up)));
        }
    }

    // A mirror, or no size on an axis, of the parent places the child elsewhere: the element is found there.
    [Theory]
    [InlineData(-2f, 3f, 1f, false)]
    [InlineData(-2f, 3f, 1f, true)]
    [InlineData(0f, 1f, 1f, false)]
    [InlineData(0f, 0f, 0f, false)]
    public void AMeshUnderAMirroredOrFlatParent_IsFoundWhereTheChildIs(float x, float y, float z, bool gameDriven)
    {
        var fixture = new Fixture();
        var parentRoot = new TransformComponent { LocalPosition = Far, LocalScale = new Vector3(x, y, z) };
        var parent = new Entity { Name = "Parent", RootComponent = parentRoot };
        parent.AddChild(new Entity { Name = "Child", RootComponent = new TransformComponent { LocalPosition = new Vector3(10f, 20f, 30f) } });
        fixture.World.AddRuntimeEntityImmediate(parent);
        CutsceneDirector director = gameDriven ? fixture.Director() : fixture.World.RuntimeSystems.CutsceneDirector;
        VisualEffectMeshElement mesh = QuadAt(fixture, Vector3.Zero);
        mesh.Anchor = new EffectAnchorData { Target = "Parent", ChildPath = "Child", Follow = true };
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        Entity entity = Assert.Single(fixture.Elements());
        for (int step = 0; step < 3; step++)
        {
            Vector3 child = parentRoot.LocalPosition + new Vector3(10f * x, 20f * y, 30f * z);
            AssertNear(child, entity.RootComponent!.WorldMatrixWithScale.Translation, 1e-3f);
            Assert.True(IsFoundAt(fixture.World, entity, child), $"step {step}");
            parentRoot.LocalPosition += new Vector3(0f, 0f, 200f);
            fixture.World.Update(1f / Rate);
            if (gameDriven)
            {
                director.Step();
            }
        }
    }

    // Turned and moved parents without a scale: the element has the place a sound has, to the bit.
    [Fact]
    public void WithoutAScaledParent_TheElementHasThePlaceOfTheSound_ToTheBit()
    {
        var random = new Random(11);
        for (int draw = 0; draw < 200; draw++)
        {
            var fixture = new Fixture();
            var parent = new Entity { Name = "Parent", RootComponent = Root() };
            var child = new Entity { Name = "Child", RootComponent = Root() };
            child.RootComponent!.LocalScale = new Vector3(1f + random.NextSingle());
            parent.AddChild(child);
            fixture.World.AddRuntimeEntityImmediate(parent);
            VisualEffectMeshElement mesh = QuadAt(fixture, Vector3.Zero);
            mesh.Anchor = draw % 2 == 0
                ? new EffectAnchorData { Target = "Parent", ChildPath = "Child", Follow = true }
                : new EffectAnchorData { Target = "Parent", Follow = true };
            CutsceneDirector director = fixture.Director();
            Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);

            Assert.True(CutsceneActionCoroutineFactory.TryGetSoundSourcePosition(
                new CutsceneActionCoroutineFactory.SoundSource(draw % 2 == 0 ? child : parent, null, null, -1), out var heard));
            Vector3 element = Assert.Single(fixture.Elements()).RootComponent!.LocalPosition;
            Assert.Equal(
                (BitConverter.SingleToInt32Bits(heard.X), BitConverter.SingleToInt32Bits(heard.Y), BitConverter.SingleToInt32Bits(heard.Z)),
                (BitConverter.SingleToInt32Bits(element.X), BitConverter.SingleToInt32Bits(element.Y), BitConverter.SingleToInt32Bits(element.Z)));
        }

        TransformComponent Root() => new()
        {
            LocalPosition = new Vector3(random.NextSingle() * 1000f, random.NextSingle() * 1000f, random.NextSingle() * 1000f),
            LocalOrientation = Quaternion.CreateFromYawPitchRoll(random.NextSingle() * 6f, random.NextSingle() * 6f, random.NextSingle() * 6f),
        };
    }

    // The sound of the same child keeps its place, without the scale of the parents (ADR-0432).
    [Fact]
    public void ASoundOnAChildEntity_KeepsThePlaceWithoutTheScaleOfTheParent()
    {
        var parent = new Entity { Name = "Parent", RootComponent = new TransformComponent { LocalPosition = Far, LocalScale = new Vector3(4f) } };
        var child = new Entity { Name = "Child", RootComponent = new TransformComponent { LocalPosition = new Vector3(10f, 0f, 0f) } };
        parent.AddChild(child);

        Assert.True(CutsceneActionCoroutineFactory.TryGetSoundSourcePosition(new CutsceneActionCoroutineFactory.SoundSource(child, null, null, -1), out var heard));
        Assert.Equal(new System.Numerics.Vector3(510f, 0f, 500f), heard);
    }

    [Fact]
    public void ATurnedMesh_IsFoundWhereItsCornersAre()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = QuadAt(fixture, Far);
        mesh.RotationDegrees = new Vector3(0f, 90f, 0f);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);

        BoundingBox box = Assert.Single(fixture.Elements()).GetBoundingBox();
        AssertNear(Far + new Vector3(0f, -1f, -1f), box.Min, 1e-3f);
        AssertNear(Far + new Vector3(0f, 1f, 1f), box.Max, 1e-3f);
    }

    // The world is two hundred kilometres wide to begin with: an element that leaves it makes the index grow.
    [Fact]
    public void AnElementOutsideTheFirstBoundsOfTheWorld_IsFound()
    {
        var fixture = new Fixture();
        Vector3 outside = new(150000f, 0f, -350000f);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, QuadAt(fixture, outside))) > 0, director.LastEffectFailure);
        Assert.True(IsFoundAt(fixture.World, Assert.Single(fixture.Elements()), outside));
    }

    [Fact]
    public void ManyMovingMeshes_AreMovedInTheIndex_WithoutAllocating()
    {
        var fixture = new Fixture();
        Entity actor = fixture.EnterRoot("Actor", new TransformComponent { LocalPosition = Far });
        var elements = new VisualEffectElement[200];
        for (int index = 0; index < elements.Length; index++)
        {
            VisualEffectMeshElement mesh = QuadAt(fixture, Vector3.Zero);
            mesh.Anchor = new EffectAnchorData { Target = "Actor", Follow = true, Offset = new Vector3(index, 0f, 0f) };
            elements[index] = mesh;
        }

        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(1000.0, elements)) > 0, director.LastEffectFailure);
        Run(20);
        long before = AllocationWindow.Start();
        Run(40);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Run(int steps)
        {
            for (int step = 0; step < steps; step++)
            {
                actor.RootComponent!.LocalPosition = Far + new Vector3(0f, 0f, step % 7);
                director.Step();
            }
        }
    }
}

/// <summary>The spatial index and the render clock: an element is found everywhere it is drawn between two steps (ADR-0378).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectCullingRenderClockTests
{
    private const double StepSeconds = 1d / 15d;

    [Theory]
    [InlineData("mesh")]
    [InlineData("particles")]
    public void AnElementIsFound_WhereItIsDrawn_BetweenItsSteps(string kind)
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        var runner = new Entity { Name = "Runner", RootComponent = new TransformComponent { LocalPosition = new Vector3(500f, 0f, 0f) } };
        scene.Fixture.World.AddRuntimeEntityImmediate(runner);
        runner.RootComponent!.AttachRenderInterpolation(scene.Clock);
        var anchor = new EffectAnchorData { Target = "Runner", Follow = true };
        Entity entity = scene.PlayOne(kind == "mesh" ? scene.Mesh(0, null, anchor) : scene.Particles(anchor, ParticleSimulationSpace.Local));

        scene.Clock.Advance(StepSeconds);
        for (int step = 1; step <= 5; step++)
        {
            runner.RootComponent.LocalPosition = new Vector3(500f, 0f, 30f * step);
            scene.Frame(advance: 0d);
            Assert.False(Found(Vector3.Zero), $"found at the origin at the step {step}");
            for (int part = 0; part <= 4; part++)
            {
                // The element is not shown before the end of the interval of its first step.
                if (step == 1 && part < 4)
                {
                    scene.Clock.Advance(StepSeconds / 4d);
                    continue;
                }

                Vector3 drawn = default;
                scene.Drawn(() => drawn = entity.RootComponent!.WorldMatrixWithScale.Translation);
                Assert.True(Found(drawn), $"not found at {drawn}, step {step}, part {part}");
                scene.Clock.Advance(part < 4 ? StepSeconds / 4d : 0d);
            }

            Assert.True(scene.Clock.Alpha > 0.99f);
        }

        // Still, the element is found at its place only.
        for (int step = 0; step < 3; step++)
        {
            scene.Frame();
        }

        Assert.True(Found(new Vector3(500f, 0f, 150f)));
        Assert.False(Found(new Vector3(500f, 0f, 135f)));

        bool Found(Vector3 point)
        {
            var found = new List<Entity>();
            scene.Fixture.World.QueryEntities(new BoundingBox(point - new Vector3(0.6f), point + new Vector3(0.6f)), found);
            return found.Contains(entity);
        }
    }

    [Theory]
    [InlineData("mesh")]
    [InlineData("particles")]
    public void AnElementOnAChildEntity_IsDrawnWithTheChild_UnderAScaledAndTurnedParent(string kind)
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        var parentRoot = new TransformComponent
        {
            LocalPosition = new Vector3(500f, 0f, 0f),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2),
            LocalScale = new Vector3(4f),
        };
        var childRoot = new TransformComponent { LocalPosition = new Vector3(10f, 0f, 0f) };
        var parent = new Entity { Name = "Parent", RootComponent = parentRoot };
        parent.AddChild(new Entity { Name = "Child", RootComponent = childRoot });
        scene.Fixture.World.AddRuntimeEntityImmediate(parent);
        parentRoot.AttachRenderInterpolation(scene.Clock);
        var anchor = new EffectAnchorData { Target = "Parent", ChildPath = "Child", Follow = true };
        Entity entity = scene.PlayOne(kind == "mesh" ? scene.Mesh(0, null, anchor) : scene.Particles(anchor, ParticleSimulationSpace.Local));

        for (int step = 1; step <= 5; step++)
        {
            parentRoot.LocalPosition = new Vector3(500f, 0f, 30f * step);
            scene.Frame(advance: step == 1 ? StepSeconds : 0d);
            for (int part = 0; part < 4; part++)
            {
                scene.Clock.Advance(StepSeconds / 4d);

                // The element is not shown before the end of the interval of its first step.
                if (step == 1)
                {
                    continue;
                }

                Vector3 child = default;
                Vector3 element = default;
                scene.Drawn(() =>
                {
                    child = childRoot.WorldMatrixWithScale.Translation;
                    element = entity.RootComponent!.WorldMatrixWithScale.Translation;
                });
                Assert.True(Vector3.Distance(child, element) < 1e-3f, $"child at {child}, element at {element}, step {step}, part {part}");
                var found = new List<Entity>();
                scene.Fixture.World.QueryEntities(new BoundingBox(child - new Vector3(0.6f), child + new Vector3(0.6f)), found);
                Assert.Contains(entity, found);
            }
        }
    }

    // ---- The world updated at each picture ---------------------------------------------------------------------

    // The frame loop of a game: sixty pictures a second, a world update at each one, a step and its commit at every fourth one.
    [Theory]
    [InlineData("mesh")]
    [InlineData("particles")]
    [InlineData("trail")]
    public void AnElementIsFound_WhereItIsDrawn_WhenTheWorldIsUpdatedAtEachPicture(string kind)
    {
        var moving = new MovingScene(kind);
        int points = 0;
        for (int picture = 0; picture < 48; picture++)
        {
            moving.World.Update(1f / 60f);
            moving.Clock.Advance(StepSeconds / 4d);
            if (picture % 4 == 0)
            {
                moving.Step(advance: 0d);
            }

            points += moving.AssertFoundWhereDrawn($"picture {picture}");
        }

        Assert.True(points >= 40, $"{points} points drawn");
    }

    // ---- A commit before the drawing reached the step before ----------------------------------------------------

    [Theory]
    [InlineData("mesh", 0, false)]
    [InlineData("mesh", 0, true)]
    [InlineData("mesh", 4, false)]
    [InlineData("particles", 0, false)]
    [InlineData("particles", 4, false)]
    [InlineData("trail", 0, false)]
    public void AfterACommitAheadOfTheDrawing_AnElementIsFound_FromThePlaceItIsDrawnOnFrom(string kind, int hiddenSteps, bool shrinks)
    {
        var tracks = new List<VisualEffectPropertyTrack>();
        if (hiddenSteps > 0)
        {
            tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible,
                VisualEffectRenderClockBaselineTests.BaselineFixture.Boolean((0.0, false), (hiddenSteps * StepSeconds, true))));
        }

        if (shrinks)
        {
            tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale,
                VisualEffectRenderClockBaselineTests.BaselineFixture.Number(EffectTrackInterpolation.Step, (0.0, 200f), (4 * StepSeconds, 1f))));
        }

        var moving = new MovingScene(kind, tracks);
        for (int step = 1; step <= 4; step++)
        {
            moving.Step(StepSeconds);
        }

        int points = 0;
        for (int early = 0; early < 3; early++)
        {
            // Half of the interval was drawn: the element goes on from half way.
            moving.Step(moving.Clock.IntervalSeconds / 2d);
            Assert.Equal(0f, moving.Clock.Alpha);
            points += moving.AssertFoundWhereDrawn($"commit {early}");
        }

        Assert.True(points > 0);
    }

    [Fact]
    public void ABornElement_IsNotStretchedFromWhereItWaited()
    {
        var moving = new MovingScene("mesh", start: 2);
        for (int step = 1; step <= 5; step++)
        {
            moving.Step(step == 1 ? StepSeconds : moving.Clock.IntervalSeconds / 2d);
            if (step == 1)
            {
                continue;
            }

            Assert.False(moving.IsFound(Vector3.Zero), $"step {step}");
            Assert.False(moving.IsFound(new Vector3(250f, 0f, 30f)), $"step {step}");
        }

        Assert.True(moving.AssertFoundWhereDrawn("the last step") > 0);
    }

    // ---- Particles less spread at the next step ----------------------------------------------------------------

    // A wide shell of particles is born, then dies, while the element advances: those of the step before are carried to the place of the step after.
    [Theory]
    [InlineData(ParticleSimulationSpace.Local, null, false)]
    [InlineData(ParticleSimulationSpace.Local, 0, false)]
    [InlineData(ParticleSimulationSpace.Local, 1, false)]
    [InlineData(ParticleSimulationSpace.Local, null, true)]
    [InlineData(ParticleSimulationSpace.Local, 0, true)]
    [InlineData(ParticleSimulationSpace.Local, 1, true)]
    [InlineData(ParticleSimulationSpace.World, null, false)]
    [InlineData(ParticleSimulationSpace.World, 0, false)]
    [InlineData(ParticleSimulationSpace.World, 1, false)]
    public void WideParticlesBornAndDead_AreFoundWhereTheyAreDrawn(ParticleSimulationSpace space, int? earlyAfter, bool grows)
    {
        // Growing, the root carries the particles of the step before farther from its place too.
        var moving = new MovingScene("shell", grows ? [ScaleTrack(step => new Vector3(1f + step / 4f))] : null, space: space);
        float outside = 0f;
        int most = 0;
        int least = int.MaxValue;
        for (int step = 1; step <= 12; step++)
        {
            // Pictures at each quarter of the interval; the next step comes at its end, or at its half after one step in two.
            moving.Step(moving.Clock.IntervalSeconds / 4d);
            int parts = step % 2 == earlyAfter ? 2 : 4;
            for (int part = 0; part < parts; part++)
            {
                moving.Clock.Advance(part == 0 ? 0d : moving.Clock.IntervalSeconds / 4d);
                List<Vector3> points = moving.DrawnPoints();
                if (step > 2)
                {
                    most = Math.Max(most, points.Count);
                    least = Math.Min(least, points.Count);
                }

                foreach (Vector3 point in points)
                {
                    outside = Math.Max(outside, moving.DistanceOutside(point));
                }
            }
        }

        Assert.True(most > 60 && least < 30, $"the shell never died: from {most} to {least} particles");
        Assert.True(outside < 0.01f, $"a particle is drawn {outside} m out of the box of its element");
    }

    // ---- A scale without a volume ------------------------------------------------------------------------------

    public static TheoryData<string, string, string> FlatScales()
    {
        var data = new TheoryData<string, string, string>();
        foreach (string kind in new[] { "mesh", "particles", "trail" })
        {
            foreach (string scale in new[] { "one axis at zero", "three axes at zero", "from 0 to 1 and back", "one axis from 0 to 1 and back", "negative", "turned over", "through zero" })
            {
                foreach (string clock in new[] { "render", "game", "world" })
                {
                    data.Add(kind, scale, clock);
                }
            }
        }

        return data;
    }

    private static Vector3 ScaleAt(string scale, int step) => scale switch
    {
        "one axis at zero" => new Vector3(1f, 0f, 1f),
        "three axes at zero" => Vector3.Zero,
        "from 0 to 1 and back" => step is >= 4 and < 8 ? Vector3.One : Vector3.Zero,
        "one axis from 0 to 1 and back" => step is >= 4 and < 8 ? Vector3.One : new Vector3(1f, 0f, 1f),
        "negative" => new Vector3(-2f, -1f, 1f),
        "turned over" => step is >= 4 and < 8 ? new Vector3(-1f) : Vector3.One,
        "through zero" => new Vector3((6 - step) / 5f),
        _ => throw new ArgumentOutOfRangeException(nameof(scale)),
    };

    // A new value at each step, as a track would give it. The trail has no scale of its own: its target has it.
    private static VisualEffectPropertyTrack ScaleTrack(Func<int, Vector3> scaleAt)
    {
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Step);
        for (int step = 0; step <= 12; step++)
        {
            track.AddVectorKey(step * StepSeconds, scaleAt(step));
        }

        return new VisualEffectPropertyTrack(VisualEffectProperty.Scale, track);
    }

    [Theory]
    [MemberData(nameof(FlatScales))]
    public void AnElementWithoutAVolume_IsFoundWhereItIsDrawn(string kind, string scale, string clock)
    {
        bool trail = kind == "trail";
        var moving = new MovingScene(kind, trail ? null : [ScaleTrack(step => ScaleAt(scale, step))], clock: clock,
            runnerScale: trail ? step => ScaleAt(scale, step) : null);
        int points = 0;
        for (int step = 1; step <= 12; step++)
        {
            string when = $"step {step}";
            if (clock != "render")
            {
                moving.StepLogic(clock);
                points += moving.AssertFoundWhereDrawn(when);
                AssertSmall(when);
                continue;
            }

            // Pictures at each quarter of the interval, with a world update; one step in three comes at the half of the interval.
            moving.Step(moving.Clock.IntervalSeconds / 4d);
            int parts = step % 3 == 0 ? 2 : 4;
            for (int part = 0; part < parts; part++)
            {
                moving.Clock.Advance(part == 0 ? 0d : moving.Clock.IntervalSeconds / 4d);
                moving.World.Update(1f / 60f);
                points += moving.AssertFoundWhereDrawn($"{when}, part {part}");
                AssertSmall($"{when}, part {part}");
            }
        }

        // A trail leaves nothing while the frame of its target is flat.
        Assert.True(points > 0 || (trail && scale.EndsWith("at zero", StringComparison.Ordinal)), "never drawn");

        // Two steps of thirty metres at most, and the size of the element: not a box that reaches everywhere. A trail is as long as its
        // segments, and without one its box is around its root, which stays at the origin.
        void AssertSmall(string when)
        {
            if (trail)
            {
                return;
            }

            BoundingBox box = moving.Index.LastOf(moving.Entity);
            float size = Vector3.Distance(box.Min, box.Max);
            Assert.True(size < 80f, $"{when}: a box of {size} m, from {box.Min} to {box.Max}");
        }
    }

    // ---- What is not moved -------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnElementInTheFrameOfTheCamera_IsNeverPutInTheIndex(bool onAClock)
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene(attachBody: false, directorHasClock: onAClock);
        MovesRecorder index = MovesRecorder.Install(scene.Fixture.World);
        VisualEffectMeshElement mesh = scene.Mesh(0, null, new EffectAnchorData { Camera = new EffectCameraAnchorData { Distance = 4f } });
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, Vector3.Zero);
        track.AddVectorKey(10 * StepSeconds, new Vector3(10f, 0f, 0f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, track));
        Entity entity = scene.PlayOne(mesh);
        for (int step = 0; step < 4; step++)
        {
            scene.Frame();
        }

        Assert.Equal(0, index.CountOf(entity));
        var found = new List<Entity>();
        scene.Fixture.World.QueryEntities(new BoundingBox(new Vector3(-1000f), new Vector3(1000f)), found);
        Assert.DoesNotContain(entity, found);
    }

    [Fact]
    public void AStillElement_IsMovedInTheIndexOnce()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene(attachBody: false);
        MovesRecorder index = MovesRecorder.Install(scene.Fixture.World);
        Entity entity = scene.PlayOne(scene.Mesh(0, null, new EffectAnchorData { Position = new Vector3(500f, 0f, 0f) }));
        for (int step = 0; step < 4; step++)
        {
            scene.Frame();
        }

        Assert.Equal(1, index.CountOf(entity));
    }

    [Theory]
    [InlineData("mesh")]
    [InlineData("particles")]
    public void AnElementHiddenAtBothSteps_IsNotMoved_AndIsFoundWhenItComesBack(string kind)
    {
        // Hidden at the steps 3, 4 and 5.
        var moving = new MovingScene(kind,
        [
            new VisualEffectPropertyTrack(VisualEffectProperty.Visible,
                VisualEffectRenderClockBaselineTests.BaselineFixture.Boolean((0.0, true), (3 * StepSeconds, false), (6 * StepSeconds, true))),
        ]);
        int before = 0;
        for (int step = 1; step <= 8; step++)
        {
            moving.Step(StepSeconds);
            moving.World.Update(1f / 60f);
            if (step is 4 or 5)
            {
                Assert.Equal(before, moving.Index.CountOf(moving.Entity));
            }

            before = moving.Index.CountOf(moving.Entity);
            moving.AssertFoundWhereDrawn($"step {step}");
        }

        moving.Clock.Advance(StepSeconds);
        Assert.True(moving.AssertFoundWhereDrawn("the last step") > 0);
    }

    // Without its clock, an element is drawn at its logic state: it no longer holds the box of two steps.
    [Theory]
    [InlineData("mesh")]
    [InlineData("particles")]
    [InlineData("trail")]
    public void WhenTheWorldReleasesTheClock_TheElementIsFoundAtItsLogicState(string kind)
    {
        var moving = new MovingScene(kind);
        for (int step = 1; step <= 4; step++)
        {
            moving.Step(StepSeconds);
        }

        moving.World.RuntimeSystems.ReleaseRenderInterpolationClock(moving.Clock);
        for (int step = 5; step <= 8; step++)
        {
            moving.World.Update(1f / 60f);
            moving.MoveRunner();
            moving.Scene.Director.Step();
            List<Vector3> points = moving.ReadPoints();
            Assert.NotEmpty(points);
            Assert.All(points, point => Assert.True(moving.IsFound(point), $"not found at {point}, step {step}"));
        }
    }

    // An element that follows a runner, 30 m further along Z at each step, on the clock of the runner.
    private sealed class MovingScene
    {
        private static readonly RenderFrame Frame = new(Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(1f, 1f, 0.1f, 1000f), new Vector3(0f, 0f, 10f), new Rectangle(0, 0, 64, 64));

        private readonly Entity _runner;
        private readonly Func<int, Vector3>? _runnerScale;
        private int _step;

        // The clock is "render", "game" (a director the game steps, drawn at its logic state) or "world" (the director of the world).
        public MovingScene(string kind, IEnumerable<VisualEffectPropertyTrack>? tracks = null, int start = 0,
            ParticleSimulationSpace space = ParticleSimulationSpace.Local, string clock = "render", Func<int, Vector3>? runnerScale = null)
        {
            _runnerScale = runnerScale;
            Scene = new VisualEffectRenderClockTests.TrackedScene(attachBody: false);

            // The skinned body of the scene asks the views of the game to be drawn again at each update, and this game has none.
            Scene.Body.Owner!.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);
            Index = MovesRecorder.Install(World);
            _runner = new Entity { Name = "Runner", RootComponent = new TransformComponent { LocalPosition = new Vector3(500f, 0f, 0f) } };
            World.AddRuntimeEntityImmediate(_runner);
            _runner.RootComponent!.LocalScale = runnerScale?.Invoke(0) ?? Vector3.One;
            if (clock == "render")
            {
                _runner.RootComponent.AttachRenderInterpolation(Clock);
            }

            var anchor = new EffectAnchorData { Target = "Runner", Follow = true };
            VisualEffectElement element = kind switch
            {
                "mesh" => Scene.Mesh(start, null, anchor),
                "particles" => Scene.Particles(anchor, space),
                "shell" => Shell(anchor, space),
                _ => new VisualEffectTrailElement { Anchor = anchor, Tip = Vector3.Up, SegmentLifetimeSeconds = 0.1f, MaxSamples = 16 },
            };
            element.Tracks.AddRange(tracks ?? []);
            if (clock == "world")
            {
                CutsceneDirector director = World.RuntimeSystems.CutsceneDirector;
                Assert.True(director.PlayEffect(Scene.Effect(element)) > 0, director.LastEffectFailure);
                Entity = Assert.Single(Scene.Fixture.Elements());
            }
            else
            {
                Entity = Scene.PlayOne(element);
            }

            Clock.Commit();
        }

        public VisualEffectRenderClockTests.TrackedScene Scene { get; }

        public MovesRecorder Index { get; }

        public Entity Entity { get; }

        public Framework.Scene.World.World World => Scene.Fixture.World;

        public RenderInterpolationClock Clock => Scene.Clock;

        public void MoveRunner()
        {
            _runner.RootComponent!.LocalPosition = new Vector3(500f, 0f, 30f * ++_step);
            if (_runnerScale != null)
            {
                _runner.RootComponent.LocalScale = _runnerScale(_step);
            }
        }

        /// <summary>One step of the clock of a scene that is drawn at its logic state.</summary>
        public void StepLogic(string clock)
        {
            MoveRunner();
            if (clock == "game")
            {
                Scene.Director.Step();
            }

            World.Update((float)StepSeconds);
        }

        public void Step(double advance)
        {
            MoveRunner();
            Scene.Frame(advance);
        }

        public bool IsFound(Vector3 point)
        {
            var found = new List<Entity>();
            World.QueryEntities(new BoundingBox(point - new Vector3(0.05f), point + new Vector3(0.05f)), found);
            return found.Contains(Entity);
        }

        /// <summary>How far a point is from the last box the element was given in the index.</summary>
        public float DistanceOutside(Vector3 point)
        {
            BoundingBox box = Index.LastOf(Entity);
            return Vector3.Distance(point, Vector3.Clamp(point, box.Min, box.Max));
        }

        /// <summary>Checks every point the element is drawn at, by its box and by a narrow view on it, and gives their number.</summary>
        public int AssertFoundWhereDrawn(string when)
        {
            List<Vector3> points = DrawnPoints();
            foreach (Vector3 point in points)
            {
                Assert.True(IsFound(point), $"{when}: drawn at {point}, {DistanceOutside(point)} m out of its box");
                var frustum = new BoundingFrustum(Matrix.CreateLookAt(point - new Vector3(10f, 0f, 0f), point, Vector3.Up)
                    * Matrix.CreatePerspectiveFieldOfView(0.1f, 1f, 0.1f, 100f));
                var seen = new List<Entity>();
                World.SpatialServices.WorldIndex.Query(frustum, seen);
                Assert.True(seen.Contains(Entity), $"{when}: culled from a view centred on {point}, where it is drawn");
            }

            return points.Count;
        }

        /// <summary>The points of the picture at the time of the clock: none when the element is hidden.</summary>
        public List<Vector3> DrawnPoints()
        {
            List<Vector3> points = [];
            Scene.Drawn(() => points = ReadPoints());
            return points;
        }

        public List<Vector3> ReadPoints()
        {
            var points = new List<Vector3>();
            switch (Entity.RootComponent)
            {
                case ParticleSystemComponent particles when particles.EffectRenderState is not { IsDrawnVisible: false }:
                    particles.ExtractPackets(in Frame);
                    foreach (ParticleRenderPacket packet in particles.RenderPackets)
                    {
                        points.Add(packet.Position);
                    }

                    break;
                case EffectTrailComponent trail when trail.EffectRenderState is not { IsDrawnVisible: false }:
                    if (trail.EffectRenderState is not { } state || !state.TryGetDrawnTrail(out EffectTrailDrawnState drawn))
                    {
                        drawn = trail.ReadLogic();
                    }

                    EffectTrailView view = trail.Samples.Readable(drawn.View);
                    int segments = trail.Samples.CountLivingSegments(view, drawn.Time);
                    for (int age = 0; segments > 0 && age <= segments; age++)
                    {
                        trail.Samples.Get(view, age, out Vector3 basePosition, out Vector3 tipPosition, out _);
                        points.Add(basePosition);
                        points.Add(tipPosition);
                    }

                    break;
                case StaticModelComponent mesh when mesh.EffectDraw.IsDrawn:
                    points.Add(mesh.WorldMatrixWithScale.Translation);
                    points.Add(Vector3.Transform(new Vector3(0f, 0f, -0.45f), mesh.WorldMatrixWithScale));
                    break;
            }

            return points;
        }

        // Sixty-four particles on a sphere of forty metres from the fourth step on and for some steps, and a small cloud that lasts.
        private VisualEffectParticlesElement Shell(EffectAnchorData anchor, ParticleSimulationSpace space)
        {
            VisualEffectParticlesElement element = Scene.Particles(anchor, space);
            var asset = new ParticleEffectAsset();
            ParticleEmitterDefinition cloud = VisualEffectRenderClockBaselineTests.BaselineFixture.Emitter();
            cloud.SimulationSpace = space;
            ParticleEmitterDefinition shell = VisualEffectRenderClockBaselineTests.BaselineFixture.Emitter();
            shell.SimulationSpace = space;
            shell.GetOrAddModule<RateModule>().Rate = 0f;
            shell.GetOrAddModule<BurstsModule>().Bursts.Add(new ParticleBurst { Time = 4f / 15f, CountMax = 64, CountMin = 64 });
            shell.GetOrAddModule<ShapeModule>().Radius = 40f;
            shell.GetOrAddModule<ShapeModule>().EmitFromShell = true;
            shell.FindModule<ParticleModule>().Speed = FloatRange.Constant(0f);
            shell.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(5.5f / 15f);
            asset.Emitters.Add(shell);
            asset.Emitters.Add(cloud);
            element.ParticleAssetId = Scene.Fixture.Add(asset, "shell");
            return element;
        }
    }

    // The index of a world, with the moves it was asked.
    private sealed class MovesRecorder(IWorldSpatialIndex3D index) : IWorldSpatialIndex3D
    {
        private readonly List<(Entity Entity, BoundingBox Bounds)> _moves = [];

        public static MovesRecorder Install(Framework.Scene.World.World world)
        {
            WorldSpatialServices services = world.SpatialServices;
            var recorder = new MovesRecorder(services.WorldIndex);
            typeof(Framework.Scene.World.World)
                .GetField($"<{nameof(Framework.Scene.World.World.SpatialServices)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(world, new WorldSpatialServices(recorder, services.SteeringIndex, services.NeighborhoodService));
            return recorder;
        }

        public int CountOf(Entity entity) => _moves.Count(move => ReferenceEquals(move.Entity, entity));

        public BoundingBox LastOf(Entity entity) => _moves.LastOrDefault(move => ReferenceEquals(move.Entity, entity)).Bounds;

        public int Count => index.Count;

        public void Clear() => index.Clear();

        public void Add(Entity entity, BoundingBox bounds) => index.Add(entity, bounds);

        public bool Remove(Entity entity) => index.Remove(entity);

        public bool Move(Entity entity, BoundingBox newBounds)
        {
            _moves.Add((entity, newBounds));
            return index.Move(entity, newBounds);
        }

        public void Query(BoundingFrustum frustum, List<Entity> results, Func<Entity, bool>? filter = null) => index.Query(frustum, results, filter);

        public void Query(BoundingBox bounds, List<Entity> results, Func<Entity, bool>? filter = null) => index.Query(bounds, results, filter);

        public void DebugDraw(Line3dRendererComponent line3dRendererComponent) => index.DebugDraw(line3dRendererComponent);
    }
}
