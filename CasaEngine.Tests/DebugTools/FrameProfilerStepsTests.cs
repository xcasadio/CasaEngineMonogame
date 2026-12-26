using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The steps one frame of a game marks in its frame recorder (ADR-0506).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class FrameProfilerStepsTests
{
    private sealed class ThrowingComponent : EntityComponent
    {
        public bool Throws { get; set; }

        public override void Update(float elapsedTime)
        {
            if (Throws)
            {
                throw new InvalidOperationException("broken step");
            }
        }

        public override EntityComponent Clone() => new ThrowingComponent();
    }

    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.EditorFullGame);
    private readonly ThrowingComponent _component = new();

    public FrameProfilerStepsTests()
    {
        var view = HeadlessGameRig.NewView("Main");
        view.UIView = new FirstScreenTests.StubUIViewRuntime();
        _rig.Manager.ViewManager.Add(view);
        var world = HeadlessGameRig.NewWorld("First", "Camera");
        var entity = new Entity { Name = "Scripted" };
        entity.AddComponent(_component);
        world.AddEntity(entity);
        view.World = world;
        _rig.Manager.SetWorldToLoad(world);
        Frame();
    }

    [Fact]
    public void OneFrame_MarksItsStepsInOrder()
    {
        var recorder = new FrameRecorder();
        _rig.Game.FrameRecorder = recorder;

        Frame();

        Assert.Equal(1, recorder.FrameCount);
        Assert.Equal(
            new[] { "update", "update/interface", "update/world", "update/world/systems", "update/world/entities", "update/physics", "draw" },
            Steps(recorder));
    }

    [Fact]
    public void AnExceptionInAStep_DiscardsThatFrameOnly()
    {
        var recorder = new FrameRecorder();
        _rig.Game.FrameRecorder = recorder;
        _component.Throws = true;
        Assert.Throws<InvalidOperationException>(Frame);
        _component.Throws = false;

        Frame();

        Assert.Equal(1, recorder.DiscardedFrames);
        Assert.Equal(1, recorder.FrameCount);
    }

    [Fact]
    public void AStepMarkedOutsideTheFrameOfTheGame_IsNotRecorded()
    {
        var recorder = new FrameRecorder();
        _rig.Game.FrameRecorder = recorder;
        _rig.Update();
        var preview = HeadlessGameRig.NewWorld("Preview", "Camera");

        preview.Update(0.02f);
        _rig.Draw();

        Assert.DoesNotContain("systems", Steps(recorder));
    }

    private void Frame()
    {
        _rig.Update();
        _rig.Draw();
    }

    private static string[] Steps(FrameRecorder recorder)
        => Enumerable.Range(0, recorder.StepCount).Select(step => Path(recorder, step)).ToArray();

    private static string Path(FrameRecorder recorder, int step)
    {
        var parent = recorder.GetStepParent(step);
        return parent < 0 ? recorder.GetStepName(step) : $"{Path(recorder, parent)}/{recorder.GetStepName(step)}";
    }
}
