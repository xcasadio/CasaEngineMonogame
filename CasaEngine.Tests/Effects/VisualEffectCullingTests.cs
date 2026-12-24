using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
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
                VisualEffectParticlesElement particles = fixture.Particles(new ParticleEmitterDefinition());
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
}
