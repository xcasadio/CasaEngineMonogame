using CasaEngine.Core.Time;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// ADR-0349 with the character motion system: the game validates the step of its clock in <c>AfterStep</c>, dated by
/// <c>CurrentStepLateSeconds</c>; a teleport is drawn without interpolation; the logic does not change.
/// </summary>
public sealed class CharacterMotionRenderInterpolationTests
{
    private const float Speed = 10f;

    private sealed class Rig
    {
        public World World;
        public Entity Entity;
        public CharacterControllerComponent Controller;
        public RenderInterpolationClock Clock;
        public int StepsSeen;

        public float LogicX => Entity.RootComponent!.Position.X;

        public float DrawnX
        {
            get
            {
                Clock.OpenRenderScope();
                try
                {
                    return Entity.RootComponent!.Position.X;
                }
                finally
                {
                    Clock.CloseRenderScope();
                }
            }
        }
    }

    // A character walking along X at constant speed (no gravity, instant acceleration after a few steps).
    private static Rig CreateRig(float fixedStep, double clockStep, int commitEvery = 1, bool withClock = true)
    {
        var world = new World();
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        var controller = new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings
            {
                MaxHorizontalSpeed = Speed,
                Acceleration = 1000f,
                Deceleration = 1000f,
                Gravity = 0f,
            },
        };
        entity.AddComponent(controller);
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        world.CharacterMotion.FixedTimeStep = fixedStep;
        controller.SetMoveIntent(Vector2.UnitX);

        var rig = new Rig { World = world, Entity = entity, Controller = controller };
        if (withClock)
        {
            rig.Clock = world.RuntimeSystems.CreateRenderInterpolationClock(clockStep);
            entity.RootComponent!.AttachRenderInterpolation(rig.Clock);
            rig.Clock.Commit();
        }

        world.CharacterMotion.AfterStep += _ =>
        {
            rig.StepsSeen++;
            if (rig.Clock != null && rig.StepsSeen % commitEvery == 0)
            {
                rig.Clock.Commit(world.CharacterMotion.CurrentStepLateSeconds);
            }
        };
        return rig;
    }

    private static float FrameDelta(int frame) => (1f / 144f) * (frame % 3 == 0 ? 1.13f : frame % 3 == 1 ? 0.91f : 0.96f);

    [Fact]
    public void ACommittedClock_ChangesNeitherTheStepsNorThePositions()
    {
        var plain = CreateRig(1f / 30f, 1d / 30d, withClock: false);
        var drawn = CreateRig(1f / 30f, 1d / 30d);

        for (int frame = 1; frame <= 400; frame++)
        {
            var time = FrameTime.FromElapsedTime(FrameDelta(frame), frame);
            plain.World.Update(time);
            drawn.World.Update(time);
            _ = drawn.DrawnX;

            Assert.Equal(plain.World.CharacterMotion.ExecutedFixedStepCount, drawn.World.CharacterMotion.ExecutedFixedStepCount);
            Assert.Equal(plain.LogicX, drawn.LogicX);
        }
    }

    [Fact]
    public void CurrentStepLateSeconds_IsWhatTheAccumulatorHoldsAfterTheStep()
    {
        var rig = CreateRig(0.1f, 0.1d, withClock: false);
        var lates = new List<float>();
        rig.World.CharacterMotion.BeforeStep += _ => lates.Add(rig.World.CharacterMotion.CurrentStepLateSeconds);

        rig.World.Update(FrameTime.FromElapsedTime(0.25f, 1));
        Assert.Equal(new[] { 0.15f, 0.05f }, lates.ToArray(), new FloatComparer(1e-5f));
        Assert.Equal(0f, rig.World.CharacterMotion.CurrentStepLateSeconds);

        // Reaching the cap drops the remainder: the last step run ends the update.
        lates.Clear();
        rig.World.CharacterMotion.MaxStepsPerFrame = 4;
        rig.World.Update(FrameTime.FromElapsedTime(1f, 2));
        Assert.Equal(new[] { 0.3f, 0.2f, 0.1f, 0f }, lates.ToArray(), new FloatComparer(1e-5f));
    }

    [Fact]
    public void CurrentStepLateSeconds_IsZeroInTheVariableStepMode()
    {
        var rig = CreateRig(0f, 1d / 60d, withClock: false);
        var lates = new List<float>();
        rig.World.CharacterMotion.AfterStep += _ => lates.Add(rig.World.CharacterMotion.CurrentStepLateSeconds);

        rig.World.Update(FrameTime.FromElapsedTime(0.05f, 1));

        Assert.Equal(new[] { 0f }, lates.ToArray());
    }

    [Fact]
    public void AClockCommittedEveryOtherStep_DrawsAPositionThatMovesAtEveryFrame()
    {
        var rig = CreateRig(1f / 30f, 2d / 30d, commitEvery: 2);
        float previous = float.NaN;

        for (int frame = 1; frame <= 300; frame++)
        {
            rig.World.Update(FrameTime.FromElapsedTime(FrameDelta(frame), frame));
            float drawn = rig.DrawnX;
            if (frame > 60)
            {
                Assert.True(drawn > previous, $"Frame {frame}: drawn {drawn} after {previous}.");
            }

            previous = drawn;
        }
    }

    [Fact]
    public void StepsAt30HzUnderVariableFrames_DrawALinearMotion()
    {
        const float step = 1f / 30f;
        var rig = CreateRig(step, step);
        double frameEnd = 0d;
        double referenceTime = double.NaN;
        float referenceX = float.NaN;

        for (int frame = 1; frame <= 600; frame++)
        {
            float delta = FrameDelta(frame);
            frameEnd += delta;
            rig.World.Update(FrameTime.FromElapsedTime(delta, frame));
            float drawn = rig.DrawnX;
            if (frame == 60)
            {
                referenceTime = frameEnd;
                referenceX = drawn;
            }
            else if (frame > 60)
            {
                // At constant speed the drawn position follows the time of the frame, one step late (tolerance of T2.1,
                // over the float precision of the positions).
                double expected = referenceX + Speed * (frameEnd - referenceTime);
                Assert.Equal(expected, drawn, 1e-4d * step * Speed + 2e-5d);
            }
        }
    }

    [Fact]
    public void UnderATimeScaleOfZero_AlphaAndTheDrawnPositionAreFrozen()
    {
        var rig = CreateRig(1f / 30f, 1d / 30d);
        for (int frame = 1; frame <= 40; frame++)
        {
            rig.World.Update(FrameTime.FromElapsedTime(FrameDelta(frame), frame));
        }

        float alpha = rig.Clock.Alpha;
        float drawn = rig.DrawnX;
        for (int frame = 41; frame <= 60; frame++)
        {
            rig.World.Update(new FrameTime(0f, 1f / 144f, 0.3f, 0.3f, 0f, frame));
            Assert.Equal(alpha, rig.Clock.Alpha);
            Assert.Equal(drawn, rig.DrawnX);
        }
    }

    [Fact]
    public void WithAnImmenseFixedStep_TheDrawnPositionStopsAtTheLastStep()
    {
        var rig = CreateRig(1f / 30f, 1d / 30d);
        for (int frame = 1; frame <= 40; frame++)
        {
            rig.World.Update(FrameTime.FromElapsedTime(FrameDelta(frame), frame));
        }

        rig.World.CharacterMotion.FixedTimeStep = 1000f;
        float logic = rig.LogicX;
        for (int frame = 41; frame <= 100; frame++)
        {
            rig.World.Update(FrameTime.FromElapsedTime(FrameDelta(frame), frame));
            if (frame > 50)
            {
                Assert.Equal(1f, rig.Clock.Alpha);
                Assert.Equal(logic, rig.DrawnX);
            }
        }
    }

    [Fact]
    public void ATeleport_IsDrawnWithoutInterpolation()
    {
        const float step = 1f / 30f;
        var rig = CreateRig(step, step);
        for (int frame = 1; frame <= 40; frame++)
        {
            rig.World.Update(FrameTime.FromElapsedTime(FrameDelta(frame), frame));
        }

        rig.Controller.Teleport(new Vector3(100f, 0f, 0f));
        rig.Controller.SetMoveIntent(Vector2.UnitX);
        Assert.Equal(100f, rig.DrawnX);

        // The next frames draw from the new place on: never between the old place and the new one.
        for (int frame = 41; frame <= 60; frame++)
        {
            rig.World.Update(FrameTime.FromElapsedTime(FrameDelta(frame), frame));
            float drawn = rig.DrawnX;
            Assert.InRange(drawn, 100f, rig.LogicX);
        }
    }

    private sealed class FloatComparer(float tolerance) : IEqualityComparer<float>
    {
        public bool Equals(float x, float y) => MathF.Abs(x - y) <= tolerance;

        public int GetHashCode(float obj) => 0;
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
